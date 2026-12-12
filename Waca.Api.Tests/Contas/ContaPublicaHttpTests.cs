using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Waca.Api.Tests.Infraestrutura;
using Waca.Application.Perfis;
using Waca.Infrastructure.Email;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Contas;

/// <summary>Cadastro público, confirmação de e-mail, recuperação de senha e associação de e-mail (WACA-AUTH-01).</summary>
[Collection(ColecaoPostgresDaApi.Nome)]
public class ContaPublicaHttpTests(ServidorPostgres servidor)
{
    private const string Senha = "Montanha-Azul-7";
    private const string OutraSenha = "Rio#Sereno-42";
    private const string Cpf = "52998224725";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static object Cadastro(string email, string senha = Senha, string nome = "Ana Souza", string? cpf = null, string? telefone = null, string? tipoPix = null, string? pix = null) =>
        new { nome, email, senha, confirmacaoDaSenha = senha, cpf, telefone, tipoDaChavePix = tipoPix, chavePix = pix };

    private static async Task<ClienteWaca> ClienteAsync(FabricaDaApi api)
    {
        var c = api.CriarCliente();
        await c.ObterCsrfAsync();
        return c;
    }

    private static async Task ProcessarFilaAsync(FabricaDaApi api)
    {
        await using var escopo = api.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<ProcessadorDeEmails>().ProcessarAsync(Ct);
    }

    private static async Task<string> ErroAsync(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("erro").GetString()!;

    private static Task<HttpResponseMessage> EntrarAsync(ClienteWaca c, string identificador, string senha) =>
        c.PostJsonAsync("/api/autenticacao/entrar", new { identificador, senha });

    /// <summary>Cadastra, processa a fila e devolve o token de confirmação recebido.</summary>
    private static async Task<string> CadastrarAsync(AmbienteHttp ambiente, FabricaDaApi api, ClienteWaca c, string email, string senha = Senha)
    {
        var r = await c.PostJsonAsync("/api/autenticacao/cadastro", Cadastro(email, senha));
        Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);
        await ProcessarFilaAsync(api);
        return ambiente.Remetente.TokenDe(email, "confirmar-email");
    }

