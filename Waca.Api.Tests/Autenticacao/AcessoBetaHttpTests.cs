using System.Net;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Autenticacao;

[Collection(ColecaoPostgresDaApi.Nome)]
public class AcessoBetaHttpTests(ServidorPostgres servidor)
{
    private static async Task<HttpStatusCode> TentarAsync(AmbienteHttp ambiente, ClienteWaca cliente, string email)
    {
        await cliente.ObterCsrfAsync();
        var referencia = await cliente.SolicitarCodigoAsync(email);
        return (await cliente.ConfirmarAsync(referencia, email, ambiente.Caixa.CodigoDo(referencia))).StatusCode;
    }

    [Fact]
    public async Task Com_cadastro_fechado_codigo_correto_de_quem_nao_tem_conta_e_recusado_e_nada_e_criado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var cliente = ambiente.CriarApi(cadastroAberto: false).CriarCliente();

        Assert.Equal(HttpStatusCode.BadRequest, await TentarAsync(ambiente, cliente, "novo@exemplo.com"));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.\"AspNetUsers\""));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.sessoes"));
    }

    [Fact]
    public async Task Com_cadastro_fechado_quem_ja_tem_conta_entra()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var aberto = ambiente.CriarApi().CriarCliente();
        Assert.Equal(HttpStatusCode.NoContent, await TentarAsync(ambiente, aberto, "ana@exemplo.com"));
        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(2));
        using var fechado = ambiente.CriarApi(cadastroAberto: false).CriarCliente();

        Assert.Equal(HttpStatusCode.NoContent, await TentarAsync(ambiente, fechado, "ana@exemplo.com"));
    }
}
