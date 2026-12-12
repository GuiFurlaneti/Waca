using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Waca.Infrastructure.Email;

namespace Waca.Api.Tests.Infraestrutura;

/// <summary>
/// Remetente falso: guarda as mensagens "aceitas" e permite simular falhas. Nenhum e-mail sai do processo.
/// </summary>
public sealed partial class RemetenteDeTeste : IRemetenteDeEmail
{
    private readonly ConcurrentQueue<ResultadoDoEnvio> _proximos = new();

    public ConcurrentQueue<MensagemDeEmail> Enviadas { get; } = new();

    /// <summary>Todas as tentativas, inclusive as que falharam (para conferir a chave de idempotência).</summary>
    public ConcurrentQueue<MensagemDeEmail> Tentativas { get; } = new();

    /// <summary>Faz as próximas tentativas devolverem estes resultados, em ordem.</summary>
    public void Simular(params ResultadoDoEnvio[] resultados)
    {
        foreach (var r in resultados)
        {
            _proximos.Enqueue(r);
        }
    }

    public Task<ResultadoDoEnvio> EnviarAsync(MensagemDeEmail mensagem, CancellationToken cancellationToken)
    {
        Tentativas.Enqueue(mensagem);
        var resultado = _proximos.TryDequeue(out var simulado) ? simulado : ResultadoDoEnvio.Aceito("teste-" + Guid.NewGuid().ToString("N"));
        if (resultado.Situacao == SituacaoDoEnvio.Aceito)
        {
            Enviadas.Enqueue(mensagem);
        }

        return Task.FromResult(resultado);
    }

    public IReadOnlyList<MensagemDeEmail> Para(string email) =>
        [.. Enviadas.Where(m => string.Equals(m.Para, email, StringComparison.OrdinalIgnoreCase))];

    /// <summary>Token do último link enviado ao endereço para a rota (<c>confirmar-email</c> ou <c>redefinir-senha</c>).</summary>
    public string TokenDe(string email, string rota)
    {
        var mensagem = Para(email).Last(m => m.Texto.Contains("#/" + rota, StringComparison.Ordinal));
        return Link().Match(mensagem.Texto) is { Success: true } m && m.Groups["rota"].Value == rota
            ? m.Groups["token"].Value
            : throw new InvalidOperationException("Link não encontrado.");
    }

    [GeneratedRegex(@"https://waca\.test/#/(?<rota>[a-z-]+)\?token=(?<token>[A-Za-z0-9_-]{43})")]
    private static partial Regex Link();
}
