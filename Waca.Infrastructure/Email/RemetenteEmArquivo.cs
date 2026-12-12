using System.Text;

namespace Waca.Infrastructure.Email;

/// <summary>
/// Envio <b>somente em Development</b>: grava cada mensagem como <c>.html</c> e <c>.txt</c> em um diretório privado fora
/// do repositório, para testar os fluxos sem provedor real. Recusa ser criado fora de Development.
/// </summary>
public sealed class RemetenteEmArquivo : IRemetenteDeEmail
{
    private readonly string _diretorio;

    /// <exception cref="InvalidOperationException">Fora de Development.</exception>
    public RemetenteEmArquivo(bool desenvolvimento, string? diretorio)
    {
        if (!desenvolvimento)
        {
            throw new InvalidOperationException("A entrega de e-mails em arquivo só pode ser usada no ambiente Development.");
        }

        _diretorio = Path.GetFullPath(string.IsNullOrWhiteSpace(diretorio) ? DiretorioPadrao : diretorio);
    }

    public static string DiretorioPadrao =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Waca", "emails-desenvolvimento");

    public async Task<ResultadoDoEnvio> EnviarAsync(MensagemDeEmail mensagem, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(_diretorio);
        }
        else
        {
            Directory.CreateDirectory(_diretorio, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var nome = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{mensagem.ChaveDeIdempotencia}";
        var cabecalho = $"Para: {mensagem.Para}\r\nAssunto: {mensagem.Assunto}\r\n\r\n";
        try
        {
            await File.WriteAllTextAsync(Path.Combine(_diretorio, nome + ".txt"), cabecalho + mensagem.Texto, new UTF8Encoding(false), cancellationToken);
            await File.WriteAllTextAsync(Path.Combine(_diretorio, nome + ".html"), mensagem.Html, new UTF8Encoding(false), cancellationToken);
        }
        catch (IOException)
        {
            return ResultadoDoEnvio.Transitoria("falha_no_arquivo");
        }

        return ResultadoDoEnvio.Aceito(nome);
    }
}
