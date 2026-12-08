using System.Net;
using System.Net.Http.Json;
using Waca.Api.Notificacoes;
using Waca.Api.Rats;
using Waca.Api.Tests.Infraestrutura;
using Waca.Application.Comum;
using Waca.Application.Notificacoes;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Notificacoes;

/// <summary>Central de notificações: lembretes, eventos dos registros, leitura, preferências e privacidade.</summary>
[Collection(ColecaoPostgresDaApi.Nome)]
public class NotificacoesHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Criado(Guid Id);

    [Fact]
    public async Task Lembretes_pagamento_e_quitacao_aparecem_uma_vez_e_so_para_o_dono()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        Assert.Empty((await CentralAsync(ana)).Itens);

        var hoje = Calendario.Dia(ambiente.Relogio.GetUtcNow());
        var emTresDias = await CriarAsync(ana, "pagar", "livro", hoje.AddDays(3));
        await CriarAsync(ana, "receber", "mesa", hoje);
        await CriarAsync(ana, "pagar", "longe", hoje.AddDays(4));
        // A fase de três dias depois seria anterior à criação: não vira aviso.
        await CriarAsync(ana, "pagar", "antiga", hoje.AddDays(-5));

        var primeira = await CentralAsync(ana);
        Assert.Equal(["Recebimento previsto para hoje", "Sua parcela vence em 3 dias"], primeira.Itens.Select(i => i.Titulo).Order());
        Assert.Equal(2, primeira.NaoLidas);
        Assert.All(primeira.Itens, i => Assert.Equal(("acertos", "lembretes", false), (i.Modo, i.Categoria, i.Lido)));

        // Consultar de novo não repete.
        Assert.Equal(2, (await CentralAsync(ana)).Itens.Count);

        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{emTresDias}/baixar", new { })).StatusCode);
        var depois = await CentralAsync(ana);
        Assert.Contains(depois.Itens, i => i.Titulo == "Pagamento registrado" && i.Destino == $"#/acertos/{emTresDias}");
        Assert.Contains(depois.Itens, i => i.Titulo == "Uma conta a menos!" && i.Categoria == "conquistas");
        Assert.Equal(4, depois.NaoLidas);
        Assert.All(depois.Itens.Where(i => i.Destino == $"#/acertos/{emTresDias}"), i => Assert.Equal("Quitada", i.Situacao));

        // Outra pessoa não vê nem marca.
        Assert.Empty((await CentralAsync(davi)).Itens);
        var alvo = depois.Itens[0].Id;
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync($"/api/notificacoes/{alvo}/lida", new { })).StatusCode);
        Assert.Equal(4, (await CentralAsync(ana)).NaoLidas);

        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync($"/api/notificacoes/{alvo}/lida", new { }, comCsrf: false)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/notificacoes/{alvo}/lida", new { })).StatusCode);
        Assert.Equal(3, (await CentralAsync(ana)).NaoLidas);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync("/api/notificacoes/lidas", new { })).StatusCode);
        var lidas = await CentralAsync(ana);
        Assert.Equal((0, 4), (lidas.NaoLidas, lidas.Itens.Count(i => i.Lido)));

        using var anonimo = api.CriarCliente();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/notificacoes")).StatusCode);
    }

    [Fact]
    public async Task Tipo_desligado_nao_aparece_nem_ao_religar()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync("/api/notificacoes/preferencias", new { desligadas = new[] { "outra" } })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync("/api/notificacoes/preferencias", new { desligadas = new[] { "no_dia" } })).StatusCode);
        var guardadas = await (await ana.GetAsync("/api/notificacoes/preferencias")).Content.ReadFromJsonAsync<RespostaDePreferencias>(Ct);
        Assert.Equal(["no_dia"], guardadas!.Desligadas);

        await CriarAsync(ana, "pagar", "mesa", Calendario.Dia(ambiente.Relogio.GetUtcNow()));
        Assert.Empty((await CentralAsync(ana)).Itens);

        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync("/api/notificacoes/preferencias", new { desligadas = Array.Empty<string>() })).StatusCode);
        Assert.Empty((await CentralAsync(ana)).Itens);
    }

    [Fact]
    public async Task Despesa_nova_avisa_quem_participa_e_nao_quem_esta_de_fora()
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
        var membros = (await (await joao.GetAsync($"/api/rats/{id}")).Content.ReadFromJsonAsync<RespostaDoRats>(Ct))!.Membros;

        var despesa = await joao.PostJsonAsync($"/api/rats/{id}/despesas", new { descricao = "Pizza", valor = "100.00", pagadorId = membros[0].PessoaId, participantes = new[] { membros[0].PessoaId, membros[1].PessoaId }, data = "2024-01-10", categoria = "alimento" });
        Assert.Equal(HttpStatusCode.NoContent, despesa.StatusCode);

        var aviso = Assert.Single((await CentralAsync(pedro)).Itens);
        Assert.Equal(("Tem uma despesa nova!", "rats", $"#/rats/{id}"), (aviso.Titulo, aviso.Modo, aviso.Destino));
        Assert.Contains("Pizza", aviso.Descricao);
        Assert.Single((await CentralAsync(joao)).Itens);
        Assert.Empty((await CentralAsync(fora)).Itens);
    }

    private static async Task<Guid> CriarAsync(ClienteWaca cliente, string tipo, string descricao, DateOnly data)
    {
        var resposta = await cliente.PostJsonAsync("/api/acertos", new { tipo, nome = "rafa", descricao, data = data.ToString("yyyy-MM-dd"), categoria = "outros", valor = "90.00" });
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<Criado>(Ct))!.Id;
    }

    private static async Task<Central> CentralAsync(ClienteWaca cliente) =>
        (await (await cliente.GetAsync("/api/notificacoes")).Content.ReadFromJsonAsync<Central>(Ct))!;
}
