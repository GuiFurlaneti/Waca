using System.Net;
using System.Net.Http.Json;
using Waca.Api.Rats;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Rats;

[Collection(ColecaoPostgresDaApi.Nome)]
public class RatsHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Criado(Guid Id);

    private static async Task<RespostaDoRats> VerAsync(ClienteWaca c, Guid id) =>
        (await (await c.GetAsync($"/api/rats/{id}")).Content.ReadFromJsonAsync<RespostaDoRats>(Ct))!;

    [Fact]
    public async Task Despesa_dividida_isolamento_e_livro_imutavel_no_banco()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var joao = api.CriarCliente();
        using var pedro = api.CriarCliente();
        using var fora = api.CriarCliente();
        await joao.EntrarAsync("joao@exemplo.com");
        await pedro.EntrarAsync("pedro@exemplo.com");
        await fora.EntrarAsync("fora@exemplo.com");
        var id = (await (await joao.PostJsonAsync("/api/rats", new { nome = "Amigos" })).Content.ReadFromJsonAsync<Criado>(Ct))!.Id;
        await joao.PostJsonAsync($"/api/rats/{id}/convites", new { email = "pedro@exemplo.com" });
        var convite = Assert.Single((await (await pedro.GetAsync("/api/rats/convites")).Content.ReadFromJsonAsync<RespostaDosConvitesDeRats>(Ct))!.Itens);
        await pedro.PostJsonAsync($"/api/rats/convites/{convite.Id}/aceitar", new { });
        var membros = (await VerAsync(joao, id)).Membros;
        var (idJoao, idPedro) = (membros[0].PessoaId, membros[1].PessoaId);

        var despesa = await joao.PostJsonAsync($"/api/rats/{id}/despesas", new { descricao = "Pizza", valor = "100.01", pagadorId = idJoao, participantes = new[] { idJoao, idPedro }, data = "2024-01-10", categoria = "alimento" });

        Assert.Equal(HttpStatusCode.NoContent, despesa.StatusCode);
        var visao = await VerAsync(pedro, id);
        Assert.Equal(["50.00", "-50.00"], visao.Membros.Select(m => m.Saldo));
        // Quem entra no mesmo instante é ordenado pelo identificador: o pagador é o primeiro da lista, seja quem for.
        foreach (var cliente in new[] { joao, pedro })
        {
            var minha = await VerAsync(cliente, id);
            var soOPagador = minha.Membros.Single(m => m.SouEu).PessoaId == idJoao;
            Assert.Equal(soOPagador ? ("100.01", "50.01", "100.01") : ("100.01", "50.00", "0.00"), (minha.TotalDeDespesas, minha.MinhaParte, minha.JaAdiantei));
            Assert.Equal([idJoao], minha.Pagadores);
        }
        var operacoes = (await (await pedro.GetAsync($"/api/rats/{id}/operacoes")).Content.ReadFromJsonAsync<Waca.Api.Grupos.RespostaPaginada<RespostaDeOperacao>>(Ct))!;
        Assert.Equal(["50.01", "50.00"], operacoes.Itens[0].Parcelas.OrderByDescending(p => p.Valor).Select(p => p.Valor));
        Assert.Equal(HttpStatusCode.NotFound, (await fora.GetAsync($"/api/rats/{id}")).StatusCode);
        await Assert.ThrowsAnyAsync<Exception>(() => ambiente.Banco.ExecutarAsync("UPDATE rats_lancamentos SET variacao = 0"));
        await Assert.ThrowsAnyAsync<Exception>(() => ambiente.Banco.ExecutarAsync("DELETE FROM rats_operacoes"));
        await Assert.ThrowsAnyAsync<Exception>(() => ambiente.Banco.ExecutarAsync(
            $"INSERT INTO rats_lancamentos (operacao_id, pessoa_id, rats_id, variacao, saldo_anterior, saldo_depois) VALUES ('{Guid.NewGuid()}', '{idJoao}', '{id}', 1, 0, 1)"));
    }
}
