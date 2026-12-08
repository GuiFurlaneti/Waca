using System.Net;
using System.Net.Http.Json;
using Waca.Api.Convites;
using Waca.Api.Grupos;
using Waca.Api.Pagamentos;
using Waca.Api.Rats;
using Waca.Api.Tests.Infraestrutura;
using Waca.Api.Vaquinhas;
using Waca.Api.Waquinhas;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Grupos;

[Collection(ColecaoPostgresDaApi.Nome)]
public class AdministradoresHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Criado(Guid Id);

    private static async Task<T> LerAsync<T>(ClienteWaca cliente, string rota)
    {
        var resposta = await cliente.GetAsync(rota);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<T>(Ct))!;
    }

    private static async Task ConvidarAsync(ClienteWaca dono, ClienteWaca convidado, Guid id, string nome, string email, string cota)
    {
        var convite = (await (await dono.PostJsonAsync($"/api/vaquinhas/{id}/convites", new { nome, email, cota }))
            .Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
        await convidado.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { });
    }

    [Fact]
    public async Task Waquinha_aceita_varios_administradores_sem_nunca_ficar_sem_um()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        using var eva = api.CriarCliente();
        using var fora = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        await eva.EntrarAsync("eva@exemplo.com");
        await fora.EntrarAsync("fora@exemplo.com");
        var id = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem", minhaCota = "100.00" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        await ConvidarAsync(ana, davi, id, "Davi", "davi@exemplo.com", "80.00");
        await ConvidarAsync(ana, eva, id, "Eva", "eva@exemplo.com", "50.00");

        var grupo = $"/api/grupos/waquinha/{id}";
        var membros = (await LerAsync<RespostaDaSituacao>(ana, $"{grupo}/situacao")).Membros;
        var idAna = membros.Single(m => m.Criador).PessoaId;
        var idDavi = (await LerAsync<RespostaDaSituacao>(davi, $"{grupo}/situacao")).Membros.Single(m => m.SouEu).PessoaId;
        var idEva = (await LerAsync<RespostaDaSituacao>(eva, $"{grupo}/situacao")).Membros.Single(m => m.SouEu).PessoaId;
        var edicao = new { nome = "Viagem nova", descricao = "", removerImagem = false };

        // Membro comum não se promove nem edita; quem não participa nem fica sabendo do grupo.
        Assert.Equal(HttpStatusCode.Forbidden, (await davi.PostJsonAsync($"{grupo}/administradores", new { pessoas = new[] { idDavi } })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fora.PostJsonAsync($"{grupo}/administradores", new { pessoas = new[] { idDavi } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await davi.PostJsonAsync($"{grupo}/edicao", edicao)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.GetAsync($"/api/vaquinhas/{id}/participantes")).StatusCode);
        Assert.False((await ana.PostJsonAsync($"{grupo}/administradores", new { pessoas = new[] { Guid.NewGuid() } })).IsSuccessStatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"{grupo}/administradores", new { pessoas = new[] { idDavi, idEva } })).StatusCode);
        var depois = (await LerAsync<RespostaDaSituacao>(eva, $"{grupo}/situacao")).Membros;
        Assert.Equal(3, depois.Count(m => m.Administrador));
        // O selo vem do servidor também na lista de participantes.
        Assert.All((await LerAsync<RespostaDosParticipantes>(ana, $"/api/vaquinhas/{id}/participantes")).Itens, p => Assert.True(p.Administrador));

        // A função vale nas operações do grupo.
        var topo = await LerAsync<RespostaDoCabecalho>(davi, $"{grupo}/cabecalho");
        Assert.Equal((true, false), (topo.SouCriador, topo.SouDono));
        Assert.Equal(HttpStatusCode.NoContent, (await davi.PostJsonAsync($"{grupo}/edicao", edicao)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await davi.GetAsync($"/api/vaquinhas/{id}")).StatusCode);
        Assert.Equal(3, (await LerAsync<RespostaDosParticipantes>(davi, $"/api/vaquinhas/{id}/participantes")).Itens.Count);
        Assert.Equal(3, (await LerAsync<RespostaDosRegistros>(davi, $"/api/waquinhas/{id}/pagamentos")).PodeRegistrarPara.Count);
        Assert.All((await LerAsync<RespostaDosMembros>(davi, $"/api/waquinhas/{id}/membros")).Itens, m => Assert.NotNull(m.Cota));
        Assert.True(Assert.Single((await LerAsync<RespostaPaginada<RespostaDeGrupo>>(davi, "/api/grupos")).Itens).SouCriador);

        // Excluir o grupo e tirar o criador continuam fora do alcance.
        Assert.Equal(HttpStatusCode.Forbidden, (await davi.PostJsonAsync($"{grupo}/excluir", new { confirmar = true })).StatusCode);
        Assert.False((await davi.PostJsonAsync($"{grupo}/saidas", new { pessoaId = idAna })).IsSuccessStatusCode);

        // Sair encerra a função.
        Assert.Equal(HttpStatusCode.NoContent, (await eva.PostJsonAsync($"{grupo}/saidas", new { pessoaId = idEva })).StatusCode);
        Assert.Equal(2, (await LerAsync<RespostaDaSituacao>(ana, $"{grupo}/situacao")).Membros.Count(m => m.Administrador));

        // Mesmo desmarcando todos, o criador permanece; quem perdeu a função perde o acesso na hora.
        Assert.Equal(HttpStatusCode.NoContent, (await davi.PostJsonAsync($"{grupo}/administradores", new { pessoas = Array.Empty<Guid>() })).StatusCode);
        Assert.Equal(idAna, (await LerAsync<RespostaDaSituacao>(ana, $"{grupo}/situacao")).Membros.Single(m => m.Administrador).PessoaId);
        Assert.Equal(HttpStatusCode.Forbidden, (await davi.PostJsonAsync($"{grupo}/edicao", edicao)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.GetAsync($"/api/vaquinhas/{id}/participantes")).StatusCode);
    }

    [Fact]
    public async Task Pagamentos_faltantes_so_aparecem_para_os_demais_com_a_opcao_ligada()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        using var fora = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        await fora.EntrarAsync("fora@exemplo.com");
        var id = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem", minhaCota = "100.00", exibirFaltantes = true }))
            .Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        await ConvidarAsync(ana, davi, id, "Davi", "davi@exemplo.com", "80.00");
        var grupo = $"/api/grupos/waquinha/{id}";
        var rota = $"/api/waquinhas/{id}/pagamentos";
        async Task<RespostaDeMembro> CriadoraVistaPorDaviAsync() =>
            (await LerAsync<RespostaDosMembros>(davi, $"/api/waquinhas/{id}/membros")).Itens.Single(m => m.Organizador);

        Assert.True((await LerAsync<RespostaDoCabecalho>(davi, $"{grupo}/cabecalho")).ExibirFaltantes);
        var antes = await CriadoraVistaPorDaviAsync();
        Assert.Equal(("100.00", null), (antes.Falta, antes.Cota));
        Assert.Equal(HttpStatusCode.NotFound, (await fora.GetAsync($"/api/waquinhas/{id}/membros")).StatusCode);

        // Registrar, editar e excluir atualizam o que falta.
        object Pagamento(string valor) => new { participacaoId = (Guid?)null, valor, titulo = "Parcela", data = "2024-01-10" };
        var minha = (await LerAsync<RespostaDosRegistros>(ana, rota)).MinhaParticipacaoId;
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync(rota, new { participacaoId = minha, valor = "100.00", titulo = "Tudo", data = "2024-01-10" })).StatusCode);
        Assert.Equal("0.00", (await CriadoraVistaPorDaviAsync()).Falta);
        var lancado = Assert.Single((await LerAsync<RespostaDosRegistros>(ana, rota)).Itens);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"{rota}/{lancado.Id}/editar", Pagamento("30.00"))).StatusCode);
        Assert.Equal("70.00", (await CriadoraVistaPorDaviAsync()).Falta);
        var vigente = (await LerAsync<RespostaDosRegistros>(ana, rota)).Itens.Single(i => i.ExcluidoEm is null);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"{rota}/{vigente.Id}/excluir", new { })).StatusCode);
        Assert.Equal("100.00", (await CriadoraVistaPorDaviAsync()).Falta);

        // Só administrador muda a opção; desligada, nada do outro é devolvido.
        var desligar = new { nome = "Viagem", descricao = "", removerImagem = false, exibirFaltantes = false };
        Assert.Equal(HttpStatusCode.Forbidden, (await davi.PostJsonAsync($"{grupo}/edicao", desligar)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"{grupo}/edicao", desligar)).StatusCode);
        var depois = await CriadoraVistaPorDaviAsync();
        Assert.Equal((null, null), (depois.Falta, depois.Cota));
        Assert.All((await LerAsync<RespostaDosMembros>(ana, $"/api/waquinhas/{id}/membros")).Itens, m => Assert.NotNull(m.Cota));
        // Editar sem informar a opção mantém o que está gravado.
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"{grupo}/edicao", new { nome = "Outro", descricao = "", removerImagem = false })).StatusCode);
        Assert.False((await LerAsync<RespostaDoCabecalho>(ana, $"{grupo}/cabecalho")).ExibirFaltantes);
    }

    [Fact]
    public async Task Grupo_antigo_sem_detalhes_continua_editavel_por_quem_criou()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        // Só o mínimo, como os grupos criados antes de existirem categoria, descrição e capa.
        var waquinha = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Antiga", minhaCota = "10.00" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        var rats = (await (await ana.PostJsonAsync("/api/rats", new { nome = "Velho" })).Content.ReadFromJsonAsync<Criado>(Ct))!.Id;
        const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhWpWIQAAAABJRU5ErkJggg==";

        foreach (var grupo in new[] { $"/api/grupos/waquinha/{waquinha}", $"/api/grupos/rats/{rats}" })
        {
            Assert.True((await LerAsync<RespostaDoCabecalho>(ana, $"{grupo}/cabecalho")).SouCriador);
            var edicao = new { nome = "Renomeada", descricao = "", removerImagem = false, imagem = Png };
            Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"{grupo}/edicao", edicao)).StatusCode);
            Assert.Equal("Renomeada", (await LerAsync<RespostaDoCabecalho>(ana, $"{grupo}/cabecalho")).Nome);
        }

        Assert.Equal(2, (await LerAsync<RespostaPaginada<RespostaDeGrupo>>(ana, "/api/grupos")).Total);
    }

    [Fact]
    public async Task Perfil_do_membro_informa_o_ultimo_acesso_so_para_quem_divide_o_grupo()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        using var fora = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        await fora.EntrarAsync("fora@exemplo.com");
        var id = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem", minhaCota = "100.00" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        await ConvidarAsync(ana, davi, id, "Davi", "davi@exemplo.com", "80.00");
        var grupo = $"/api/grupos/waquinha/{id}";
        var idAna = (await LerAsync<RespostaDaSituacao>(ana, $"{grupo}/situacao")).Membros.Single(m => m.SouEu).PessoaId;

        var perfil = await LerAsync<RespostaDoPerfilDoMembro>(davi, $"{grupo}/membros/{idAna}/perfil");
        Assert.NotNull(perfil.UltimoAcesso);
        Assert.Equal(HttpStatusCode.NotFound, (await fora.GetAsync($"{grupo}/membros/{idAna}/perfil")).StatusCode);
    }

    [Fact]
    public async Task Rats_reconhece_o_administrador_nomeado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var joao = api.CriarCliente();
        using var pedro = api.CriarCliente();
        await joao.EntrarAsync("joao@exemplo.com");
        await pedro.EntrarAsync("pedro@exemplo.com");
        var id = (await (await joao.PostJsonAsync("/api/rats", new { nome = "Amigos", somenteCriadorRegistra = true })).Content.ReadFromJsonAsync<Criado>(Ct))!.Id;
        await joao.PostJsonAsync($"/api/rats/{id}/convites", new { email = "pedro@exemplo.com" });
        var convite = Assert.Single((await LerAsync<RespostaDosConvitesDeRats>(pedro, "/api/rats/convites")).Itens);
        await pedro.PostJsonAsync($"/api/rats/convites/{convite.Id}/aceitar", new { });
        var grupo = $"/api/grupos/rats/{id}";
        var idPedro = (await LerAsync<RespostaDaSituacao>(pedro, $"{grupo}/situacao")).Membros.Single(m => m.SouEu).PessoaId;
        object Despesa() => new { descricao = "Pizza", valor = "10.00", pagadorId = idPedro, participantes = new[] { idPedro }, data = "2024-01-10", categoria = "alimento" };

        Assert.Equal(HttpStatusCode.Forbidden, (await pedro.PostJsonAsync($"/api/rats/{id}/despesas", Despesa())).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await joao.PostJsonAsync($"{grupo}/administradores", new { pessoas = new[] { idPedro } })).StatusCode);
        Assert.True((await LerAsync<RespostaDoRats>(pedro, $"/api/rats/{id}")).SouCriador);
        Assert.Equal(HttpStatusCode.NoContent, (await pedro.PostJsonAsync($"/api/rats/{id}/despesas", Despesa())).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await joao.PostJsonAsync($"{grupo}/administradores", new { pessoas = Array.Empty<Guid>() })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pedro.PostJsonAsync($"/api/rats/{id}/despesas", Despesa())).StatusCode);
    }
}
