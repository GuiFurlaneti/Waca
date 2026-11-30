using System.Net;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Autenticacao;

/// <summary>CSRF, limites por IP e logs em torno do encerramento de sessões.</summary>
[Collection(ColecaoPostgresDaApi.Nome)]
public class ProtecoesDaSaidaHttpTests(ServidorPostgres servidor)
{
    [Fact]
    public async Task Token_CSRF_da_sessao_encerrada_nao_serve_para_nada_e_um_novo_token_anonimo_permite_outro_login()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var navegador = api.CriarCliente();
        await ambiente.EntrarAsync(navegador, "ana@exemplo.com");
        var tokenDaAna = navegador.TokenCsrf!;

        Assert.Equal(HttpStatusCode.NoContent, (await navegador.SairAsync()).StatusCode);
        Assert.Null(navegador.TokenCsrf);
        Assert.Equal(HttpStatusCode.Unauthorized, await navegador.StatusDoEuAsync());

        // Anônimo agora: o token da identidade encerrada é recusado.
        Assert.Equal(HttpStatusCode.BadRequest, (await navegador.PostJsonAsync("/api/autenticacao/codigo", new { email = "bia@exemplo.com" }, tokenCsrf: tokenDaAna)).StatusCode);

        // Novo token anônimo pelo endpoint existente: o fluxo de login recomeça normalmente, como outra pessoa.
        await navegador.ObterCsrfAsync();
        Assert.NotEqual(tokenDaAna, navegador.TokenCsrf);
        await ambiente.EntrarAsync(navegador, "bia@exemplo.com");
        var bia = (await navegador.EuAsync())!;
        Assert.Equal("bia@exemplo.com", bia.Email);

        // Autenticada como Bia, o token antigo da Ana também é recusado e não encerra a sessão da Bia.
        Assert.Equal(HttpStatusCode.BadRequest, (await navegador.SairAsync(tokenCsrf: tokenDaAna)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await navegador.SairDeTodosAsync(tokenCsrf: tokenDaAna)).StatusCode);
        Assert.Equal(0, await ambiente.RevogadasAsync(bia.PessoaId));
        Assert.Equal(HttpStatusCode.OK, await navegador.StatusDoEuAsync());
    }

    [Fact]
    public async Task Limite_esgotado_pelos_pedidos_de_codigo_nao_impede_o_encerramento_de_sessoes()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);

        // Cada login consome três permissões (antiforgery, código, confirmação): seis esgotam o limite do IP.
        var api = ambiente.CriarApi(permissoesPorIp: 6);
        using var ana1 = api.CriarCliente();
        using var ana2 = api.CriarCliente();
        await ambiente.EntrarAsync(ana1, "ana@exemplo.com");
        await ambiente.EntrarAsync(ana2, "ana@exemplo.com");
        using var copiaDaAna2 = api.CriarCliente().ComCookiesDe(ana2);

        var pedido = await ana1.PostJsonAsync("/api/autenticacao/codigo", new { email = "outra@exemplo.com" });
        Assert.Equal(HttpStatusCode.TooManyRequests, pedido.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await ana1.GetAsync("/api/autenticacao/antiforgery")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await ana1.SairAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ana2.SairDeTodosAsync()).StatusCode);

        var pessoa = (Guid)(await ambiente.Banco.ConsultarAsync("SELECT \"Id\" FROM identidade.\"AspNetUsers\"")).Single()[0]!;
        Assert.Equal(2, await ambiente.RevogadasAsync(pessoa));

        // O endpoint público continua limitado (comportamento da MVP-04C1 preservado).
        Assert.Equal(HttpStatusCode.TooManyRequests, (await copiaDaAna2.GetAsync("/api/autenticacao/eu")).StatusCode);
    }

    [Fact]
    public async Task Logs_do_encerramento_nao_expoem_cookies_tokens_stamps_ou_dados_pessoais()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana1 = api.CriarCliente();
        using var ana2 = api.CriarCliente();
        await ambiente.EntrarAsync(ana1, "Ana.Lima@Exemplo.com");
        await ambiente.EntrarAsync(ana2, "Ana.Lima@Exemplo.com");
        var pessoa = (await ana1.EuAsync())!.PessoaId;
        var proibidos = new List<string> { "Ana.Lima@Exemplo.com", "ANA.LIMA@EXEMPLO.COM", await ambiente.StampAsync(pessoa) };
        proibidos.AddRange(ana1.Cookies.Values.Concat(ana2.Cookies.Values).Where(v => v.Length >= 16));
        using var copiaDaAna1 = api.CriarCliente().ComCookiesDe(ana1);

        Assert.Equal(HttpStatusCode.NoContent, (await ana1.SairAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await copiaDaAna1.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await ana2.SairDeTodosAsync()).StatusCode);
        proibidos.Add(await ambiente.StampAsync(pessoa));

        Assert.Contains(ambiente.Logs.Linhas, l => l.Contains("encerrada.", StringComparison.Ordinal));
        Assert.Contains(ambiente.Logs.Linhas, l => l.Contains("foram encerradas", StringComparison.Ordinal));
        foreach (var proibido in proibidos)
        {
            Assert.DoesNotContain(ambiente.Logs.Linhas, l => l.Contains(proibido, StringComparison.OrdinalIgnoreCase));
        }
    }
}
