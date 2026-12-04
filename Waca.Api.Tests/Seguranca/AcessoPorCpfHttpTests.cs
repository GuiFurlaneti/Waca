using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Seguranca;

/// <summary>Entrada por CPF e senha e cadastro administrativo, com CPFs de teste.</summary>
[Collection(ColecaoPostgresDaApi.Nome)]
public class AcessoPorCpfHttpTests(ServidorPostgres servidor)
{
    private const string CpfDoAdmin = "52998224725";
    private const string CpfDaBia = "11144477735";
    private const string CpfLivre = "12345678909";
    private const string SenhaDoAdmin = "Teste-admin-2026";
    private const string SenhaDaBia = "Teste-bia-2026";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task CriarAdminAsync(FabricaDaApi api)
    {
        await using var escopo = api.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<ContasPorCpf>().CriarAsync(CpfDoAdmin, SenhaDoAdmin, null, true, Ct);
    }

    private static async Task<HttpResponseMessage> EntrarAsync(ClienteWaca cliente, string cpf, string senha)
    {
        await cliente.ObterCsrfAsync();
        return await cliente.PostJsonAsync("/api/autenticacao/entrar", new { cpf, senha });
    }

    private static async Task<string> TextoAsync(HttpResponseMessage resposta) => await resposta.Content.ReadAsStringAsync(Ct);

    private static async Task<JsonElement> JsonAsync(ClienteWaca c, string rota) =>
        await (await c.GetAsync(rota)).Content.ReadFromJsonAsync<JsonElement>(Ct);

    [Fact]
    public async Task Entrada_aceita_cpf_com_ou_sem_pontuacao_e_recusa_sem_revelar_quem_tem_conta()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(codigoPorEmail: false);
        await CriarAdminAsync(api);

