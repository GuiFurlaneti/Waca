using System.Net;
using Waca.Api.Autenticacao;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Autenticacao;

/// <summary><c>POST /api/autenticacao/sair</c>: encerra somente a sessão atual.</summary>
[Collection(ColecaoPostgresDaApi.Nome)]
public class SaidaDaSessaoHttpTests(ServidorPostgres servidor)
{
    [Fact]
    public async Task Sair_revoga_so_a_sessao_atual_apaga_o_cookie_e_preserva_as_demais_e_a_conta()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana1 = api.CriarCliente();
        using var ana2 = api.CriarCliente();
        using var bia1 = api.CriarCliente();
        using var bia2 = api.CriarCliente();
        await ambiente.EntrarAsync(ana1, "ana@exemplo.com");
        await ambiente.EntrarAsync(ana2, "ana@exemplo.com");
        await ambiente.EntrarAsync(bia1, "bia@exemplo.com");
        await ambiente.EntrarAsync(bia2, "bia@exemplo.com");
        using var copiaDaAna1 = api.CriarCliente().ComCookiesDe(ana1);
        var ana = (await ana1.EuAsync())!.PessoaId;
        var bia = (await bia1.EuAsync())!.PessoaId;
        var contaDaAna = await ambiente.ContaAsync(ana);
        var contaDaBia = await ambiente.ContaAsync(bia);
        var sessoesDaBia = await ambiente.SessoesAsync(bia);

