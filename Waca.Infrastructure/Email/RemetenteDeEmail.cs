namespace Waca.Infrastructure.Email;

/// <summary>
/// Configuração dos e-mails transacionais (<c>Waca:Email</c>). A chave do provedor vem só de variável de ambiente
/// (<c>Waca__Email__Resend__ChaveDaApi</c>) e nunca aparece em <see cref="ToString"/>, logs ou respostas.
/// </summary>
public sealed class OpcoesDeEmail
{
    public const string Secao = "Waca:Email";
    public const string ProvedorArquivo = "Arquivo";
    public const string ProvedorResend = "Resend";

    /// <summary>Vazio (nenhum envio), <c>Arquivo</c> (só Development) ou <c>Resend</c>.</summary>
    public string? Provedor { get; init; }

    /// <summary>Endereço do remetente, de um domínio verificado no provedor (ex.: <c>nao-responda@dominio</c>).</summary>
    public string? Remetente { get; init; }

    public string NomeDoRemetente { get; init; } = "Waca";

    /// <summary>
    /// Endereço público do site, usado para montar os links. Vem da configuração, nunca do cabeçalho Host da
    /// requisição. Fora de Development precisa ser HTTPS.
    /// </summary>
    public string? UrlPublica { get; init; }

    /// <summary>Canal oficial de suporte, se a equipe tiver definido um. Sem ele, os e-mails não citam endereço.</summary>
    public string? Suporte { get; init; }

    /// <summary>Teto diário de e-mails aceitos na fila (protege a cota do provedor). O plano gratuito do Resend tem 100/dia.</summary>
    public int LimiteDiario { get; init; } = 90;

    public TimeSpan ValidadeDaConfirmacao { get; init; } = TimeSpan.FromHours(24);

    public TimeSpan ValidadeDaRedefinicao { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>Diretório dos e-mails gravados em arquivo (Development).</summary>
    public string? Diretorio { get; init; }

    public OpcoesDoResend Resend { get; init; } = new();

    public bool TemProvedor => !string.IsNullOrWhiteSpace(Provedor);

    /// <summary>Problemas de configuração para quem precisa enviar e-mails; vazio quando está tudo certo.</summary>
    public IReadOnlyList<string> Problemas(bool desenvolvimento)
    {
        var problemas = new List<string>();
        if (Provedor is not (ProvedorArquivo or ProvedorResend))
        {
            problemas.Add("Waca:Email:Provedor deve ser 'Resend' (ou 'Arquivo' em Development).");
        }
        else if (Provedor == ProvedorArquivo && !desenvolvimento)
        {
            problemas.Add("A entrega em arquivo só é permitida em Development.");
        }

        if (Provedor == ProvedorResend)
        {
            if (string.IsNullOrWhiteSpace(Resend.ChaveDaApi))
            {
                problemas.Add("Waca:Email:Resend:ChaveDaApi não foi configurada.");
            }

            if (string.IsNullOrWhiteSpace(Remetente) || !Remetente.Contains('@'))
            {
                problemas.Add("Waca:Email:Remetente deve ser um endereço de um domínio verificado no Resend.");
            }
        }

        if (!Uri.TryCreate(UrlPublica, UriKind.Absolute, out var url)
            || (url.Scheme != Uri.UriSchemeHttps && !(desenvolvimento && url.Scheme == Uri.UriSchemeHttp))
            || !string.IsNullOrEmpty(url.Query) || !string.IsNullOrEmpty(url.Fragment))
        {
            problemas.Add("Waca:Email:UrlPublica deve ser o endereço HTTPS do site, sem query nem fragmento.");
        }

        if (LimiteDiario < 1 || ValidadeDaConfirmacao <= TimeSpan.Zero || ValidadeDaRedefinicao <= TimeSpan.Zero
            || ValidadeDaConfirmacao > TimeSpan.FromDays(7) || ValidadeDaRedefinicao > TimeSpan.FromHours(2))
        {
            problemas.Add("Limite diário ou validades dos links fora do intervalo aceito.");
        }

        return problemas;
    }

    /// <summary>Monta um link do site a partir da URL configurada. A rota é fixa no código; o token vai no fragmento.</summary>
    public string Link(string rota, string token) => $"{UrlPublica!.TrimEnd('/')}/#/{rota}?token={token}";

    public override string ToString() => $"OpcoesDeEmail({Provedor})";
}

public sealed class OpcoesDoResend
{
    public string? ChaveDaApi { get; init; }

    public string Endereco { get; init; } = "https://api.resend.com";

    public TimeSpan TempoLimite { get; init; } = TimeSpan.FromSeconds(10);

    public override string ToString() => nameof(OpcoesDoResend);
}

/// <summary>Mensagem pronta para envio. <see cref="ToString"/> não expõe destinatário nem conteúdo.</summary>
public sealed record MensagemDeEmail(string Para, string Assunto, string Html, string Texto, string ChaveDeIdempotencia)
{
    public override string ToString() => $"MensagemDeEmail({ChaveDeIdempotencia})";
}

public enum SituacaoDoEnvio
{
    /// <summary>O provedor aceitou a mensagem. Não significa que ela chegou à caixa de entrada.</summary>
    Aceito,

    /// <summary>Falha que pode passar (tempo esgotado, limite do provedor, erro 5xx): tentar de novo mais tarde.</summary>
    Transitoria,

    /// <summary>Falha que não passa sozinha (chave inválida, remetente recusado, pedido inválido): não repetir.</summary>
    Permanente,
}

/// <summary>
/// Resultado de uma tentativa. <see cref="Motivo"/> é um identificador técnico curto da falha, sem dados do provedor.
/// (Não se chama "Codigo": esse nome é reservado aos códigos de acesso, ver ArquiteturaDosDesafiosTests.)
/// </summary>
public sealed record ResultadoDoEnvio(SituacaoDoEnvio Situacao, string? IdNoProvedor = null, string? Motivo = null)
{
    public static ResultadoDoEnvio Aceito(string? id) => new(SituacaoDoEnvio.Aceito, id);

    public static ResultadoDoEnvio Transitoria(string motivo) => new(SituacaoDoEnvio.Transitoria, null, motivo);

    public static ResultadoDoEnvio Permanente(string motivo) => new(SituacaoDoEnvio.Permanente, null, motivo);
}

/// <summary>
/// Envio de e-mails transacionais (equivale ao <c>ITransactionalEmailSender</c> da especificação). A regra de negócio
/// só conhece esta interface; o provedor fica atrás dela.
/// </summary>
public interface IRemetenteDeEmail
{
    /// <summary>Tenta uma vez. Não lança exceção por falha do provedor: devolve a situação.</summary>
    Task<ResultadoDoEnvio> EnviarAsync(MensagemDeEmail mensagem, CancellationToken cancellationToken);
}

/// <summary>Usado quando nenhum provedor foi configurado: recusa tudo como falha permanente.</summary>
public sealed class RemetenteDesligado : IRemetenteDeEmail
{
    public Task<ResultadoDoEnvio> EnviarAsync(MensagemDeEmail mensagem, CancellationToken cancellationToken) =>
        Task.FromResult(ResultadoDoEnvio.Permanente("sem_provedor"));
}
