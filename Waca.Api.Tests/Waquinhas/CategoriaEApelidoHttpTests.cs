using System.Net;
using System.Net.Http.Json;
using Waca.Api.Convites;
using Waca.Api.Grupos;
using Waca.Api.Pagamentos;
using Waca.Api.Painel;
using Waca.Api.Perfis;
using Waca.Api.Tests.Infraestrutura;
using Waca.Api.Vaquinhas;
using Waca.Api.Waquinhas;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Waquinhas;

[Collection(ColecaoPostgresDaApi.Nome)]
public class CategoriaEApelidoHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<T> LerAsync<T>(ClienteWaca cliente, string rota)
    {
        var resposta = await cliente.GetAsync(rota);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<T>(Ct))!;
    }

    private static async Task<Guid> CriarAsync(ClienteWaca cliente, object pedido) =>
        (await (await cliente.PostJsonAsync("/api/vaquinhas", pedido)).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;

    private static object Lancamento(string valor, string titulo, string? categoria = null) =>
        new { participacaoId = (Guid?)null, valor, titulo, data = "2024-01-10", categoria };

    private static async Task<(string, string)[]> CategoriasDoPainelAsync(ClienteWaca cliente) =>
        [.. (await LerAsync<RespostaDoPainel>(cliente, "/api/painel")).Categorias.Select(c => (c.Categoria, c.Valor))];

    private static Task<HttpResponseMessage> EditarAsync(ClienteWaca cliente, Guid id, string? categoria) =>
        cliente.PostJsonAsync($"/api/grupos/waquinha/{id}/edicao", new { nome = "Viagem", descricao = "", removerImagem = false, categoria });

    [Fact]
    public async Task Pagamentos_herdam_a_categoria_da_Waquinha_e_troca_la_so_muda_os_relatorios()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");

        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "x", categoria = "inexistente" })).StatusCode);
        var id = await CriarAsync(ana, new { nome = "Viagem", minhaCota = "200.00", valorProspectado = "900.00", categoria = "viagem" });
        var rota = $"/api/waquinhas/{id}/pagamentos";

        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync(rota, Lancamento("25.00", "Gelo"))).StatusCode);
        // Um aplicativo ainda não atualizado manda categoria; vale a da Waquinha.
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync(rota, Lancamento("15.00", "Copos", "bebida"))).StatusCode);

        var antes = await LerAsync<RespostaDosRegistros>(ana, rota);
        Assert.Equal("viagem", antes.Categoria);
        Assert.All(antes.Itens, i => Assert.Equal("viagem", i.Categoria));
        // Soma o que foi pago, nunca o valor prospectado.
        Assert.Equal([("viagem", "40.00")], await CategoriasDoPainelAsync(ana));

        Assert.Equal(HttpStatusCode.BadRequest, (await EditarAsync(ana, id, "inexistente")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await EditarAsync(ana, id, "hospedagem")).StatusCode);
        // Editar sem informar a categoria mantém a escolhida.
        Assert.Equal(HttpStatusCode.NoContent, (await EditarAsync(ana, id, null)).StatusCode);
        Assert.Equal("hospedagem", (await LerAsync<RespostaDoCabecalho>(ana, $"/api/grupos/waquinha/{id}/cabecalho")).Categoria);

        var depois = await LerAsync<RespostaDosRegistros>(ana, rota);
        Assert.Equal(
            antes.Itens.Select(i => (i.Id, i.Valor, i.Participante, i.Data, i.RegistradoEm)),
            depois.Itens.Select(i => (i.Id, i.Valor, i.Participante, i.Data, i.RegistradoEm)));
        Assert.All(depois.Itens, i => Assert.Equal("hospedagem", i.Categoria));
        Assert.Equal([("hospedagem", "40.00")], await CategoriasDoPainelAsync(ana));
    }

    [Fact]
    public async Task Waquinha_antiga_usa_a_categoria_de_cada_pagamento_ate_escolher_uma_sem_apagar_as_originais()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        var id = await CriarAsync(ana, new { nome = "Viagem", minhaCota = "200.00" });
        var rota = $"/api/waquinhas/{id}/pagamentos";
        await ana.PostJsonAsync(rota, Lancamento("30.00", "Gelo", "bebida"));
        await ana.PostJsonAsync(rota, Lancamento("10.00", "Carvão", "mercado"));

        Assert.Null((await LerAsync<RespostaDosRegistros>(ana, rota)).Categoria);
        Assert.Equal([("bebida", "30.00"), ("mercado", "10.00")], await CategoriasDoPainelAsync(ana));

        // Corrigir sem mandar categoria preserva a que o pagamento já tinha.
        var gelo = (await LerAsync<RespostaDosRegistros>(ana, rota)).Itens.Single(i => i.Titulo == "Gelo");
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"{rota}/{gelo.Id}/editar", Lancamento("35.00", "Gelo"))).StatusCode);
        Assert.Equal([("bebida", "35.00"), ("mercado", "10.00")], await CategoriasDoPainelAsync(ana));

        Assert.Equal(HttpStatusCode.NoContent, (await EditarAsync(ana, id, "lazer")).StatusCode);
        Assert.Equal([("lazer", "45.00")], await CategoriasDoPainelAsync(ana));
        var gravadas = await ambiente.Banco.ConsultarAsync("SELECT DISTINCT categoria FROM pagamentos ORDER BY categoria");
        Assert.Equal(["bebida", "mercado"], gravadas.Select(l => (string)l[0]!));
    }

    [Fact]
    public async Task Apelido_comeca_igual_ao_nome_aparece_para_o_grupo_e_em_branco_volta_ao_nome_completo()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");

        async Task<RespostaDoPerfil> SalvarAsync(object pedido)
        {
            Assert.Equal(HttpStatusCode.OK, (await ana.PostJsonAsync("/api/perfil", pedido)).StatusCode);
            return await LerAsync<RespostaDoPerfil>(ana, "/api/perfil");
        }

        Assert.Equal("Ana Souza", (await SalvarAsync(new { nome = "Ana Souza" })).Apelido);
        Assert.Equal("Aninha", (await SalvarAsync(new { apelido = "  Aninha  " })).Apelido);
        // Mudar o nome não troca o apelido escolhido.
        Assert.Equal(("Ana Paula Souza", "Aninha"), await SalvarAsync(new { nome = "Ana Paula Souza" }) is var p ? (p.Nome, p.Apelido) : default);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync("/api/perfil", new { apelido = new string('a', 121) })).StatusCode);

        var id = await CriarAsync(ana, new { nome = "Viagem", minhaCota = "60.00", categoria = "viagem" });
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync($"/api/waquinhas/{id}/pagamentos", Lancamento("20.00", "Gelo"))).StatusCode);
        var convite = (await (await ana.PostJsonAsync($"/api/vaquinhas/{id}/convites", new { nome = "Davi", email = "davi@exemplo.com", cota = "80.00" }))
            .Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
        await davi.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { });

        async Task<string> NomeNosMembrosAsync() =>
            (await LerAsync<RespostaDosMembros>(davi, $"/api/waquinhas/{id}/membros")).Itens.Single(m => m.Organizador).Nome;

        Assert.Equal("Aninha", await NomeNosMembrosAsync());
        Assert.Equal("Aninha", Assert.Single((await LerAsync<RespostaDosRegistros>(ana, $"/api/waquinhas/{id}/pagamentos")).Itens).Participante);
        var idDaAna = (await LerAsync<RespostaDosMembros>(davi, $"/api/waquinhas/{id}/membros")).Itens.Single(m => m.Organizador).PessoaId;
        var rotaDoPerfil = $"/api/grupos/waquinha/{id}/membros/{idDaAna}/perfil";
        var visto = await LerAsync<RespostaDoPerfilDoMembro>(davi, rotaDoPerfil);
        Assert.Equal(("Aninha", "Ana Paula Souza"), (visto.Nome, visto.NomeCompleto));

        Assert.Null((await SalvarAsync(new { apelido = "   " })).Apelido);
        Assert.Equal("Ana Paula Souza", await NomeNosMembrosAsync());
        Assert.Equal("Ana Paula Souza", (await LerAsync<RespostaDoPerfilDoMembro>(davi, rotaDoPerfil)).Nome);
    }
}