    private static async Task<string> CadastrarEConfirmarAsync(AmbienteHttp ambiente, FabricaDaApi api, ClienteWaca c, string email, string senha = Senha)
    {
        var token = await CadastrarAsync(ambiente, api, c, email, senha);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token, senha })).StatusCode);
        return token;
    }

    // ------------------------------------------------------------------ cadastro

    [Fact]
    public async Task Cadastro_cria_conta_pendente_envia_link_e_so_permite_entrar_depois_da_confirmacao()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true, codigoPorEmail: false);
        using var c = await ClienteAsync(api);

        var r = await c.PostJsonAsync("/api/autenticacao/cadastro", Cadastro("ana@exemplo.com", nome: "ana <b>souza</b>", cpf: "529.982.247-25", telefone: "(11) 91234-5678", tipoPix: "email", pix: "ana@exemplo.com"));
        Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);
        Assert.Equal(string.Empty, await r.Content.ReadAsStringAsync(Ct));
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.\"AspNetUsers\" WHERE \"Email\" = 'ana@exemplo.com' AND NOT \"EmailConfirmed\" AND \"Papel\" = 'usuario' AND \"CpfIndice\" IS NULL"));
        // O banco guarda só o hash do token, e o conteúdo da fila cifrado.
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.tokens_de_conta WHERE octet_length(hash) = 32"));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.emails_pendentes WHERE conteudo_protegido LIKE '%exemplo.com%'"));

        // Antes da confirmação: a senha certa não abre sessão.
        var antes = await EntrarAsync(c, "ana@exemplo.com", Senha);
        Assert.Equal("email_nao_confirmado", await ErroAsync(antes));
        Assert.False(c.Cookies.ContainsKey(ClienteWaca.CookieDeSessao));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.sessoes"));
        // Com a senha errada, a resposta é a de sempre (não revela que a conta existe).
        Assert.Equal("credenciais_invalidas", await ErroAsync(await EntrarAsync(c, "ana@exemplo.com", OutraSenha)));

        await ProcessarFilaAsync(api);
        var mensagem = Assert.Single(ambiente.Remetente.Para("ana@exemplo.com"));
        Assert.Equal("Confirme seu e-mail no Waca", mensagem.Assunto);
        Assert.Contains("Ana &lt;B&gt;Souza&lt;/B&gt;", mensagem.Html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<b>", mensagem.Html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("24 horas", mensagem.Texto);
        Assert.DoesNotContain(Cpf, mensagem.Html + mensagem.Texto);
        var token = ambiente.Remetente.TokenDe("ana@exemplo.com", "confirmar-email");
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.emails_pendentes WHERE conteudo_protegido IS NOT NULL"));

        // Consultar a situação não consome o link (scanners de e-mail podem abrir a página).
        for (var i = 0; i < 2; i++)
        {
            var s = await c.PostJsonAsync("/api/autenticacao/link", new { token, finalidade = "confirmacao" });
            Assert.Equal("valido", (await s.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("situacao").GetString());
        }

        Assert.Equal("senha_incorreta", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token, senha = OutraSenha })));
        Assert.Equal(HttpStatusCode.NoContent, (await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token, senha = Senha })).StatusCode);
        Assert.False(c.Cookies.ContainsKey(ClienteWaca.CookieDeSessao));
        Assert.Equal("link_invalido", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token, senha = Senha })));

        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(c, " ANA@Exemplo.com ", Senha)).StatusCode);
        var eu = await c.EuAsync();
        Assert.Equal("ana@exemplo.com", eu!.Email);
        Assert.False(eu.Administrador);

        // Os dados opcionais viram perfil só depois da confirmação.
        await using var escopo = api.Services.CreateAsyncScope();
        var perfis = escopo.ServiceProvider.GetRequiredService<IRepositorioPerfis>();
        var perfil = await perfis.ObterAsync(eu.PessoaId, Ct);
        Assert.Equal(("Ana <b>souza</b>", "+5511912345678", Cpf), (perfil.Nome, perfil.Telefone, perfil.Cpf));
        Assert.Single(await perfis.ListarChavesAsync(eu.PessoaId, Ct));
        // O CPF passa a valer para entrar.
        using var outro = await ClienteAsync(api);
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(outro, "529.982.247-25", Senha)).StatusCode);
    }

    [Fact]
    public async Task Cadastro_recusa_campos_invalidos_e_senha_fora_da_politica_sem_criar_nada()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);

        async Task Recusa(object corpo, string campo, string motivo)
        {
            var r = await c.PostJsonAsync("/api/autenticacao/cadastro", corpo);
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            var json = await r.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(("cadastro_invalido", campo, motivo), (json.GetProperty("erro").GetString(), json.GetProperty("campo").GetString(), json.GetProperty("motivo").GetString()));
        }

        await Recusa(Cadastro("ana@exemplo.com", nome: "A"), "nome", "invalido");
        await Recusa(Cadastro("ana@"), "email", "invalido");
        await Recusa(Cadastro("ana@exemplo.com", "Curta-1"), "senha", "tamanho");
        await Recusa(Cadastro("ana@exemplo.com", "sem-maiuscula-1"), "senha", "maiuscula");
        await Recusa(Cadastro("ana@exemplo.com", "SemEspecial123"), "senha", "especial");
        await Recusa(Cadastro("ana@exemplo.com", "Senha@123"), "senha", "comum");
        await Recusa(Cadastro("ana@exemplo.com", "P@ssw0rd!"), "senha", "comum");
        await Recusa(Cadastro("ana@exemplo.com", "Ana-" + Cpf, cpf: Cpf), "senha", "dados_pessoais");
        await Recusa(Cadastro("anasouza@exemplo.com", "Anasouza#2026"), "senha", "dados_pessoais");
        await Recusa(new { nome = "Ana", email = "ana@exemplo.com", senha = Senha, confirmacaoDaSenha = OutraSenha }, "confirmacaoDaSenha", "diferente");
        await Recusa(Cadastro("ana@exemplo.com", cpf: "111.111.111-11"), "cpf", "invalido");
        await Recusa(Cadastro("ana@exemplo.com", telefone: "123"), "telefone", "invalido");
        await Recusa(Cadastro("ana@exemplo.com", tipoPix: "cpf", pix: "123"), "chavePix", "invalida");

        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.\"AspNetUsers\""));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.emails_pendentes"));
        // Espaços, Unicode e 128 caracteres são aceitos.
        Assert.Equal(HttpStatusCode.Accepted, (await c.PostJsonAsync("/api/autenticacao/cadastro", Cadastro("bia@exemplo.com", "Café com pão & leite " + new string('x', 107)))).StatusCode);
    }

    [Fact]
    public async Task Cliente_nao_escolhe_papel_estado_nem_confirmacao()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);

        var r = await c.PostJsonAsync("/api/autenticacao/cadastro", new
        {
            nome = "Ana",
            email = "ana@exemplo.com",
            senha = Senha,
            confirmacaoDaSenha = Senha,
            papel = "admin",
            emailConfirmed = true,
            estado = "Ativa",
            id = Guid.NewGuid(),
            cpfIndice = "x",
        });
        Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.\"AspNetUsers\" WHERE \"Papel\" = 'usuario' AND NOT \"EmailConfirmed\" AND \"CpfIndice\" IS NULL"));
    }

    [Fact]
    public async Task Cadastro_com_email_de_conta_existente_responde_igual_e_nao_muda_nada()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        await CadastrarEConfirmarAsync(ambiente, api, c, "ana@exemplo.com");
        var hashAntes = (await ambiente.Banco.ConsultarAsync("SELECT \"PasswordHash\", \"SecurityStamp\" FROM identidade.\"AspNetUsers\""))[0];
        var emailsAntes = ambiente.Remetente.Enviadas.Count;
        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(5));

        var existente = await c.PostJsonAsync("/api/autenticacao/cadastro", Cadastro("ANA@exemplo.com", OutraSenha, cpf: Cpf));
        var novo = await c.PostJsonAsync("/api/autenticacao/cadastro", Cadastro("bia@exemplo.com", OutraSenha));
        Assert.Equal((HttpStatusCode.Accepted, HttpStatusCode.Accepted), (existente.StatusCode, novo.StatusCode));
        Assert.Equal(await existente.Content.ReadAsStringAsync(Ct), await novo.Content.ReadAsStringAsync(Ct));
        await ProcessarFilaAsync(api);

        Assert.Equal(hashAntes, (await ambiente.Banco.ConsultarAsync("SELECT \"PasswordHash\", \"SecurityStamp\" FROM identidade.\"AspNetUsers\" WHERE \"Email\" = 'ana@exemplo.com'"))[0]);
        Assert.Equal(emailsAntes + 1, ambiente.Remetente.Enviadas.Count);
        Assert.Empty(ambiente.Remetente.Para("ANA@exemplo.com").Skip(1));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.\"AspNetUsers\" WHERE \"CpfIndice\" IS NOT NULL"));
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(c, "ana@exemplo.com", Senha)).StatusCode);
    }

    [Fact]
    public async Task Pre_cadastro_com_email_alheio_nao_da_acesso_e_novo_cadastro_do_dono_substitui_a_senha()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var atacante = await ClienteAsync(api);
        var tokenDoAtacante = await CadastrarAsync(ambiente, api, atacante, "vitima@exemplo.com", OutraSenha);

        // A vítima abre o link que não pediu: sem a senha do atacante, não confirma nada.
        using var vitima = await ClienteAsync(api);
        Assert.Equal("senha_incorreta", await ErroAsync(await vitima.PostJsonAsync("/api/autenticacao/confirmacao", new { token = tokenDoAtacante, senha = Senha })));

        // A vítima se cadastra de verdade: a senha do atacante e o link antigo deixam de valer.
        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(2));
        var tokenDaVitima = await CadastrarAsync(ambiente, api, vitima, "vitima@exemplo.com", Senha);
        Assert.NotEqual(tokenDoAtacante, tokenDaVitima);
        Assert.Equal("link_invalido", await ErroAsync(await atacante.PostJsonAsync("/api/autenticacao/confirmacao", new { token = tokenDoAtacante, senha = OutraSenha })));
        Assert.Equal(HttpStatusCode.NoContent, (await vitima.PostJsonAsync("/api/autenticacao/confirmacao", new { token = tokenDaVitima, senha = Senha })).StatusCode);
        Assert.Equal("credenciais_invalidas", await ErroAsync(await EntrarAsync(atacante, "vitima@exemplo.com", OutraSenha)));
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.\"AspNetUsers\""));
    }

    [Fact]
    public async Task Link_tentado_com_senha_errada_muitas_vezes_e_invalidado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        var token = await CadastrarAsync(ambiente, api, c, "ana@exemplo.com");

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal("senha_incorreta", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token, senha = OutraSenha + i })));
        }

        Assert.Equal("link_invalido", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token, senha = Senha })));
        // A conta não foi bloqueada por isso: um novo link funciona.
        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(2));
        Assert.Equal(HttpStatusCode.Accepted, (await c.PostJsonAsync("/api/autenticacao/confirmacao/reenviar", new { email = "ana@exemplo.com" })).StatusCode);
        await ProcessarFilaAsync(api);
        var novo = ambiente.Remetente.TokenDe("ana@exemplo.com", "confirmar-email");
        Assert.Equal(HttpStatusCode.NoContent, (await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token = novo, senha = Senha })).StatusCode);
    }

    [Fact]
    public async Task Link_de_confirmacao_expira_e_reenvio_respeita_intervalo_e_invalida_o_anterior()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        var primeiro = await CadastrarAsync(ambiente, api, c, "ana@exemplo.com");

        // Dentro do intervalo de 60 s, o reenvio responde igual mas não envia.
        Assert.Equal(HttpStatusCode.Accepted, (await c.PostJsonAsync("/api/autenticacao/confirmacao/reenviar", new { email = "ana@exemplo.com" })).StatusCode);
        await ProcessarFilaAsync(api);
        Assert.Single(ambiente.Remetente.Para("ana@exemplo.com"));

        ambiente.Relogio.Avancar(TimeSpan.FromHours(25));
        var expirado = await c.PostJsonAsync("/api/autenticacao/link", new { token = primeiro, finalidade = "confirmacao" });
        Assert.Equal("expirado", (await expirado.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("situacao").GetString());
        Assert.Equal("link_expirado", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token = primeiro, senha = Senha })));

        Assert.Equal(HttpStatusCode.Accepted, (await c.PostJsonAsync("/api/autenticacao/confirmacao/reenviar", new { email = "Ana@Exemplo.com" })).StatusCode);
        await ProcessarFilaAsync(api);
        var segundo = ambiente.Remetente.TokenDe("ana@exemplo.com", "confirmar-email");
        Assert.NotEqual(primeiro, segundo);
        // Reenvio para quem não tem cadastro: mesma resposta, nenhum e-mail.
        Assert.Equal(HttpStatusCode.Accepted, (await c.PostJsonAsync("/api/autenticacao/confirmacao/reenviar", new { email = "ninguem@exemplo.com" })).StatusCode);
        await ProcessarFilaAsync(api);
        Assert.Empty(ambiente.Remetente.Para("ninguem@exemplo.com"));

        // Só um link aberto por conta: o reenvio não acumula links válidos.
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.tokens_de_conta WHERE consumido_em IS NULL AND invalidado_em IS NULL"));
        Assert.Equal(HttpStatusCode.NoContent, (await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token = segundo, senha = Senha })).StatusCode);
    }

    [Fact]
    public async Task Cadastros_simultaneos_com_o_mesmo_email_criam_uma_unica_conta()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        var clientes = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ClienteAsync(api)));

        var respostas = await Task.WhenAll(clientes.Select((c, i) => c.PostJsonAsync("/api/autenticacao/cadastro", Cadastro(i % 2 == 0 ? "ana@exemplo.com" : "ANA@EXEMPLO.COM"))));
        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.Accepted, r.StatusCode));
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.\"AspNetUsers\""));
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.tokens_de_conta WHERE invalidado_em IS NULL"));
        foreach (var c in clientes)
        {
            c.Dispose();
        }
    }

    [Fact]
    public async Task Confirmacoes_simultaneas_do_mesmo_link_tem_um_unico_sucesso()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        var token = await CadastrarAsync(ambiente, api, c, "ana@exemplo.com");

        var respostas = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => c.PostJsonAsync("/api/autenticacao/confirmacao", new { token, senha = Senha })));
        Assert.Equal(1, respostas.Count(r => r.StatusCode == HttpStatusCode.NoContent));
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.tokens_de_conta WHERE consumido_em IS NOT NULL"));
    }

    [Fact]
    public async Task Link_continua_valendo_depois_de_reiniciar_a_api()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var primeira = ambiente.CriarApi(contasPublicas: true);
        string token;
        using (var c = await ClienteAsync(primeira))
        {
            token = await CadastrarAsync(ambiente, primeira, c, "ana@exemplo.com");
        }

        var segunda = ambiente.CriarApi(contasPublicas: true);
        using var outro = await ClienteAsync(segunda);
        Assert.Equal(HttpStatusCode.NoContent, (await outro.PostJsonAsync("/api/autenticacao/confirmacao", new { token, senha = Senha })).StatusCode);
    }

    // --------------------------------------------------------------- recuperação

    [Fact]
    public async Task Recuperacao_responde_igual_para_qualquer_email_e_so_envia_para_conta_confirmada()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        await CadastrarEConfirmarAsync(ambiente, api, c, "ana@exemplo.com");
        await CadastrarAsync(ambiente, api, c, "pendente@exemplo.com");
        await using (var escopo = api.Services.CreateAsyncScope())
        {
            await escopo.ServiceProvider.GetRequiredService<ContasPorCpf>().CriarAsync(Cpf, "Conta-Antiga-1", null, false, Ct);
        }

        var corpos = new List<string>();
        foreach (var email in new[] { "ana@exemplo.com", "ninguem@exemplo.com", "pendente@exemplo.com" })
        {
            var inicio = System.Diagnostics.Stopwatch.GetTimestamp();
            var r = await c.PostJsonAsync("/api/autenticacao/senha/esqueci", new { email });
            Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);
            // Tempo mínimo uniforme: nenhuma resposta volta antes de 400 ms.
            Assert.True(System.Diagnostics.Stopwatch.GetElapsedTime(inicio) >= TimeSpan.FromMilliseconds(390));
            corpos.Add(await r.Content.ReadAsStringAsync(Ct));
        }

        Assert.Single(corpos.Distinct());
        await ProcessarFilaAsync(api);
        var recuperacao = Assert.Single(ambiente.Remetente.Para("ana@exemplo.com"), m => m.Assunto == "Redefina sua senha do Waca");
        Assert.Contains("30 minutos", recuperacao.Texto);
        Assert.DoesNotContain(ambiente.Remetente.Enviadas, m => m.Para == "ninguem@exemplo.com" || m.Assunto.StartsWith("Redefina", StringComparison.Ordinal) && m.Para == "pendente@exemplo.com");
        Assert.Equal("email_invalido", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/senha/esqueci", new { email = Cpf })));
    }

    [Fact]
    public async Task Redefinicao_troca_a_senha_encerra_sessoes_avisa_por_email_e_nao_aceita_o_link_de_novo()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        var tokenDeConfirmacao = await CadastrarEConfirmarAsync(ambiente, api, c, "ana@exemplo.com");
        using var logado = await ClienteAsync(api);
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(logado, "ana@exemplo.com", Senha)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await logado.StatusDoEuAsync());

        Assert.Equal(HttpStatusCode.Accepted, (await c.PostJsonAsync("/api/autenticacao/senha/esqueci", new { email = "ana@exemplo.com" })).StatusCode);
        await ProcessarFilaAsync(api);
        var token = ambiente.Remetente.TokenDe("ana@exemplo.com", "redefinir-senha");

        // Finalidades não se misturam.
        Assert.Equal("link_invalido", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token, senha = Senha })));
        Assert.Equal("link_invalido", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/senha/redefinir", new { token = tokenDeConfirmacao, novaSenha = OutraSenha, confirmacaoDaSenha = OutraSenha })));

        // Senha recusada não consome o link.
        var fraca = await c.PostJsonAsync("/api/autenticacao/senha/redefinir", new { token, novaSenha = "fraca", confirmacaoDaSenha = "fraca" });
        Assert.Equal("senha_recusada", await ErroAsync(fraca));
        var igual = await c.PostJsonAsync("/api/autenticacao/senha/redefinir", new { token, novaSenha = Senha, confirmacaoDaSenha = Senha });
        Assert.Equal("igual_a_atual", (await igual.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("motivo").GetString());
        var diferente = await c.PostJsonAsync("/api/autenticacao/senha/redefinir", new { token, novaSenha = OutraSenha, confirmacaoDaSenha = OutraSenha + "x" });
        Assert.Equal("diferente", (await diferente.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("motivo").GetString());

        var ok = await c.PostJsonAsync("/api/autenticacao/senha/redefinir", new { token, novaSenha = OutraSenha, confirmacaoDaSenha = OutraSenha });
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
        Assert.False(c.Cookies.ContainsKey(ClienteWaca.CookieDeSessao));
        Assert.Equal(HttpStatusCode.Unauthorized, await logado.StatusDoEuAsync());
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.sessoes WHERE revogada_em IS NULL"));
        Assert.Equal("link_invalido", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/senha/redefinir", new { token, novaSenha = "Outra#Senha-99", confirmacaoDaSenha = "Outra#Senha-99" })));

        Assert.Equal("credenciais_invalidas", await ErroAsync(await EntrarAsync(c, "ana@exemplo.com", Senha)));
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(c, "ana@exemplo.com", OutraSenha)).StatusCode);

        await ProcessarFilaAsync(api);
        Assert.Single(ambiente.Remetente.Para("ana@exemplo.com"), m => m.Assunto == "Sua senha do Waca foi alterada");
    }

    [Fact]
    public async Task Link_de_redefinicao_expira_em_30_minutos_e_redefinicoes_simultaneas_tem_um_sucesso()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        await CadastrarEConfirmarAsync(ambiente, api, c, "ana@exemplo.com");

        await c.PostJsonAsync("/api/autenticacao/senha/esqueci", new { email = "ana@exemplo.com" });
        await ProcessarFilaAsync(api);
        var vencido = ambiente.Remetente.TokenDe("ana@exemplo.com", "redefinir-senha");
        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(31));
        Assert.Equal("link_expirado", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/senha/redefinir", new { token = vencido, novaSenha = OutraSenha, confirmacaoDaSenha = OutraSenha })));

        await c.PostJsonAsync("/api/autenticacao/senha/esqueci", new { email = "ana@exemplo.com" });
        await ProcessarFilaAsync(api);
        var token = ambiente.Remetente.TokenDe("ana@exemplo.com", "redefinir-senha");
        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(i =>
            c.PostJsonAsync("/api/autenticacao/senha/redefinir", new { token, novaSenha = OutraSenha + i, confirmacaoDaSenha = OutraSenha + i })));
        Assert.Equal(1, respostas.Count(r => r.StatusCode == HttpStatusCode.NoContent));
    }

    [Fact]
    public async Task Recuperacao_nunca_vai_para_um_endereco_novo_informado_por_terceiros()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        await using (var escopo = api.Services.CreateAsyncScope())
        {
            await escopo.ServiceProvider.GetRequiredService<ContasPorCpf>().CriarAsync(Cpf, "Conta-Antiga-1", null, false, Ct);
        }

        // Quem conhece o CPF não consegue indicar um e-mail para recuperar a conta.
        await c.PostJsonAsync("/api/autenticacao/senha/esqueci", new { email = "atacante@exemplo.com", cpf = Cpf });
        await ProcessarFilaAsync(api);
        Assert.Empty(ambiente.Remetente.Enviadas);
    }

    // ---------------------------------------------------------------- associação

    [Fact]
    public async Task Conta_antiga_associa_email_com_a_senha_e_passa_a_entrar_e_recuperar_por_ele()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        await using (var escopo = api.Services.CreateAsyncScope())
        {
            await escopo.ServiceProvider.GetRequiredService<ContasPorCpf>().CriarAsync(Cpf, "Conta-Antiga-1", null, false, Ct);
        }

        using var c = await ClienteAsync(api);
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(c, Cpf, "Conta-Antiga-1")).StatusCode);
        Assert.Equal("senha_incorreta", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/email", new { email = "antiga@exemplo.com", senhaAtual = "errada" })));
        Assert.Equal(HttpStatusCode.Accepted, (await c.PostJsonAsync("/api/autenticacao/email", new { email = "antiga@exemplo.com", senhaAtual = "Conta-Antiga-1" })).StatusCode);
        // Nada muda antes da confirmação.
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.\"AspNetUsers\" WHERE \"Email\" IS NOT NULL"));
        await ProcessarFilaAsync(api);
        var token = ambiente.Remetente.TokenDe("antiga@exemplo.com", "confirmar-email");

        using var anonimo = await ClienteAsync(api);
        Assert.Equal(HttpStatusCode.NoContent, (await anonimo.PostJsonAsync("/api/autenticacao/confirmacao", new { token, senha = "Conta-Antiga-1" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await c.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(anonimo, "antiga@exemplo.com", "Conta-Antiga-1")).StatusCode);
        using var porCpf = await ClienteAsync(api);
        Assert.Equal(HttpStatusCode.NoContent, (await EntrarAsync(porCpf, Cpf, "Conta-Antiga-1")).StatusCode);
        Assert.Equal("ja_tem_email", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/email", new { email = "outro@exemplo.com", senhaAtual = "Conta-Antiga-1" })));

        await anonimo.PostJsonAsync("/api/autenticacao/senha/esqueci", new { email = "antiga@exemplo.com" });
        await ProcessarFilaAsync(api);
        Assert.Single(ambiente.Remetente.Para("antiga@exemplo.com"), m => m.Assunto == "Redefina sua senha do Waca");
    }

    [Fact]
    public async Task Associacao_com_email_de_outra_conta_responde_igual_e_nao_envia()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        await CadastrarEConfirmarAsync(ambiente, api, c, "ana@exemplo.com");
        var antes = ambiente.Remetente.Enviadas.Count;
        await using (var escopo = api.Services.CreateAsyncScope())
        {
            await escopo.ServiceProvider.GetRequiredService<ContasPorCpf>().CriarAsync(Cpf, "Conta-Antiga-1", null, false, Ct);
        }

        using var antiga = await ClienteAsync(api);
        await EntrarAsync(antiga, Cpf, "Conta-Antiga-1");
        Assert.Equal(HttpStatusCode.Accepted, (await antiga.PostJsonAsync("/api/autenticacao/email", new { email = "ana@exemplo.com", senhaAtual = "Conta-Antiga-1" })).StatusCode);
        await ProcessarFilaAsync(api);
        Assert.Equal(antes, ambiente.Remetente.Enviadas.Count);
    }

    // ------------------------------------------------------- chaves, limites, logs

    [Fact]
    public async Task Com_as_chaves_desligadas_os_endpoints_nao_existem_e_o_login_antigo_continua()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(codigoPorEmail: false);
        await using (var escopo = api.Services.CreateAsyncScope())
        {
            await escopo.ServiceProvider.GetRequiredService<ContasPorCpf>().CriarAsync(Cpf, "Conta-Antiga-1", null, false, Ct);
        }

        using var c = await ClienteAsync(api);
        var recursos = await (await c.GetAsync("/api/autenticacao/recursos")).Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.False(recursos.GetProperty("cadastroPublico").GetBoolean());
        Assert.False(recursos.GetProperty("recuperacaoDeSenha").GetBoolean());
        // Sem endpoint, a resposta é a mesma de qualquer rota inexistente (a política padrão pede autenticação).
        var inexistente = (await c.PostJsonAsync("/api/autenticacao/nao-existe", new { })).StatusCode;
        foreach (var rota in new[] { "cadastro", "confirmacao", "confirmacao/reenviar", "link", "senha/esqueci", "senha/redefinir", "email" })
        {
            Assert.Equal((rota, inexistente), (rota, (await c.PostJsonAsync("/api/autenticacao/" + rota, new { })).StatusCode));
        }

        Assert.DoesNotContain(
            api.Services.GetRequiredService<Microsoft.AspNetCore.Routing.EndpointDataSource>().Endpoints.OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>(),
            e => e.RoutePattern.RawText!.Contains("cadastro", StringComparison.Ordinal) || e.RoutePattern.RawText.Contains("senha/", StringComparison.Ordinal) && !e.RoutePattern.RawText.EndsWith("/senha", StringComparison.Ordinal));

        Assert.Equal(HttpStatusCode.NoContent, (await c.PostJsonAsync("/api/autenticacao/entrar", new { cpf = Cpf, senha = "Conta-Antiga-1" })).StatusCode);
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.emails_pendentes"));
    }

    [Fact]
    public async Task Com_as_chaves_ligadas_a_lista_de_endpoints_anonimos_e_exatamente_a_esperada()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        var anonimos = api.Services.GetRequiredService<Microsoft.AspNetCore.Routing.EndpointDataSource>().Endpoints
            .OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText!.TrimStart('/'))
            .Order(StringComparer.Ordinal);
        Assert.Equal(
            [
                "api/autenticacao/antiforgery", "api/autenticacao/cadastro", "api/autenticacao/codigo", "api/autenticacao/confirmacao",
                "api/autenticacao/confirmacao/reenviar", "api/autenticacao/confirmar", "api/autenticacao/entrar", "api/autenticacao/link",
                "api/autenticacao/recursos", "api/autenticacao/senha/esqueci", "api/autenticacao/senha/redefinir",
            ],
            anonimos);
    }

    [Fact]
    public async Task Ligar_o_cadastro_sem_provedor_de_email_impede_a_api_de_subir()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        var falha = Assert.ThrowsAny<Exception>(() =>
            api.WithWebHostBuilder(b => b.UseSetting("Waca:Acesso:CadastroPublico", "true")).CreateClient());
        Assert.Contains("e-mail configurado", falha.ToString());
    }

    [Fact]
    public async Task Limite_por_ip_dos_pedidos_publicos_responde_429()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true, pedidosDeContaPorIp: 3);
        using var c = await ClienteAsync(api);
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await c.PostJsonAsync("/api/autenticacao/senha/esqueci", new { email = $"p{i}@exemplo.com" })).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await c.PostJsonAsync("/api/autenticacao/cadastro", Cadastro("ana@exemplo.com"))).StatusCode);
        // Abrir um link e tentar confirmar usam outra cota: quem já recebeu o link não fica preso.
        Assert.Equal(HttpStatusCode.OK, (await c.PostJsonAsync("/api/autenticacao/link", new { token = new string('a', 43), finalidade = "confirmacao" })).StatusCode);
        Assert.Equal("link_invalido", await ErroAsync(await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token = new string('a', 43), senha = Senha })));
    }

    [Fact]
    public async Task Csrf_e_exigido_nos_pedidos_publicos()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        var r = await c.PostJsonAsync("/api/autenticacao/cadastro", Cadastro("ana@exemplo.com"), comCsrf: false);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.\"AspNetUsers\""));
    }

    [Fact]
    public async Task Logs_e_respostas_nao_contem_senhas_tokens_nem_cpf()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        var r = await c.PostJsonAsync("/api/autenticacao/cadastro", Cadastro("ana@exemplo.com", cpf: Cpf));
        await ProcessarFilaAsync(api);
        var token = ambiente.Remetente.TokenDe("ana@exemplo.com", "confirmar-email");
        await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token, senha = OutraSenha });
        await c.PostJsonAsync("/api/autenticacao/confirmacao", new { token, senha = Senha });
        await c.PostJsonAsync("/api/autenticacao/senha/esqueci", new { email = "ana@exemplo.com" });
        await ProcessarFilaAsync(api);
        var tokenDeRedefinicao = ambiente.Remetente.TokenDe("ana@exemplo.com", "redefinir-senha");
        await c.PostJsonAsync("/api/autenticacao/senha/redefinir", new { token = tokenDeRedefinicao, novaSenha = OutraSenha, confirmacaoDaSenha = OutraSenha });

        var logs = string.Join("\n", ambiente.Logs.Linhas);
        foreach (var segredo in new[] { Senha, OutraSenha, token, tokenDeRedefinicao, Cpf, "ana@exemplo.com" })
        {
            Assert.DoesNotContain(segredo, logs, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("confirmado", logs);
        Assert.DoesNotContain("token", await r.Content.ReadAsStringAsync(Ct), StringComparison.OrdinalIgnoreCase);
    }

    // ---------------------------------------------------------------------- fila

    [Fact]
    public async Task Fila_repete_falha_transitoria_com_a_mesma_chave_e_descarta_falha_permanente_sem_guardar_conteudo()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        ambiente.Remetente.Simular(ResultadoDoEnvio.Transitoria("tempo_esgotado"));
        await c.PostJsonAsync("/api/autenticacao/cadastro", Cadastro("ana@exemplo.com"));
        await ProcessarFilaAsync(api);
        Assert.Empty(ambiente.Remetente.Enviadas);
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.emails_pendentes WHERE tentativas = 1 AND ultimo_erro = 'tempo_esgotado' AND conteudo_protegido IS NOT NULL"));

        // Antes da espera, nada é tentado de novo; depois, a mesma chave de idempotência.
        await ProcessarFilaAsync(api);
        Assert.Single(ambiente.Remetente.Tentativas);
        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(1));
        await ProcessarFilaAsync(api);
        var tentativas = ambiente.Remetente.Tentativas.ToArray();
        Assert.Equal(2, tentativas.Length);
        Assert.Equal(tentativas[0].ChaveDeIdempotencia, tentativas[1].ChaveDeIdempotencia);
        Assert.Single(ambiente.Remetente.Enviadas);

        ambiente.Remetente.Simular(ResultadoDoEnvio.Permanente("chave_ou_dominio_recusado"));
        await c.PostJsonAsync("/api/autenticacao/cadastro", Cadastro("bia@exemplo.com"));
        await ProcessarFilaAsync(api);
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.emails_pendentes WHERE descartado_em IS NOT NULL AND conteudo_protegido IS NULL AND ultimo_erro = 'chave_ou_dominio_recusado'"));
    }

    [Fact]
    public async Task Fila_nao_envia_link_que_ja_expirou()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(contasPublicas: true);
        using var c = await ClienteAsync(api);
        await CadastrarEConfirmarAsync(ambiente, api, c, "ana@exemplo.com");
        var antes = ambiente.Remetente.Tentativas.Count;
        await c.PostJsonAsync("/api/autenticacao/senha/esqueci", new { email = "ana@exemplo.com" });
        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(31));
        await ProcessarFilaAsync(api);
        Assert.Equal(antes, ambiente.Remetente.Tentativas.Count);
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.emails_pendentes WHERE ultimo_erro = 'prazo_vencido'"));
    }
}
