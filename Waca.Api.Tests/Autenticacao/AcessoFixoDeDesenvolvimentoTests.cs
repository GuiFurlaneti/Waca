using System.Net;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Waca.Api.Autenticacao;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Autenticacao;

/// <summary>Travas do atalho de teste local. Não usa banco.</summary>
public class AcessoFixoSemBancoTests
{
    private sealed class Ambiente(string nome) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nome;

        public string ApplicationName { get; set; } = "Waca";

        public string ContentRootPath { get; set; } = ".";

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Theory]
    [InlineData("Development", "admin@waca.local", "1010", true)]
    [InlineData("Development", "  ADMIN@Waca.Local ", "1010", true)]
    [InlineData("Development", "admin@waca.local", "1011", false)]
    [InlineData("Development", "admin@waca.local", "00001010", false)]
    [InlineData("Development", "outro@waca.local", "1010", false)]
    [InlineData("Production", "admin@waca.local", "1010", false)]
    [InlineData("Staging", "admin@waca.local", "1010", false)]
    public void So_vale_para_a_conta_e_o_codigo_exatos_em_Development(string ambiente, string email, string codigo, bool esperado) =>
        Assert.Equal(esperado, new AcessoFixoDeDesenvolvimento(new Ambiente(ambiente)).Aceita(email, codigo));
}

[Collection(ColecaoPostgresDaApi.Nome)]
public class AcessoFixoHttpTests(ServidorPostgres servidor)
{
    private static async Task<HttpStatusCode> TentarAsync(ClienteWaca cliente, string email)
    {
        await cliente.ObterCsrfAsync();
        var referencia = await cliente.SolicitarCodigoAsync(email);
        return (await cliente.ConfirmarAsync(referencia, email, AcessoFixoDeDesenvolvimento.Codigo)).StatusCode;
    }

    [Fact]
    public async Task Com_a_chave_ligada_o_admin_entra_sempre_e_outras_contas_nao()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(codigoFixoDoAdmin: true);
        using var primeiro = api.CriarCliente();
        using var segundo = api.CriarCliente();
        using var outro = api.CriarCliente();

        Assert.Equal(HttpStatusCode.NoContent, await TentarAsync(primeiro, AcessoFixoDeDesenvolvimento.Email));
        // De novo, sem esperar a cota de emissão de códigos.
        Assert.Equal(HttpStatusCode.NoContent, await TentarAsync(segundo, AcessoFixoDeDesenvolvimento.Email));
        Assert.Equal(HttpStatusCode.BadRequest, await TentarAsync(outro, "ana@exemplo.com"));
    }

    [Fact]
    public async Task Sem_a_chave_o_codigo_fixo_e_recusado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var cliente = ambiente.CriarApi().CriarCliente();

        Assert.Equal(HttpStatusCode.BadRequest, await TentarAsync(cliente, AcessoFixoDeDesenvolvimento.Email));
    }
}
