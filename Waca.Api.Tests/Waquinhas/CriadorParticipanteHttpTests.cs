using System.Net;
using System.Net.Http.Json;
using Waca.Api.Convites;
using Waca.Api.Grupos;
using Waca.Api.Pagamentos;
using Waca.Api.Painel;
using Waca.Api.Tests.Infraestrutura;
using Waca.Api.Vaquinhas;
using Waca.Api.Waquinhas;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Waquinhas;

[Collection(ColecaoPostgresDaApi.Nome)]
public class CriadorParticipanteHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<T> LerAsync<T>(ClienteWaca cliente, string rota)
    {
        var resposta = await cliente.GetAsync(rota);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<T>(Ct))!;
    }

    private static object Lancamento(string valor, string titulo, string data = "2024-01-10") =>
        new { participacaoId = (Guid?)null, valor, titulo, data, categoria = "bebida" };

    [Fact]
    public async Task Criador_entra_com_a_propria_cota_paga_e_corrige_sem_perder_o_registro_original()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        var id = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem", cotaPorParticipante = "100.00", minhaCota = "60.00" }))
            .Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;

        var antes = await LerAsync<RespostaDaVisaoDoParticipante>(ana, $"/api/participacoes/{id}");
        Assert.Equal(("60.00", "0.00", "60.00"), (antes.MinhaCota, antes.MeuPago, antes.TotalCombinado));

        var rota = $"/api/waquinhas/{id}/pagamentos";
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync(rota, Lancamento("25.00", "Gelo"))).StatusCode);
        var original = Assert.Single((await LerAsync<RespostaDosRegistros>(ana, rota)).Itens);
        Assert.Empty(original.VersoesAnteriores);

        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"{rota}/{original.Id}/editar", Lancamento("30.00", "Gelo e copos", "2024-01-08"))).StatusCode);
        var itens = (await LerAsync<RespostaDosRegistros>(ana, rota)).Itens;
        var vigente = Assert.Single(itens, i => i.ExcluidoEm is null);
        var anterior = Assert.Single(vigente.VersoesAnteriores);
        Assert.Equal(("30.00", "Gelo e copos", new DateOnly(2024, 1, 8)), (vigente.Valor, vigente.Titulo, vigente.Data));
        Assert.Equal(("25.00", "Gelo", new DateOnly(2024, 1, 10), original.RegistradoEm), (anterior.Valor, anterior.Titulo, anterior.Data, anterior.RegistradoEm));
        var substituido = Assert.Single(itens, i => i.Id == original.Id);
        Assert.True(substituido.Substituido);
        Assert.Equal(original.RegistradoEm, substituido.RegistradoEm);
        Assert.Equal("30.00", (await LerAsync<RespostaDaVisaoDoParticipante>(ana, $"/api/participacoes/{id}")).MeuPago);

        // Excluir o pagamento volta a cota para o que falta.
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"{rota}/{vigente.Id}/excluir", new { })).StatusCode);
        Assert.Equal("0.00", (await LerAsync<RespostaDaVisaoDoParticipante>(ana, $"/api/participacoes/{id}")).MeuPago);

        var grupo = Assert.Single((await LerAsync<RespostaDoPainel>(ana, "/api/painel")).Grupos);
        Assert.Equal(("-60.00", true), (grupo.Saldo, grupo.SouCriador));
        // O histórico do grupo é montado no banco e precisa incluir a participação sem convite.
        Assert.Equal(HttpStatusCode.OK, (await ana.GetAsync($"/api/vaquinhas/{id}/historico")).StatusCode);

        // Um convidado não vê a cota nem as correções do criador, e o criador aparece uma vez só entre os membros.
        var convite = (await (await ana.PostJsonAsync($"/api/vaquinhas/{id}/convites", new { nome = "Davi", email = "davi@exemplo.com", cota = "80.00" }))
            .Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
        await davi.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { });
        Assert.Empty((await LerAsync<RespostaDosRegistros>(davi, rota)).Itens);
        var visaoDeDavi = await LerAsync<RespostaDaVisaoDoParticipante>(davi, $"/api/participacoes/{id}");
        Assert.Equal(("80.00", "0.00", "140.00", 2), (visaoDeDavi.MinhaCota, visaoDeDavi.MeuPago, visaoDeDavi.TotalCombinado, visaoDeDavi.Participantes.Count));
        Assert.Equal(2, (await LerAsync<RespostaDosMembros>(davi, $"/api/waquinhas/{id}/membros")).Itens.Count);
        Assert.Equal(2, (await LerAsync<RespostaDosParticipantes>(ana, $"/api/vaquinhas/{id}/participantes")).Itens.Count);
    }

    [Fact]
    public async Task Criador_de_Waquinha_antiga_entra_uma_vez_e_so_ele()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var fora = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await fora.EntrarAsync("fora@exemplo.com");
        var id = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Antiga" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        var rota = $"/api/vaquinhas/{id}/minha-cota";

        Assert.Equal(HttpStatusCode.NotFound, (await fora.PostJsonAsync(rota, new { cota = "10.00" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync(rota, new { cota = "0" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync(rota, new { cota = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync(rota, new { cota = "70.00" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync(rota, new { cota = "90.00" })).StatusCode);

        var visao = await LerAsync<RespostaDaVisaoDoParticipante>(ana, $"/api/participacoes/{id}");
        Assert.Equal(("70.00", "70.00"), (visao.MinhaCota, visao.TotalCombinado));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Criador_sem_cota_conta_como_participante_e_depois_registra_o_proprio_pagamento(bool somenteCriadorRegistra)
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        var id = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Antiga", somenteCriadorRegistra }))
            .Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        var convite = (await (await ana.PostJsonAsync($"/api/vaquinhas/{id}/convites", new { nome = "Davi", email = "davi@exemplo.com", cota = "80.00" }))
            .Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
        await davi.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { });
        var rota = $"/api/waquinhas/{id}/pagamentos";
        var cabecalho = $"/api/grupos/waquinha/{id}/cabecalho";
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync(rota, Lancamento("10.00", "Do Davi"))).StatusCode);

        var antes = await LerAsync<RespostaDosRegistros>(ana, rota);
        Assert.Null(antes.MinhaParticipacaoId);
        Assert.Single(antes.PodeRegistrarPara);
        var topo = await LerAsync<RespostaDoCabecalho>(ana, cabecalho);
        Assert.Equal((2, "80.00", "10.00"), (topo.Participantes, topo.Total, topo.Arrecadado));

        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/vaquinhas/{id}/minha-cota", new { cota = "50.00" })).StatusCode);
        var depois = await LerAsync<RespostaDosRegistros>(ana, rota);
        var minha = Assert.Single(depois.PodeRegistrarPara, p => p.ParticipacaoId == depois.MinhaParticipacaoId);
        Assert.Equal(2, depois.PodeRegistrarPara.Count);
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync(rota,
            new { participacaoId = minha.ParticipacaoId, valor = "30.00", titulo = "Meu", data = "2024-01-10" })).StatusCode);

        // O pagamento anterior continua, o criador conta uma vez só e a meta não recebe pagamentos.
        topo = await LerAsync<RespostaDoCabecalho>(ana, cabecalho);
        Assert.Equal((2, "130.00", "40.00", (string?)null), (topo.Participantes, topo.Total, topo.Arrecadado, topo.ValorProspectado));
        var visao = await LerAsync<RespostaDaVisaoDoParticipante>(ana, $"/api/participacoes/{id}");
        Assert.Equal(("50.00", "30.00"), (visao.MinhaCota, visao.MeuPago));
        Assert.Equal(2, (await LerAsync<RespostaDosRegistros>(ana, rota)).Itens.Count);

        // O convidado segue a configuração da Waquinha para o próprio pagamento.
        Assert.Equal(somenteCriadorRegistra ? HttpStatusCode.Forbidden : HttpStatusCode.Created,
            (await davi.PostJsonAsync(rota, Lancamento("5.00", "Gelo"))).StatusCode);
    }

    [Fact]
    public async Task Repetir_a_criacao_nao_duplica_o_criador_e_sem_cota_nada_muda()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");

        var semCota = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Sem cota" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        Assert.Equal(HttpStatusCode.NotFound, (await ana.GetAsync($"/api/participacoes/{semCota}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "x", minhaCota = "0" })).StatusCode);

        var comCota = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Com cota", cotaPorParticipante = "45.00" }))
            .Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        Assert.Equal("45.00", (await LerAsync<RespostaDaVisaoDoParticipante>(ana, $"/api/participacoes/{comCota}")).MinhaCota);
        Assert.Single((await LerAsync<RespostaDosParticipantes>(ana, $"/api/vaquinhas/{comCota}/participantes")).Itens);
    }
}
