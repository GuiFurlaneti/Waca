using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Waca.Infrastructure.Email;
using Xunit;

namespace Waca.Infrastructure.Tests.Email;

/// <summary>Integração HTTP com o Resend, com um servidor falso: nenhuma chamada sai do processo.</summary>
public class RemetenteResendTests
{
    private const string Chave = "re_teste_nao_e_uma_chave_real";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly MensagemDeEmail Mensagem = new("ana@exemplo.com", "Assunto", "<p>Oi</p>", "Oi", "waca-0123");

    private sealed class Servidor(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Pedido, string Corpo)> Pedidos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Pedidos.Add((request, await request.Content!.ReadAsStringAsync(cancellationToken)));
            return await responder(request, cancellationToken);
        }
    }

    private sealed class Logs : ILogger<RemetenteResend>
    {
        public List<string> Linhas { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Linhas.Add(formatter(state, exception));
    }

    private static (RemetenteResend Remetente, Servidor Servidor, Logs Logs) Criar(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder,
        string? chave = Chave,
        TimeSpan? tempoLimite = null)
    {
        var servidor = new Servidor(responder);
        var logs = new Logs();
        var opcoes = new OpcoesDeEmail
        {
            Provedor = OpcoesDeEmail.ProvedorResend,
            Remetente = "nao-responda@waca.test",
            UrlPublica = "https://waca.test",
            Resend = new OpcoesDoResend { ChaveDaApi = chave, Endereco = "https://resend.test", TempoLimite = tempoLimite ?? TimeSpan.FromSeconds(5) },
        };
        return (new RemetenteResend(new HttpClient(servidor), opcoes, logs), servidor, logs);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Responde(HttpStatusCode status, string corpo) =>
        (_, _) => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(corpo, System.Text.Encoding.UTF8, "application/json") });

    [Fact]
    public async Task Envio_aceito_usa_chave_no_cabecalho_idempotencia_e_corpo_com_html_e_texto()
    {
        var (remetente, servidor, logs) = Criar(Responde(HttpStatusCode.OK, """{"id":"abc-123"}"""));

        var resultado = await remetente.EnviarAsync(Mensagem, Ct);

        Assert.Equal((SituacaoDoEnvio.Aceito, "abc-123"), (resultado.Situacao, resultado.IdNoProvedor));
        var (pedido, corpo) = Assert.Single(servidor.Pedidos);
        Assert.Equal("https://resend.test/emails", pedido.RequestUri!.ToString());
        Assert.Equal(("Bearer", Chave), (pedido.Headers.Authorization!.Scheme, pedido.Headers.Authorization.Parameter));
        Assert.Equal("waca-0123", Assert.Single(pedido.Headers.GetValues("Idempotency-Key")));
        var json = JsonDocument.Parse(corpo).RootElement;
        Assert.Equal("Waca <nao-responda@waca.test>", json.GetProperty("from").GetString());
        Assert.Equal("ana@exemplo.com", json.GetProperty("to")[0].GetString());
        Assert.Equal("<p>Oi</p>", json.GetProperty("html").GetString());
        Assert.Equal("Oi", json.GetProperty("text").GetString());
        Assert.DoesNotContain(logs.Linhas, l => l.Contains(Chave, StringComparison.Ordinal) || l.Contains("ana@exemplo.com", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, """{"name":"rate_limit_exceeded"}""", SituacaoDoEnvio.Transitoria, "limite_do_provedor")]
    [InlineData(HttpStatusCode.TooManyRequests, """{"name":"daily_quota_exceeded"}""", SituacaoDoEnvio.Transitoria, "cota_diaria")]
    [InlineData(HttpStatusCode.InternalServerError, "", SituacaoDoEnvio.Transitoria, "erro_do_provedor")]
    [InlineData(HttpStatusCode.Conflict, """{"name":"concurrent_idempotent_requests"}""", SituacaoDoEnvio.Transitoria, "envio_em_andamento")]
    [InlineData(HttpStatusCode.Conflict, """{"name":"invalid_idempotent_request"}""", SituacaoDoEnvio.Permanente, "pedido_recusado")]
    [InlineData(HttpStatusCode.Unauthorized, """{"name":"missing_api_key"}""", SituacaoDoEnvio.Permanente, "chave_ou_dominio_recusado")]
    [InlineData(HttpStatusCode.Forbidden, """{"name":"invalid_api_key"}""", SituacaoDoEnvio.Permanente, "chave_ou_dominio_recusado")]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"name":"validation_error","message":"ana@exemplo.com"}""", SituacaoDoEnvio.Permanente, "pedido_recusado")]
    public async Task Respostas_de_erro_sao_classificadas_sem_registrar_a_mensagem_do_provedor(HttpStatusCode status, string corpo, SituacaoDoEnvio situacao, string codigo)
    {
        var (remetente, _, logs) = Criar(Responde(status, corpo));

        var resultado = await remetente.EnviarAsync(Mensagem, Ct);

        Assert.Equal((situacao, codigo), (resultado.Situacao, resultado.Motivo));
        Assert.DoesNotContain(logs.Linhas, l => l.Contains("ana@exemplo.com", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Tempo_esgotado_e_falha_de_rede_sao_transitorios()
    {
        var (lento, _, _) = Criar(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }, tempoLimite: TimeSpan.FromMilliseconds(100));
        Assert.Equal("tempo_esgotado", (await lento.EnviarAsync(Mensagem, Ct)).Motivo);

        var (fora, _, _) = Criar((_, _) => throw new HttpRequestException("sem rede"));
        Assert.Equal((SituacaoDoEnvio.Transitoria, "falha_de_rede"), ((await fora.EnviarAsync(Mensagem, Ct)).Situacao, (await fora.EnviarAsync(Mensagem, Ct)).Motivo));
    }

    [Fact]
    public async Task Sem_chave_configurada_nada_e_enviado()
    {
        var (remetente, servidor, _) = Criar(Responde(HttpStatusCode.OK, "{}"), chave: null);

        Assert.Equal((SituacaoDoEnvio.Permanente, "configuracao_ausente"), ((await remetente.EnviarAsync(Mensagem, Ct)).Situacao, (await remetente.EnviarAsync(Mensagem, Ct)).Motivo));
        Assert.Empty(servidor.Pedidos);
    }

    [Fact]
    public void Opcoes_nao_expoem_a_chave_e_exigem_configuracao_completa_para_o_resend()
    {
        var opcoes = new OpcoesDeEmail { Provedor = "Resend", Resend = new OpcoesDoResend { ChaveDaApi = Chave } };
        Assert.DoesNotContain(Chave, opcoes.ToString() + opcoes.Resend);
        var problemas = string.Join(" ", opcoes.Problemas(desenvolvimento: false));
        Assert.Contains("Remetente", problemas);
        Assert.Contains("UrlPublica", problemas);

        Assert.NotEmpty(new OpcoesDeEmail { Provedor = "Arquivo", UrlPublica = "https://waca.test" }.Problemas(desenvolvimento: false));
        Assert.NotEmpty(new OpcoesDeEmail { Provedor = "Resend", Remetente = "a@b.c", UrlPublica = "http://waca.test", Resend = new() { ChaveDaApi = "x" } }.Problemas(false));
        Assert.NotEmpty(new OpcoesDeEmail { Provedor = "Resend", Remetente = "a@b.c", UrlPublica = "https://waca.test/?x=1", Resend = new() { ChaveDaApi = "x" } }.Problemas(false));
        Assert.Empty(new OpcoesDeEmail { Provedor = "Resend", Remetente = "a@b.c", UrlPublica = "https://waca.test", Resend = new() { ChaveDaApi = "x" } }.Problemas(false));
        Assert.Equal("https://waca.test/#/confirmar-email?token=abc", new OpcoesDeEmail { UrlPublica = "https://waca.test/" }.Link("confirmar-email", "abc"));
    }

    [Fact]
    public void Modelos_escapam_dados_trazem_texto_simples_e_a_validade_real()
    {
        var confirmacao = ModelosDeEmail.DeConfirmacao("<script>alert(1)</script>", "https://waca.test/#/confirmar-email?token=a&b", TimeSpan.FromHours(24));
        Assert.Equal("Confirme seu e-mail no Waca", confirmacao.Assunto);
        Assert.DoesNotContain("<script>", confirmacao.Html);
        Assert.Contains("&lt;script&gt;", confirmacao.Html);
        Assert.Contains("token=a&amp;b", confirmacao.Html);
        Assert.Contains("Confirmar meu e-mail", confirmacao.Texto);
        Assert.Contains("24 horas", confirmacao.Texto);
        Assert.Contains("Waca — Mais momentos, menos contas.", confirmacao.Texto);

        var redefinicao = ModelosDeEmail.DeRedefinicao("https://waca.test/#/redefinir-senha?token=x", TimeSpan.FromMinutes(30));
        Assert.Equal(("Redefina sua senha do Waca", true, true), (redefinicao.Assunto, redefinicao.Texto.Contains("30 minutos"), redefinicao.Texto.Contains("Sua senha permanecerá a mesma.")));

        var alterada = ModelosDeEmail.DeSenhaAlterada(null);
        Assert.Equal("Sua senha do Waca foi alterada", alterada.Assunto);
        Assert.Contains("encerramos suas sessões anteriores", alterada.Texto);
        Assert.DoesNotContain("@", alterada.Texto.Replace("Waca — Mais momentos", string.Empty, StringComparison.Ordinal));
        Assert.Equal("1 hora", ModelosDeEmail.Duracao(TimeSpan.FromHours(1)));
    }
}
