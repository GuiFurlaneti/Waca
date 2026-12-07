using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Autenticacao;

/// <summary>"Manter conectado" e substituição periódica do cookie, com CPF de teste.</summary>
[Collection(ColecaoPostgresDaApi.Nome)]
public class SessaoDuradouraHttpTests(ServidorPostgres servidor)
{
    private const string Cpf = "52998224725";
    private const string Senha = "Teste-admin-2026";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<FabricaDaApi> CriarApiAsync(AmbienteHttp ambiente)
    {
        var api = ambiente.CriarApi(codigoPorEmail: false);
        await using var escopo = api.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<ContasPorCpf>().CriarAsync(Cpf, Senha, null, false, Ct);
        return api;
    }

    private static async Task<ClienteWaca> EntrarAsync(FabricaDaApi api, bool manterConectado, bool aparelho)
    {
        var cliente = api.CriarCliente();
        await cliente.ObterCsrfAsync();
        var resposta = await cliente.PostJsonAsync("/api/autenticacao/entrar", new { cpf = Cpf, senha = Senha, manterConectado, aparelho });
        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        return cliente;
    }

    private static bool CookiePersistente(ClienteWaca cliente) =>
        cliente.UltimosSetCookie.Single(c => c.StartsWith(ClienteWaca.CookieDeSessao + "=", StringComparison.Ordinal))
            .Contains("expires=", StringComparison.OrdinalIgnoreCase);

    [Theory]
    [InlineData(false, true, false, 7, 9)]
    [InlineData(true, false, true, 6 * 24, 7 * 24 + 1)]
    [InlineData(true, true, true, 89 * 24, 91 * 24)]
    public async Task Inatividade_e_persistencia_seguem_a_escolha_da_entrada(
        bool manterConectado, bool aparelho, bool persistente, int horasAindaValida, int horasExpirada)
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = await CriarApiAsync(ambiente);
        using var dentro = await EntrarAsync(api, manterConectado, aparelho);
        Assert.Equal(persistente, CookiePersistente(dentro));
        using var fora = await EntrarAsync(api, manterConectado, aparelho);

        ambiente.Relogio.Avancar(TimeSpan.FromHours(horasAindaValida));
        Assert.Equal(HttpStatusCode.OK, await dentro.StatusDoEuAsync());

        ambiente.Relogio.Avancar(TimeSpan.FromHours(horasExpirada - horasAindaValida));
        Assert.Equal(HttpStatusCode.Unauthorized, await fora.StatusDoEuAsync());
    }

    [Theory]
    [InlineData(false, 6, 30)]
    [InlineData(true, 60, 365)]
    public async Task Uso_continuo_nao_ultrapassa_o_teto(bool aparelho, int passoEmDias, int tetoEmDias)
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = await CriarApiAsync(ambiente);
        using var cliente = await EntrarAsync(api, manterConectado: true, aparelho);

        var dias = 0;
        while (dias + passoEmDias < tetoEmDias)
        {
            ambiente.Relogio.Avancar(TimeSpan.FromDays(passoEmDias));
            dias += passoEmDias;
            Assert.Equal(HttpStatusCode.OK, await cliente.StatusDoEuAsync());
        }

        ambiente.Relogio.Avancar(TimeSpan.FromDays(tetoEmDias - dias) + TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.Unauthorized, await cliente.StatusDoEuAsync());
    }

    [Fact]
    public async Task Cookie_substituido_que_reaparece_depois_da_tolerancia_revoga_a_sessao()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = await CriarApiAsync(ambiente);
        using var dono = await EntrarAsync(api, manterConectado: true, aparelho: true);
        var antigo = dono.Cookies[ClienteWaca.CookieDeSessao];

        ambiente.Relogio.Avancar(TimeSpan.FromHours(25));
        Assert.Equal(HttpStatusCode.OK, await dono.StatusDoEuAsync());
        Assert.True(CookiePersistente(dono));
        Assert.NotEqual(antigo, dono.Cookies[ClienteWaca.CookieDeSessao]);
        Assert.Equal(HttpStatusCode.OK, await dono.StatusDoEuAsync());

        // Requisição que já estava a caminho: ainda vale e recebe o cookie em vigor.
        using var atrasada = api.CriarCliente();
        atrasada.Cookies[ClienteWaca.CookieDeSessao] = antigo;
        Assert.Equal(HttpStatusCode.OK, await atrasada.StatusDoEuAsync());

        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(3));
        using var copia = api.CriarCliente();
        copia.Cookies[ClienteWaca.CookieDeSessao] = antigo;
        Assert.Equal(HttpStatusCode.Unauthorized, await copia.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, await dono.StatusDoEuAsync());
    }

    [Fact]
    public async Task Resposta_perdida_na_substituicao_nao_desconecta()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = await CriarApiAsync(ambiente);
        using var cliente = await EntrarAsync(api, manterConectado: true, aparelho: true);
        var antigo = cliente.Cookies[ClienteWaca.CookieDeSessao];

        ambiente.Relogio.Avancar(TimeSpan.FromHours(25));
        Assert.Equal(HttpStatusCode.OK, await cliente.StatusDoEuAsync());
        cliente.Cookies[ClienteWaca.CookieDeSessao] = antigo;

        ambiente.Relogio.Avancar(TimeSpan.FromHours(2));
        Assert.Equal(HttpStatusCode.OK, await cliente.StatusDoEuAsync());
        Assert.NotEqual(antigo, cliente.Cookies[ClienteWaca.CookieDeSessao]);
        ambiente.Relogio.Avancar(TimeSpan.FromDays(3));
        Assert.Equal(HttpStatusCode.OK, await cliente.StatusDoEuAsync());
    }

    [Fact]
    public async Task Sair_encerra_a_sessao_longa_e_sair_de_todos_encerra_as_demais()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = await CriarApiAsync(ambiente);
        using var celular = await EntrarAsync(api, manterConectado: true, aparelho: true);
        using var computador = await EntrarAsync(api, manterConectado: true, aparelho: false);
        using var outro = await EntrarAsync(api, manterConectado: true, aparelho: true);
        var guardado = celular.Cookies[ClienteWaca.CookieDeSessao];

        Assert.Equal(HttpStatusCode.NoContent, (await celular.SairAsync()).StatusCode);
        using var copia = api.CriarCliente();
        copia.Cookies[ClienteWaca.CookieDeSessao] = guardado;
        Assert.Equal(HttpStatusCode.Unauthorized, await copia.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.OK, await computador.StatusDoEuAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await computador.SairDeTodosAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await outro.StatusDoEuAsync());
    }
}
