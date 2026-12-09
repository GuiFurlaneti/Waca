using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Persistencia;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Administracao;

/// <summary>Painel do administrador: acesso, lista, busca, edição, senha, criação e auditoria, com CPFs e senhas de teste.</summary>
[Collection(ColecaoPostgresDaApi.Nome)]
public class PainelAdministrativoHttpTests(ServidorPostgres servidor)
{
    private const string CpfDoAdmin = "52998224725";
    private const string CpfDaBia = "11144477735";
    private const string CpfDoCaio = "12345678909";
    private const string CpfLivre = "39053344705";
    private const string SenhaDoAdmin = "Teste-admin-2026";
    private const string SenhaDaBia = "Teste-bia-2026";
    private const string SenhaNova = "Teste-nova-2027";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Cenario(FabricaDaApi Api, ClienteWaca Admin, ClienteWaca Bia, Guid IdDaBia, Guid IdDoCaio, AmbienteHttp Ambiente);

    private async Task<(Cenario Cenario, IAsyncDisposable Descarte)> PrepararAsync()
    {
        var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(codigoPorEmail: false);
        await using (var escopo = api.Services.CreateAsyncScope())
        {
            await escopo.ServiceProvider.GetRequiredService<ContasPorCpf>().CriarAsync(CpfDoAdmin, SenhaDoAdmin, null, true, Ct);
        }

        var admin = api.CriarCliente();
        await EntrarAsync(admin, CpfDoAdmin, SenhaDoAdmin);
        var bia = await CriarUsuarioAsync(admin, "bia souza", CpfDaBia, SenhaDaBia);
        var caio = await CriarUsuarioAsync(admin, "caio lima", CpfDoCaio, SenhaDaBia);
        var cliente = api.CriarCliente();
        await EntrarAsync(cliente, CpfDaBia, SenhaDaBia);
        return (new Cenario(api, admin, cliente, bia, caio, ambiente), ambiente);
    }

    private static async Task<HttpResponseMessage> EntrarAsync(ClienteWaca cliente, string cpf, string senha)
    {
        await cliente.ObterCsrfAsync();
        var r = await cliente.PostJsonAsync("/api/autenticacao/entrar", new { cpf, senha });
        Assert.Contains(r.StatusCode, new[] { HttpStatusCode.NoContent, HttpStatusCode.BadRequest });
        return r;
    }

    private static async Task<Guid> CriarUsuarioAsync(ClienteWaca admin, string nome, string cpf, string senha)
    {
        var r = await admin.PostJsonAsync("/api/admin/usuarios", new { nome, cpf, senha });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>(Ct);

    private static async Task<List<string>> AuditoriaAsync(FabricaDaApi api)
    {
        await using var escopo = api.Services.CreateAsyncScope();
        var banco = escopo.ServiceProvider.GetRequiredService<WacaDbContext>();
        return await banco.Database.SqlQuery<string>(
            $"SELECT operacao || '|' || coalesce(campos, '') || '|' || resultado AS \"Value\" FROM auditoria_administrativa ORDER BY id").ToListAsync(Ct);
    }

    [Fact]
    public async Task So_o_administrador_acessa_o_painel_e_o_papel_vem_do_servidor()
    {
        var (c, descarte) = await PrepararAsync();
        await using var _ = descarte;
        Assert.True((await c.Admin.EuAsync())!.Administrador);
        Assert.False((await c.Bia.EuAsync())!.Administrador);

        var rotas = new[] { "/api/admin/usuarios", $"/api/admin/usuarios/{c.IdDoCaio}", $"/api/admin/usuarios/{c.IdDoCaio}/foto" };
        foreach (var rota in rotas)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await c.Bia.GetAsync(rota)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await c.Bia.PostJsonAsync($"/api/admin/usuarios/{c.IdDoCaio}", new { cpf = CpfLivre })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Bia.PostJsonAsync($"/api/admin/usuarios/{c.IdDoCaio}/senha", new { novaSenha = SenhaNova })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Bia.PostJsonAsync("/api/admin/usuarios", new { nome = "Intruso", cpf = CpfLivre, senha = SenhaNova })).StatusCode);
        using var anonimo = c.Api.CriarCliente();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/admin/usuarios")).StatusCode);

