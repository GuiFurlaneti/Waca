using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace Waca.Infrastructure.Email;

/// <summary>
/// Envio pela API HTTP do Resend (<c>POST /emails</c>). Integração HTTP direta, sem SDK: uma única chamada, com
/// tempo limite, chave de idempotência e classificação das respostas em aceito, transitório ou permanente.
/// </summary>
/// <remarks>
/// <para>
/// A chave da API vai só no cabeçalho <c>Authorization</c>. Nada da resposta do provedor é registrado além do
/// status HTTP e do tipo de erro; destinatário, assunto, conteúdo e chave nunca aparecem em log.
/// </para>
/// <para>
/// Rastreamento de abertura e de cliques é configurado no domínio, no painel do Resend: deve ficar desligado para o
/// domínio dos e-mails transacionais (ver docs/contas-publicas.md).
/// </para>
/// </remarks>
public sealed class RemetenteResend(HttpClient http, OpcoesDeEmail opcoes, ILogger<RemetenteResend> log) : IRemetenteDeEmail
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public async Task<ResultadoDoEnvio> EnviarAsync(MensagemDeEmail mensagem, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        if (string.IsNullOrWhiteSpace(opcoes.Resend.ChaveDaApi) || string.IsNullOrWhiteSpace(opcoes.Remetente))
        {
            return ResultadoDoEnvio.Permanente("configuracao_ausente");
        }

        using var pedido = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(opcoes.Resend.Endereco.TrimEnd('/') + "/"), "emails"))
        {
            Content = JsonContent.Create(new Corpo(
                $"{opcoes.NomeDoRemetente} <{opcoes.Remetente}>",
                [mensagem.Para],
                mensagem.Assunto,
                mensagem.Html,
                mensagem.Texto), options: Json),
        };
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opcoes.Resend.ChaveDaApi);
        // A mesma chave em todas as tentativas do mesmo e-mail: o Resend não envia duas vezes.
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", mensagem.ChaveDeIdempotencia);

        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(opcoes.Resend.TempoLimite);
        HttpResponseMessage resposta;
        try
        {
            resposta = await http.SendAsync(pedido, limite.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            log.LogWarning("Resend: tempo limite esgotado ({Chave}).", mensagem.ChaveDeIdempotencia);
            return ResultadoDoEnvio.Transitoria("tempo_esgotado");
        }
        catch (HttpRequestException falha)
        {
            log.LogWarning("Resend: falha de comunicação {Tipo} ({Chave}).", falha.HttpRequestError, mensagem.ChaveDeIdempotencia);
            return ResultadoDoEnvio.Transitoria("falha_de_rede");
        }

        using (resposta)
        {
            if (resposta.IsSuccessStatusCode)
            {
                var id = await LerAsync<Aceite>(resposta, cancellationToken);
                return ResultadoDoEnvio.Aceito(id?.Id);
            }

            var erro = (await LerAsync<Erro>(resposta, cancellationToken))?.Name;
            var tipo = erro is { Length: > 0 and <= 40 } && erro.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') ? erro : "desconhecido";
            log.LogWarning("Resend recusou o envio: HTTP {Status} {Tipo} ({Chave}).", (int)resposta.StatusCode, tipo, mensagem.ChaveDeIdempotencia);
            return Classificar(resposta.StatusCode, tipo);
        }
    }

    /// <summary>429 e 5xx passam com o tempo; pedidos simultâneos com a mesma chave também. O resto não muda sozinho.</summary>
    internal static ResultadoDoEnvio Classificar(HttpStatusCode status, string tipo) => status switch
    {
        HttpStatusCode.TooManyRequests => ResultadoDoEnvio.Transitoria(tipo == "daily_quota_exceeded" ? "cota_diaria" : "limite_do_provedor"),
        HttpStatusCode.Conflict when tipo == "concurrent_idempotent_requests" => ResultadoDoEnvio.Transitoria("envio_em_andamento"),
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => ResultadoDoEnvio.Permanente("chave_ou_dominio_recusado"),
        _ when (int)status >= 500 => ResultadoDoEnvio.Transitoria("erro_do_provedor"),
        _ => ResultadoDoEnvio.Permanente("pedido_recusado"),
    };

    private static async Task<T?> LerAsync<T>(HttpResponseMessage resposta, CancellationToken ct)
    {
        try
        {
            return await resposta.Content.ReadFromJsonAsync<T>(Json, ct);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException or InvalidOperationException)
        {
            return default;
        }
    }

    private sealed record Corpo(string From, string[] To, string Subject, string Html, string Text);

    private sealed record Aceite(string? Id);

    private sealed record Erro(string? Name);
}
