using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Seguranca;

/// <summary>Controle de acesso com contas de teste distintas, sobre um banco descartável.</summary>
[Collection(ColecaoPostgresDaApi.Nome)]
public partial class SegurancaHttpTests(ServidorPostgres servidor)
{
    private const string Ana = "ana@exemplo.com";
    private const string Bia = "bia@exemplo.com";
    private const string Eva = "eva@exemplo.com";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Publicos =
        ["/api/autenticacao/antiforgery", "/api/autenticacao/entrar", "/api/autenticacao/codigo", "/api/autenticacao/confirmar", "/api/autenticacao/recursos"];

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parametro();

    private static IEnumerable<(string Metodo, string Rota)> Rotas(FabricaDaApi api) =>
        api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().SelectMany(e =>
            (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? []).Select(m => (m, "/" + e.RoutePattern.RawText!.TrimStart('/').TrimEnd('/'))));

    private static string Preencher(string rota, Guid grupo, Guid outro, string tipo = "waquinha") =>
        Parametro().Replace(rota, m => m.Value switch
        {
            "{tipo}" => tipo,
            "{token}" => "token-inexistente",
            "{id:guid}" or "{vaquinhaId:guid}" => grupo.ToString(),
            _ => outro.ToString(),
        });

    private static Task<HttpResponseMessage> ChamarAsync(ClienteWaca cliente, string metodo, string caminho) =>
        metodo == "GET" ? cliente.GetAsync(caminho) : cliente.PostJsonAsync(caminho, new { });

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage resposta)
    {
        Assert.True(resposta.IsSuccessStatusCode, $"{resposta.StatusCode} em {resposta.RequestMessage!.RequestUri}");
        return await resposta.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task<Guid> CriarWaquinhaAsync(ClienteWaca c) =>
        (await JsonAsync(await c.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" }))).GetProperty("id").GetGuid();

    private static async Task<Guid> CriarRatsAsync(ClienteWaca c) =>
        (await JsonAsync(await c.PostJsonAsync("/api/rats", new { nome = "Casa" }))).GetProperty("id").GetGuid();

    private static async Task<string> LinkAsync(ClienteWaca c, string tipo, Guid grupo) =>
        (await JsonAsync(await c.PostJsonAsync($"/api/grupos/{tipo}/{grupo}/link", new { cota = "50.00" }))).GetProperty("link").GetProperty("token").GetString()!;

    private static async Task<HttpStatusCode> EntrarPeloLinkAsync(ClienteWaca c, string token) =>
        (await c.PostJsonAsync($"/api/links/{token}/aceitar", new { })).StatusCode;

    private static async Task<Guid> PessoaAsync(ClienteWaca c) => (await c.EuAsync())!.PessoaId;

    private static object Pagamento(Guid? participacao, string valor = "20.00") =>
        new { participacaoId = participacao, valor, titulo = "Parcela", data = "2024-01-10", categoria = "outros" };

    [Fact]
    public async Task Sem_sessao_nenhum_endpoint_privado_responde_e_cabecalhos_protegem_as_respostas()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var anonimo = api.CriarCliente();
        await anonimo.ObterCsrfAsync();
        var rotas = Rotas(api).ToList();
        Assert.True(rotas.Count > 70, $"Só {rotas.Count} rotas encontradas.");

        foreach (var (metodo, rota) in rotas.Where(r => !Publicos.Contains(r.Rota)))
        {
            var resposta = await ChamarAsync(anonimo, metodo, Preencher(rota, Guid.NewGuid(), Guid.NewGuid()));
            Assert.True(resposta.StatusCode == HttpStatusCode.Unauthorized, $"{metodo} {rota} respondeu {resposta.StatusCode}");
        }

        var cabecalhos = (await anonimo.GetAsync("/api/perfil")).Headers;
        Assert.Equal("nosniff", cabecalhos.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", cabecalhos.GetValues("Referrer-Policy").Single());
        Assert.Equal("DENY", cabecalhos.GetValues("X-Frame-Options").Single());
        Assert.Contains("frame-ancestors 'none'", cabecalhos.GetValues("Content-Security-Policy").Single());
        Assert.True(cabecalhos.CacheControl!.NoStore);
        Assert.DoesNotContain(rotas, r => r.Rota.EndsWith("/ajustes", StringComparison.Ordinal) || r.Rota == "/api/rats/{id:guid}/acertos");
    }

    [Fact]
    public async Task Quem_nao_participa_nao_le_nem_altera_grupos_alheios()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var bia = api.CriarCliente();
        using var eva = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        await bia.EntrarAsync(Bia);
        await eva.EntrarAsync(Eva);
        var waquinha = await CriarWaquinhaAsync(ana);
        var rats = await CriarRatsAsync(ana);
        Assert.Equal(HttpStatusCode.OK, await EntrarPeloLinkAsync(bia, await LinkAsync(ana, "waquinha", waquinha)));
        var participacao = (await JsonAsync(await bia.GetAsync($"/api/waquinhas/{waquinha}/pagamentos"))).GetProperty("podeRegistrarPara")[0].GetProperty("participacaoId").GetGuid();
        Assert.Equal(HttpStatusCode.Created, (await bia.PostJsonAsync($"/api/waquinhas/{waquinha}/pagamentos", Pagamento(participacao))).StatusCode);
        var pagamento = (await JsonAsync(await ana.GetAsync($"/api/waquinhas/{waquinha}/pagamentos"))).GetProperty("itens")[0].GetProperty("id").GetGuid();

        // Todas as rotas de um grupo, com identificadores verdadeiros, chamadas por quem não faz parte dele.
        foreach (var (metodo, rota) in Rotas(api).Where(r => r.Rota.Contains("{id:guid}", StringComparison.Ordinal) || r.Rota.Contains("{vaquinhaId:guid}", StringComparison.Ordinal)))
        {
            if (rota.StartsWith("/api/acertos", StringComparison.Ordinal) || rota.StartsWith("/api/perfil", StringComparison.Ordinal))
            {
                continue;
            }

            var (grupo, tipo) = rota.StartsWith("/api/rats", StringComparison.Ordinal) ? (rats, "rats") : (waquinha, "waquinha");
            var outro = rota.Contains("pagamento", StringComparison.Ordinal) ? pagamento : participacao;
            var resposta = await ChamarAsync(eva, metodo, Preencher(rota, grupo, outro, tipo));
            Assert.False(resposta.IsSuccessStatusCode, $"{metodo} {rota} respondeu {resposta.StatusCode}");
        }

        // Operações com corpo válido, para a recusa não depender de validação de entrada.
        Assert.Equal(HttpStatusCode.NotFound, (await eva.PostJsonAsync($"/api/waquinhas/{waquinha}/pagamentos", Pagamento(participacao))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eva.PostJsonAsync($"/api/waquinhas/{waquinha}/pagamentos/{pagamento}/excluir", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eva.PostJsonAsync($"/api/grupos/waquinha/{waquinha}/excluir", new { confirmar = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eva.PostJsonAsync($"/api/grupos/rats/{rats}/excluir", new { confirmar = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eva.GetAsync($"/api/grupos/waquinha/{waquinha}/membros/{await PessoaAsync(ana)}/perfil")).StatusCode);

        // Participante comum não faz o que é do criador.
        Assert.False((await bia.PostJsonAsync($"/api/grupos/waquinha/{waquinha}/excluir", new { confirmar = true })).IsSuccessStatusCode);
        Assert.False((await bia.PostJsonAsync($"/api/vaquinhas/{waquinha}/participantes/{participacao}/cota", new { cota = "1.00" })).IsSuccessStatusCode);
        Assert.False((await bia.PostJsonAsync($"/api/grupos/waquinha/{waquinha}/link", new { cota = "1.00" })).IsSuccessStatusCode);
        Assert.False((await bia.PostJsonAsync($"/api/grupos/waquinha/{waquinha}/saidas", new { pessoaId = await PessoaAsync(ana) })).IsSuccessStatusCode);

        // O painel e as listas de quem está de fora continuam vazios.
        Assert.Equal(0, (await JsonAsync(await eva.GetAsync("/api/grupos"))).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.OK, (await ana.GetAsync($"/api/grupos/waquinha/{waquinha}/cabecalho")).StatusCode);
    }

    [Fact]
    public async Task Removido_perde_o_acesso_e_nao_volta_por_link_antigo_nem_deixa_convites()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var bia = api.CriarCliente();
        using var eva = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        await bia.EntrarAsync(Bia);
        await eva.EntrarAsync(Eva);

        var waquinha = await CriarWaquinhaAsync(ana);
        var link = await LinkAsync(ana, "waquinha", waquinha);
        Assert.Equal(HttpStatusCode.OK, await EntrarPeloLinkAsync(bia, link));
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/grupos/waquinha/{waquinha}/saidas", new { pessoaId = await PessoaAsync(bia) })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bia.GetAsync($"/api/waquinhas/{waquinha}/detalhes")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bia.GetAsync($"/api/waquinhas/{waquinha}/pagamentos")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await EntrarPeloLinkAsync(bia, link));

        // No Rats qualquer membro convida: o link e o convite de quem foi removido não podem sobreviver.
        var rats = await CriarRatsAsync(ana);
        Assert.Equal(HttpStatusCode.OK, await EntrarPeloLinkAsync(bia, await LinkAsync(ana, "rats", rats)));
        var linkDaBia = await LinkAsync(bia, "rats", rats);
        Assert.Equal(HttpStatusCode.NoContent, (await bia.PostJsonAsync($"/api/rats/{rats}/convites", new { email = Eva })).StatusCode);
        var convite = (await JsonAsync(await eva.GetAsync("/api/rats/convites"))).GetProperty("itens")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/grupos/rats/{rats}/saidas", new { pessoaId = await PessoaAsync(bia) })).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await bia.GetAsync($"/api/rats/{rats}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await EntrarPeloLinkAsync(bia, linkDaBia));
        Assert.Equal(HttpStatusCode.NotFound, await EntrarPeloLinkAsync(eva, linkDaBia));
        Assert.False((await eva.PostJsonAsync($"/api/rats/convites/{convite}/aceitar", new { })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eva.GetAsync($"/api/rats/{rats}")).StatusCode);
    }

    [Fact]
    public async Task Link_revogado_ou_expirado_e_recusado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var bia = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        await bia.EntrarAsync(Bia);
        var waquinha = await CriarWaquinhaAsync(ana);

        var revogado = await LinkAsync(ana, "waquinha", waquinha);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/grupos/waquinha/{waquinha}/link/revogar", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await EntrarPeloLinkAsync(bia, revogado));

        var expirado = await LinkAsync(ana, "waquinha", waquinha);
        ambiente.Relogio.Avancar(TimeSpan.FromDays(8));
        using var depois = api.CriarCliente();
        await depois.EntrarAsync(Eva);
        Assert.Equal(HttpStatusCode.NotFound, await EntrarPeloLinkAsync(depois, expirado));
    }

    [Fact]
    public async Task Dinheiro_nao_duplica_nao_ultrapassa_a_cota_e_campos_extras_sao_ignorados()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var bia = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        await bia.EntrarAsync(Bia);
        var waquinha = await CriarWaquinhaAsync(ana);
        await EntrarPeloLinkAsync(bia, await LinkAsync(ana, "waquinha", waquinha));
        var rota = $"/api/waquinhas/{waquinha}/pagamentos";
        var participacao = (await JsonAsync(await bia.GetAsync(rota))).GetProperty("podeRegistrarPara")[0].GetProperty("participacaoId").GetGuid();

        Task<HttpResponseMessage> Registrar(string valor, string chave)
        {
            var requisicao = new HttpRequestMessage(HttpMethod.Post, rota) { Content = JsonContent.Create(Pagamento(participacao, valor)) };
            requisicao.Headers.Add("X-XSRF-TOKEN", bia.TokenCsrf);
            requisicao.Headers.Add("Idempotency-Key", chave);
            return bia.EnviarAsync(requisicao);
        }

        Assert.Equal(HttpStatusCode.Created, (await Registrar("20.00", "repetida")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Registrar("20.00", "repetida")).StatusCode);
        Assert.Equal(1, (await JsonAsync(await ana.GetAsync(rota))).GetProperty("total").GetInt32());

        foreach (var invalido in new[] { "-5.00", "0", "1e3", "10.001", "abc", "30.01" })
        {
            var resposta = await bia.PostJsonAsync(rota, Pagamento(participacao, invalido));
            Assert.False(resposta.IsSuccessStatusCode, $"Aceitou {invalido}");
        }

        // Dono e identificadores vindos do corpo não valem.
        var biaId = await PessoaAsync(bia);
        var criado = await ana.PostJsonAsync("/api/acertos", new { tipo = "receber", nome = "x", descricao = "y", data = "2026-01-01", categoria = "outros", valor = "1.00", donoId = biaId, id = biaId });
        Assert.NotEqual(biaId, (await JsonAsync(criado)).GetProperty("id").GetGuid());
        Assert.Equal(0, (await JsonAsync(await bia.GetAsync("/api/acertos"))).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Upload_que_nao_e_imagem_ou_e_grande_demais_e_recusado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ana.EntrarAsync(Ana);

        byte[][] recusados =
        [
            "<svg xmlns='http://www.w3.org/2000/svg' onload='alert(1)'/>"u8.ToArray(),
            "<html><script>alert(1)</script></html>"u8.ToArray(),
            "MZ executavel"u8.ToArray(),
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. new byte[1024 * 1024]],
        ];
        foreach (var conteudo in recusados)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync("/api/perfil/foto", new { conteudo = Convert.ToBase64String(conteudo) })).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await ana.GetAsync("/api/perfil/foto")).StatusCode);
    }

    [Fact]
    public async Task Conferencia_repetida_de_emails_e_limitada()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        var rats = await CriarRatsAsync(ana);

        var status = new List<HttpStatusCode>();
        for (var i = 0; i < 25; i++)
        {
            status.Add((await ana.PostJsonAsync($"/api/grupos/rats/{rats}/link/conferir-email", new { email = $"pessoa{i}@exemplo.com" })).StatusCode);
        }

        Assert.Equal(20, status.Count(s => s == HttpStatusCode.Conflict));
        Assert.Equal(5, status.Count(s => s == HttpStatusCode.TooManyRequests));
    }
}