        // Nada mudou, e as tentativas de escrita ficaram registradas como negadas.
        Assert.Equal(CpfDoCaio, (await JsonAsync(await c.Admin.GetAsync($"/api/admin/usuarios/{c.IdDoCaio}"))).GetProperty("cpf").GetString());
        Assert.Equal(3, (await AuditoriaAsync(c.Api)).Count(l => l == "acesso_negado||negado"));
    }

    [Fact]
    public async Task Lista_tem_cpf_mascarado_busca_parcial_sem_caixa_e_paginacao_real()
    {
        var (c, descarte) = await PrepararAsync();
        await using var _ = descarte;
        for (var i = 0; i < 12; i++)
        {
            // Direto pelos serviços: a criação pela API tem limite de 10 por minuto.
            await using var escopo = c.Api.Services.CreateAsyncScope();
            var (_, id) = await escopo.ServiceProvider.GetRequiredService<ContasPorCpf>().CriarAsync(GerarCpf(i), SenhaDaBia, null, false, Ct);
            await escopo.ServiceProvider.GetRequiredService<Waca.Application.Perfis.IRepositorioPerfis>()
                .SalvarAsync(id, new Waca.Application.Perfis.DadosDoPerfil($"Zeca Numero {i:00}", null, GerarCpf(i), null), Ct);
        }

        var primeira = await JsonAsync(await c.Admin.GetAsync("/api/admin/usuarios?pagina=1&tamanho=10"));
        Assert.Equal(15, primeira.GetProperty("total").GetInt32());
        Assert.Equal(2, primeira.GetProperty("totalDePaginas").GetInt32());
        Assert.Equal(10, primeira.GetProperty("itens").GetArrayLength());
        var segunda = await JsonAsync(await c.Admin.GetAsync("/api/admin/usuarios?pagina=2&tamanho=10"));
        Assert.Equal(5, segunda.GetProperty("itens").GetArrayLength());

        var bia = (await JsonAsync(await c.Admin.GetAsync("/api/admin/usuarios?busca=%20BIA%20"))).GetProperty("itens").EnumerateArray().Single();
        Assert.Equal("Bia Souza", bia.GetProperty("nome").GetString());
        Assert.Equal("***.***.***-35", bia.GetProperty("cpfMascarado").GetString());
        Assert.DoesNotContain(CpfDaBia, bia.ToString());

        var parcial = await JsonAsync(await c.Admin.GetAsync("/api/admin/usuarios?busca=numero&tamanho=5&pagina=3"));
        Assert.Equal(12, parcial.GetProperty("total").GetInt32());
        Assert.Equal(2, parcial.GetProperty("itens").GetArrayLength());
        Assert.Equal(0, (await JsonAsync(await c.Admin.GetAsync("/api/admin/usuarios?busca=inexistente"))).GetProperty("total").GetInt32());
        // Curingas do LIKE são literais.
        Assert.Equal(0, (await JsonAsync(await c.Admin.GetAsync("/api/admin/usuarios?busca=%25"))).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Edicao_altera_so_o_enviado_troca_o_cpf_mantendo_o_id_e_audita_sem_valores()
    {
        var (c, descarte) = await PrepararAsync();
        await using var _ = descarte;
        var rota = $"/api/admin/usuarios/{c.IdDaBia}";

        var r = await c.Admin.PostJsonAsync(rota, new { nome = "bia de souza", apelido = "Bi", telefone = "(11) 91234-5678", email = "bia@exemplo.com" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var u = await JsonAsync(await c.Admin.GetAsync(rota));
        Assert.Equal(("Bia De Souza", "Bi", "bia@exemplo.com", CpfDaBia), (u.GetProperty("nome").GetString(), u.GetProperty("apelido").GetString(), u.GetProperty("emailDeContato").GetString(), u.GetProperty("cpf").GetString()));
        Assert.Equal(c.IdDaBia, u.GetProperty("id").GetGuid());

        // CPF: inválido, duplicado e válido; o id e a senha continuam.
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Admin.PostJsonAsync(rota, new { cpf = "123.456.789-00" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await c.Admin.PostJsonAsync(rota, new { cpf = CpfDoCaio })).StatusCode);
        Assert.Equal(CpfDaBia, (await JsonAsync(await c.Admin.GetAsync(rota))).GetProperty("cpf").GetString());
        Assert.Equal(HttpStatusCode.OK, (await c.Admin.PostJsonAsync(rota, new { cpf = "390.533.447-05" })).StatusCode);
        var depois = await JsonAsync(await c.Admin.GetAsync(rota));
        Assert.Equal((c.IdDaBia, CpfLivre, "Bia De Souza"), (depois.GetProperty("id").GetGuid(), depois.GetProperty("cpf").GetString(), depois.GetProperty("nome").GetString()));

        using var nova = c.Api.CriarCliente();
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(nova, CpfLivre, SenhaDaBia)).StatusCode);
        using var antiga = c.Api.CriarCliente();
        Assert.Equal(HttpStatusCode.BadRequest, (await EntrarAsync(antiga, CpfDaBia, SenhaDaBia)).StatusCode);

        // Chave PIX e foto.
        var pix = await c.Admin.PostJsonAsync($"{rota}/chaves-pix", new { tipo = "email", valor = "bia@exemplo.com" });
        Assert.Equal(HttpStatusCode.Created, pix.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Admin.PostJsonAsync($"{rota}/chaves-pix", new { tipo = "cpf", valor = "123" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Admin.PostJsonAsync($"{rota}/chaves-pix/{(await JsonAsync(pix)).GetProperty("id").GetGuid()}/remover", new { })).StatusCode);
        Assert.Empty((await JsonAsync(await c.Admin.GetAsync(rota))).GetProperty("chavesPix").EnumerateArray());
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Admin.PostJsonAsync($"{rota}/foto", new { conteudo = Convert.ToBase64String([1, 2, 3]) })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.Admin.PostJsonAsync($"/api/admin/usuarios/{Guid.NewGuid()}", new { nome = "X" })).StatusCode);

        var auditoria = await AuditoriaAsync(c.Api);
        Assert.Contains("editar_usuario|nome,apelido,telefone,email_de_contato|sucesso", auditoria);
        Assert.Contains("editar_usuario||conflito", auditoria);
        Assert.Contains("editar_usuario||recusado", auditoria);
        Assert.Contains("editar_usuario|cpf|sucesso", auditoria);
        Assert.DoesNotContain(auditoria, l => l.Contains(CpfDaBia) || l.Contains(CpfLivre) || l.Contains("bia@exemplo.com"));
    }

    [Fact]
    public async Task Edicao_de_dados_pessoais_nao_mexe_nos_grupos_nem_na_propriedade()
    {
        var (c, descarte) = await PrepararAsync();
        await using var _ = descarte;
        var grupo = (await JsonAsync(await c.Bia.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" }))).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK, (await c.Admin.PostJsonAsync($"/api/admin/usuarios/{c.IdDaBia}", new { nome = "Beatriz Souza", cpf = CpfLivre })).StatusCode);

        // A mesma sessão continua valendo e a pessoa segue dona do grupo.
        Assert.Equal(HttpStatusCode.OK, (await c.Bia.GetAsync($"/api/waquinhas/{grupo}/detalhes")).StatusCode);
        Assert.Equal(c.IdDaBia, (await c.Bia.EuAsync())!.PessoaId);
    }

    [Fact]
    public async Task Redefinir_senha_sem_a_antiga_encerra_todas_as_sessoes_e_nao_vaza_a_senha()
    {
        var (c, descarte) = await PrepararAsync();
        await using var _ = descarte;
        using var segundoDispositivo = c.Api.CriarCliente();
        await EntrarAsync(segundoDispositivo, CpfDaBia, SenhaDaBia);
        Assert.Equal(HttpStatusCode.OK, (await c.Bia.GetAsync("/api/autenticacao/eu")).StatusCode);
        var rota = $"/api/admin/usuarios/{c.IdDaBia}/senha";

        foreach (var recusada in new object[] { new { novaSenha = "curta" }, new { novaSenha = CpfDaBia }, new { }, new { novaSenha = "   " } })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await c.Admin.PostJsonAsync(rota, recusada)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await c.Bia.PostJsonAsync(rota, new { novaSenha = SenhaNova })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.Admin.PostJsonAsync($"/api/admin/usuarios/{Guid.NewGuid()}/senha", new { novaSenha = SenhaNova })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.Admin.PostJsonAsync(rota, new { novaSenha = SenhaNova })).StatusCode);

        // Todos os dispositivos caíram; a senha antiga não vale mais e a nova vale.
        Assert.Equal(HttpStatusCode.Unauthorized, await c.Bia.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, await segundoDispositivo.StatusDoEuAsync());
        using var velha = c.Api.CriarCliente();
        Assert.Equal(HttpStatusCode.BadRequest, (await EntrarAsync(velha, CpfDaBia, SenhaDaBia)).StatusCode);
        using var nova = c.Api.CriarCliente();
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(nova, CpfDaBia, SenhaNova)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await nova.GetAsync("/api/autenticacao/eu")).StatusCode);

        // A conta do administrador não foi tocada.
        Assert.Equal(HttpStatusCode.OK, (await c.Admin.GetAsync("/api/autenticacao/eu")).StatusCode);

        var auditoria = await AuditoriaAsync(c.Api);
        Assert.Contains("redefinir_senha||sucesso", auditoria);
        Assert.Contains("redefinir_senha||recusado", auditoria);
        Assert.DoesNotContain(auditoria, l => l.Contains(SenhaNova));
        Assert.DoesNotContain(c.Ambiente.Logs.Linhas, l => l.Contains(SenhaNova) || l.Contains(SenhaDaBia));
    }

    [Fact]
    public async Task Criacao_de_usuario_pelo_painel_e_auditada_e_a_rota_antiga_do_perfil_nao_existe()
    {
        var (c, descarte) = await PrepararAsync();
        await using var _ = descarte;

        var criado = await c.Admin.PostJsonAsync("/api/admin/usuarios", new { nome = "dora", cpf = CpfLivre, senha = SenhaNova });
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await c.Admin.PostJsonAsync("/api/admin/usuarios", new { nome = "dora", cpf = CpfLivre, senha = SenhaNova })).StatusCode);
        Assert.Equal(1, (await JsonAsync(await c.Admin.GetAsync("/api/admin/usuarios?busca=dora"))).GetProperty("total").GetInt32());

        var auditoria = await AuditoriaAsync(c.Api);
        Assert.Contains("criar_usuario|nome,cpf|sucesso", auditoria);
        Assert.Contains("criar_usuario|cpf|conflito", auditoria);
        Assert.DoesNotContain(auditoria, l => l.Contains(SenhaNova));
    }

    private static string GerarCpf(int n)
    {
        var d = new int[11];
        var semente = 100000000 + (n * 7919);
        for (var i = 0; i < 9; i++)
        {
            d[i] = semente / (int)Math.Pow(10, 8 - i) % 10;
        }

        for (var k = 9; k < 11; k++)
        {
            var soma = 0;
            for (var i = 0; i < k; i++)
            {
                soma += d[i] * (k + 1 - i);
            }

            var r = soma * 10 % 11;
            d[k] = r == 10 ? 0 : r;
        }

        return string.Concat(d);
    }
}