        foreach (var cpf in new[] { CpfDoAdmin, "529.982.247-25", " 529.982.247-25 " })
        {
            using var c = api.CriarCliente();
            Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(c, cpf, SenhaDoAdmin)).StatusCode);
            Assert.True((await c.EuAsync())!.Administrador);
            Assert.Equal(HttpStatusCode.NoContent, (await c.SairAsync()).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, await c.StatusDoEuAsync());
        }

        using var anonimo = api.CriarCliente();
        var senhaErrada = await EntrarAsync(anonimo, CpfDoAdmin, "senha-errada-1");
        var cpfSemConta = await EntrarAsync(anonimo, CpfLivre, SenhaDoAdmin);
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (senhaErrada.StatusCode, cpfSemConta.StatusCode));
        Assert.Equal(await TextoAsync(senhaErrada), await TextoAsync(cpfSemConta));
        Assert.Contains("cpf_invalido", await TextoAsync(await EntrarAsync(anonimo, "11111111111", SenhaDoAdmin)));

        // A entrada por código está desligada.
        Assert.False((await anonimo.PostJsonAsync("/api/autenticacao/codigo", new { email = "a@exemplo.com" })).IsSuccessStatusCode);
        Assert.DoesNotContain(ambiente.Logs.Linhas, l => l.Contains(SenhaDoAdmin) || l.Contains(CpfDoAdmin));
    }

    [Fact]
    public async Task Cinco_senhas_erradas_bloqueiam_a_conta_por_quinze_minutos()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(codigoPorEmail: false);
        await CriarAdminAsync(api);
        using var c = api.CriarCliente();
        for (var i = 0; i < ContasPorCpf.FalhasAteBloquear; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await EntrarAsync(c, CpfDoAdmin, "senha-errada-1")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await EntrarAsync(c, CpfDoAdmin, SenhaDoAdmin)).StatusCode);
        ambiente.Relogio.Avancar(ContasPorCpf.Bloqueio + TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(c, CpfDoAdmin, SenhaDoAdmin)).StatusCode);
    }

    [Fact]
    public async Task So_o_administrador_cadastra_e_a_conta_nova_entra_completa_o_perfil_e_usa_o_app()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(codigoPorEmail: false);
        await CriarAdminAsync(api);
        using var admin = api.CriarCliente();
        await EntrarAsync(admin, CpfDoAdmin, SenhaDoAdmin);

        const string rota = "/api/admin/usuarios";
        var criado = await admin.PostJsonAsync(rota, new { nome = "bia souza", cpf = "111.444.777-35", senha = SenhaDaBia, papel = "admin" });
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);
        Assert.DoesNotContain(SenhaDaBia, await TextoAsync(criado));
        var duplicado = await admin.PostJsonAsync(rota, new { nome = "Outra", cpf = CpfDaBia, senha = SenhaDaBia });
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);
        Assert.Contains("cpf_ja_cadastrado", await TextoAsync(duplicado));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostJsonAsync(rota, new { nome = "Caio", cpf = "123.456.789-00", senha = SenhaDaBia })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostJsonAsync(rota, new { nome = "Caio", cpf = CpfLivre, senha = "curta" })).StatusCode);

        using var bia = api.CriarCliente();
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(bia, CpfDaBia, SenhaDaBia)).StatusCode);
        var eu = (await bia.EuAsync())!;
        Assert.False(eu.Administrador);
        Assert.Equal(string.Empty, eu.Email);
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.PostJsonAsync(rota, new { nome = "Intruso", cpf = CpfLivre, senha = SenhaDaBia })).StatusCode);

        // Perfil completado depois; o CPF de acesso e o papel não mudam.
        var perfil = await JsonAsync(bia, "/api/perfil");
        Assert.Equal("Bia Souza", perfil.GetProperty("nome").GetString());
        Assert.True(perfil.GetProperty("cpfDeAcesso").GetBoolean());
        Assert.True(perfil.GetProperty("emailEditavel").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await bia.PostJsonAsync("/api/perfil", new { telefone = "(11) 91234-5678", email = "bia@exemplo.com", papel = "admin", administrador = true })).StatusCode);
        Assert.Equal("bia@exemplo.com", (await JsonAsync(bia, "/api/perfil")).GetProperty("email").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await bia.PostJsonAsync("/api/perfil", new { cpf = CpfLivre })).StatusCode);
        Assert.False((await bia.EuAsync())!.Administrador);
        Assert.Equal(HttpStatusCode.Created, (await bia.PostJsonAsync("/api/perfil/chaves-pix", new { tipo = "email", valor = "bia@exemplo.com" })).StatusCode);

        // Sem e-mail de conta, entra em grupos por link; o endereço interno não aparece para ninguém.
        var grupo = (await (await admin.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" })).Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        var link = (await (await admin.PostJsonAsync($"/api/grupos/waquinha/{grupo}/link", new { cota = "50.00" })).Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("link").GetProperty("token").GetString();
        Assert.Equal(HttpStatusCode.OK, (await bia.PostJsonAsync($"/api/links/{link}/aceitar", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await bia.GetAsync($"/api/waquinhas/{grupo}/detalhes")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await bia.GetAsync("/api/painel")).StatusCode);
        foreach (var caminho in new[] { $"/api/vaquinhas/{grupo}/participantes", $"/api/vaquinhas/{grupo}/convites" })
        {
            Assert.DoesNotContain("sem-email", await TextoAsync(await admin.GetAsync(caminho)));
        }

        Assert.Equal(HttpStatusCode.NoContent, (await bia.SairDeTodosAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await bia.StatusDoEuAsync());
        Assert.DoesNotContain(ambiente.Logs.Linhas, l => l.Contains(SenhaDaBia) || l.Contains(CpfDaBia));
    }

    [Fact]
    public async Task Conta_antiga_regularizada_mantem_identificador_e_dados()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var antiga = api.CriarCliente();
        await antiga.EntrarAsync("antiga@exemplo.com");
        var pessoa = (await antiga.EuAsync())!.PessoaId;
        Assert.Equal(HttpStatusCode.Created, (await antiga.PostJsonAsync("/api/vaquinhas", new { nome = "Antiga" })).StatusCode);

        await using (var escopo = api.Services.CreateAsyncScope())
        {
            var contas = escopo.ServiceProvider.GetRequiredService<ContasPorCpf>();
            Assert.Contains("antiga@exemplo.com", await contas.SemCpfAsync(Ct));
            Assert.Equal((ResultadoDoAcessoPorCpf.Feito, pessoa), await contas.DefinirAsync("ANTIGA@exemplo.com", CpfDaBia, SenhaDaBia, false, Ct));
        }

        using var nova = api.CriarCliente();
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(nova, CpfDaBia, SenhaDaBia)).StatusCode);
        Assert.Equal((pessoa, "antiga@exemplo.com"), ((await nova.EuAsync())!.PessoaId, (await nova.EuAsync())!.Email));
        Assert.Contains("Antiga", await TextoAsync(await nova.GetAsync("/api/vaquinhas")));
    }

    [Fact]
    public async Task Administrador_inicial_entra_por_admin_e_so_age_depois_de_trocar_a_senha_temporaria()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(codigoPorEmail: false);
        const string temporaria = "temp";
        await using (var escopo = api.Services.CreateAsyncScope())
        {
            var contas = escopo.ServiceProvider.GetRequiredService<ContasPorCpf>();
            Assert.NotNull(await contas.CriarAdministradorInicialAsync(temporaria, Ct));
            Assert.Null(await contas.CriarAdministradorInicialAsync(temporaria, Ct));
        }

        using var admin = api.CriarCliente();
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(admin, " Admin ", temporaria)).StatusCode);
        var eu = (await admin.EuAsync())!;
        Assert.True(eu is { Administrador: true, TrocarSenha: true });
        var novo = new { nome = "Bia Souza", cpf = CpfDaBia, senha = SenhaDaBia };
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostJsonAsync("/api/admin/usuarios", novo)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/painel")).StatusCode);

        const string rota = "/api/autenticacao/senha";
        Assert.Contains("senha_atual_incorreta", await TextoAsync(await admin.PostJsonAsync(rota, new { senhaAtual = "outra", novaSenha = SenhaDoAdmin })));
        Assert.Contains("senha_recusada", await TextoAsync(await admin.PostJsonAsync(rota, new { senhaAtual = temporaria, novaSenha = "curta" })));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostJsonAsync(rota, new { senhaAtual = temporaria, novaSenha = SenhaDoAdmin })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await admin.StatusDoEuAsync());

        using var depois = api.CriarCliente();
        Assert.Equal(HttpStatusCode.BadRequest, (await EntrarAsync(depois, "admin", temporaria)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(depois, "admin", SenhaDoAdmin)).StatusCode);
        Assert.False((await depois.EuAsync())!.TrocarSenha);
        Assert.Equal(HttpStatusCode.Created, (await depois.PostJsonAsync("/api/admin/usuarios", novo)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await depois.PostJsonAsync("/api/vaquinhas", new { nome = "Beta" })).StatusCode);
        using var bia = api.CriarCliente();
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(bia, CpfDaBia, SenhaDaBia)).StatusCode);
        Assert.DoesNotContain(ambiente.Logs.Linhas, l => l.Contains(SenhaDoAdmin));
    }

    [Fact]
    public async Task Consultas_do_site_nao_gastam_a_cota_de_tentativas_de_entrada()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(codigoPorEmail: false, permissoesPorIp: 3);
        await CriarAdminAsync(api);
        using var c = api.CriarCliente();

        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await c.StatusDoEuAsync());
        }

        await c.ObterCsrfAsync();
        for (var i = 0; i < 3; i++)
        {
            var recusa = await c.PostJsonAsync("/api/autenticacao/entrar", new { cpf = CpfDoAdmin, senha = "senha-errada-1" });
            Assert.Equal(HttpStatusCode.BadRequest, recusa.StatusCode);
        }

        var excedente = await c.PostJsonAsync("/api/autenticacao/entrar", new { cpf = CpfDoAdmin, senha = SenhaDoAdmin });
        Assert.Equal(HttpStatusCode.TooManyRequests, excedente.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await c.StatusDoEuAsync());
    }
}