        // Identificadores da Bia no corpo, na query string e em cabeçalhos são ignorados.
        var requisicao = new HttpRequestMessage(HttpMethod.Post, $"/api/autenticacao/sair?pessoaId={bia}&sid={sessoesDaBia[0]}")
        {
            Content = System.Net.Http.Json.JsonContent.Create(new { pessoaId = bia, sid = sessoesDaBia[0], sessaoId = sessoesDaBia[1] }),
        };
        requisicao.Headers.Add(ProtecaoContraCsrf.CabecalhoDoToken, ana1.TokenCsrf);
        requisicao.Headers.Add("X-Pessoa-Id", bia.ToString());
        requisicao.Headers.Add("X-User-Id", bia.ToString());
        var resposta = await ana1.EnviarAsync(requisicao);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);

        // Cookie de sessão apagado pelo esquema do Identity (mesmos atributos) e token CSRF legível descartado.
        var apagado = ana1.UltimosSetCookie.Single(c => c.StartsWith(ClienteWaca.CookieDeSessao + "=;", StringComparison.Ordinal)).ToLowerInvariant();
        Assert.Contains("expires=thu, 01 jan 1970", apagado);
        Assert.Contains("secure", apagado);
        Assert.Contains("path=/", apagado);
        Assert.False(ana1.Cookies.ContainsKey(ClienteWaca.CookieDeSessao));
        Assert.Contains(ana1.UltimosSetCookie, c => c.StartsWith(ProtecaoContraCsrf.CookieDoTokenDeRequisicao + "=;", StringComparison.Ordinal));
        Assert.Null(ana1.TokenCsrf);

        // Este navegador e qualquer cópia do cookie: 401. A outra sessão da Ana e as da Bia continuam.
        Assert.Equal(HttpStatusCode.Unauthorized, await ana1.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, await copiaDaAna1.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.OK, await ana2.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.OK, await bia1.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.OK, await bia2.StatusDoEuAsync());

        Assert.Equal(1, await ambiente.RevogadasAsync(ana));
        Assert.Equal(1, await ambiente.AbertasAsync(ana));
        Assert.Equal(0, await ambiente.RevogadasAsync(bia));

        // Nem stamp nem conta mudam: nada é desativado, excluído ou rotacionado.
        Assert.Equal(contaDaAna, await ambiente.ContaAsync(ana));
        Assert.Equal(contaDaBia, await ambiente.ContaAsync(bia));
    }

    [Fact]
    public async Task Sair_anonimo_recebe_401_e_sem_token_CSRF_recebe_400()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var anonimo = ambiente.CriarApi().CriarCliente();
        using var semToken = ambiente.CriarApi().CriarCliente();

        await anonimo.ObterCsrfAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.SairAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await semToken.SairAsync(comCsrf: false)).StatusCode);
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.sessoes"));
    }

    [Fact]
    public async Task Sair_sem_CSRF_ou_com_token_de_outra_identidade_e_recusado_sem_revogar()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var bia = api.CriarCliente();
        await ana.ObterCsrfAsync();
        var tokenAnonimoDaAna = ana.TokenCsrf;
        await ambiente.EntrarAsync(ana, "ana@exemplo.com");
        await ambiente.EntrarAsync(bia, "bia@exemplo.com");

        Assert.Equal(HttpStatusCode.BadRequest, (await ana.SairAsync(comCsrf: false)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.SairAsync(tokenCsrf: bia.TokenCsrf)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.SairAsync(tokenCsrf: tokenAnonimoDaAna)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.SairAsync(tokenCsrf: "token-falso")).StatusCode);

        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.sessoes WHERE revogada_em IS NOT NULL"));
        Assert.True(ana.Cookies.ContainsKey(ClienteWaca.CookieDeSessao));
        Assert.Equal(HttpStatusCode.OK, await ana.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.OK, await bia.StatusDoEuAsync());
    }

    [Fact]
    public async Task Repetir_o_logout_com_o_cookie_ja_invalidado_e_recusado_e_nao_reabre_a_sessao()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ambiente.EntrarAsync(ana, "ana@exemplo.com");
        using var copia = api.CriarCliente().ComCookiesDe(ana);
        var revogacao = await RevogacaoAsync(ambiente);

        Assert.Equal(HttpStatusCode.NoContent, (await ana.SairAsync()).StatusCode);
        var depoisDoPrimeiro = await RevogacaoAsync(ambiente);

        // A cópia ainda tem o cookie revogado e o token CSRF da identidade antiga. O cookie não autentica (a
        // requisição fica anônima) e a proteção CSRF, que roda antes da autorização, recusa o token: 400.
        Assert.Equal(HttpStatusCode.BadRequest, (await copia.SairAsync()).StatusCode);

        // Com um token anônimo novo, a mesma tentativa chega à autorização: 401.
        await copia.ObterCsrfAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await copia.SairAsync()).StatusCode);

        Assert.Null(revogacao);
        Assert.NotNull(depoisDoPrimeiro);
        Assert.Equal(depoisDoPrimeiro, await RevogacaoAsync(ambiente));
    }

    [Fact]
    public async Task Duas_saidas_simultaneas_da_mesma_sessao_revogam_uma_unica_vez_sem_reabrir()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var primeira = api.CriarCliente();
        await ambiente.EntrarAsync(primeira, "ana@exemplo.com");
        using var segunda = api.CriarCliente().ComCookiesDe(primeira);
        using var terceira = api.CriarCliente().ComCookiesDe(primeira);
        var sessao = (Guid)(await ambiente.Banco.ConsultarAsync("SELECT id FROM identidade.sessoes")).Single()[0]!;

        // As duas requisições passam pela validação e param no UPDATE, bloqueadas pela linha segura pelo teste.
        Task<HttpResponseMessage>[] saidas;
        await using (var bloqueio = await BloqueiosDeTeste.SegurarSessaoAsync(ambiente.Banco, sessao))
        {
            saidas = [primeira.SairAsync(), segunda.SairAsync()];
            await BloqueiosDeTeste.AguardarEsperasAsync(ambiente.Banco, 2);
            await bloqueio.LiberarAsync();
        }

        var respostas = await Task.WhenAll(saidas);

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Equal(1, await ambiente.Banco.ContarAsync($"SELECT count(*) FROM identidade.sessoes WHERE id = '{sessao}' AND revogada_em IS NOT NULL"));
        Assert.Equal(HttpStatusCode.Unauthorized, await terceira.StatusDoEuAsync());
        // Uma chamada revogou; a outra encontrou a sessão já revogada (o UPDATE condicional não a reabre).
        Assert.Single(ambiente.Logs.Linhas, l => l.Contains("encerrada.", StringComparison.Ordinal) && !l.Contains("já estava", StringComparison.Ordinal));
        Assert.Single(ambiente.Logs.Linhas, l => l.Contains("já estava encerrada.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Falha_de_banco_na_revogacao_nao_produz_falso_sucesso()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ambiente.EntrarAsync(ana, "ana@exemplo.com");
        await ambiente.Banco.ExecutarAsync(
            """
            CREATE FUNCTION identidade.teste_falha() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'falha provocada pelo teste';
            END $$;
            CREATE TRIGGER teste_falha BEFORE UPDATE ON identidade.sessoes
                FOR EACH ROW EXECUTE FUNCTION identidade.teste_falha();
            """);

        var resposta = await ana.SairAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.DoesNotContain(ana.UltimosSetCookie, c => c.StartsWith(ClienteWaca.CookieDeSessao + "=", StringComparison.Ordinal));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.sessoes WHERE revogada_em IS NOT NULL"));
        Assert.Equal(HttpStatusCode.OK, await ana.StatusDoEuAsync());

        await ambiente.Banco.ExecutarAsync("DROP TRIGGER teste_falha ON identidade.sessoes");
        Assert.Equal(HttpStatusCode.NoContent, (await ana.SairAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await ana.StatusDoEuAsync());
    }

    private static async Task<DateTime?> RevogacaoAsync(AmbienteHttp ambiente) =>
        (DateTime?)(await ambiente.Banco.ConsultarAsync("SELECT revogada_em FROM identidade.sessoes")).Single()[0];
}
