using System.Net;
using Waca.Api.Autenticacao;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Autenticacao;

/// <summary><c>POST /api/autenticacao/sair-todos</c>: revoga todas as sessões da conta e troca o security stamp.</summary>
[Collection(ColecaoPostgresDaApi.Nome)]
public class SaidaDeTodasAsSessoesHttpTests(ServidorPostgres servidor)
{
    [Fact]
    public async Task Revoga_todas_as_sessoes_da_pessoa_inclusive_a_atual_e_preserva_as_de_outras_pessoas()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana1 = api.CriarCliente();
        using var ana2 = api.CriarCliente();
        using var bia1 = api.CriarCliente();
        using var bia2 = api.CriarCliente();
        await ambiente.EntrarAsync(ana1, "ana@exemplo.com");
        await ambiente.EntrarAsync(ana2, "ana@exemplo.com");
        await ambiente.EntrarAsync(bia1, "bia@exemplo.com");
        await ambiente.EntrarAsync(bia2, "bia@exemplo.com");
        using var copiaDaAna1 = api.CriarCliente().ComCookiesDe(ana1);
        using var copiaDaAna2 = api.CriarCliente().ComCookiesDe(ana2);
        var ana = (await ana1.EuAsync())!.PessoaId;
        var bia = (await bia1.EuAsync())!.PessoaId;
        var stampDaAna = await ambiente.StampAsync(ana);
        var stampDaBia = await ambiente.StampAsync(bia);
        var sessoesDaBia = await ambiente.SessoesAsync(bia);

        // Identificadores da Bia no corpo, na query string e em cabeçalhos são ignorados.
        var requisicao = new HttpRequestMessage(HttpMethod.Post, $"/api/autenticacao/sair-todos?pessoaId={bia}")
        {
            Content = System.Net.Http.Json.JsonContent.Create(new { pessoaId = bia, sid = sessoesDaBia[0] }),
        };
        requisicao.Headers.Add(ProtecaoContraCsrf.CabecalhoDoToken, ana1.TokenCsrf);
        requisicao.Headers.Add("X-Pessoa-Id", bia.ToString());
        var resposta = await ana1.EnviarAsync(requisicao);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        Assert.False(ana1.Cookies.ContainsKey(ClienteWaca.CookieDeSessao));
        Assert.Null(ana1.TokenCsrf);

        foreach (var cliente in new[] { ana1, ana2, copiaDaAna1, copiaDaAna2 })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await cliente.StatusDoEuAsync());
        }

        Assert.Equal(HttpStatusCode.OK, await bia1.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.OK, await bia2.StatusDoEuAsync());

        Assert.Equal(2, await ambiente.RevogadasAsync(ana));
        Assert.Equal(0, await ambiente.AbertasAsync(ana));
        Assert.Equal(0, await ambiente.RevogadasAsync(bia));
        Assert.NotEqual(stampDaAna, await ambiente.StampAsync(ana));
        Assert.Equal(stampDaBia, await ambiente.StampAsync(bia));
        Assert.Equal(1, await ambiente.Banco.ContarAsync($"SELECT count(*) FROM identidade.\"AspNetUsers\" WHERE \"Id\" = '{ana}' AND \"Estado\" = 'Ativa'"));
    }

    [Fact]
    public async Task Security_stamp_e_atualizado_uma_unica_vez_por_operacao()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana1 = api.CriarCliente();
        using var ana2 = api.CriarCliente();
        using var bia = api.CriarCliente();
        await ambiente.EntrarAsync(ana1, "ana@exemplo.com");
        await ambiente.EntrarAsync(ana2, "ana@exemplo.com");
        await ambiente.EntrarAsync(bia, "bia@exemplo.com");
        var idDaAna = (await ana1.EuAsync())!.PessoaId;
        var antes = await ambiente.StampAsync(idDaAna);
        await ambiente.Banco.ExecutarAsync(
            """
            CREATE TABLE identidade.teste_trocas (pessoa uuid, antes text, depois text);
            CREATE FUNCTION identidade.teste_registrar_troca() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                INSERT INTO identidade.teste_trocas VALUES (NEW."Id", OLD."SecurityStamp", NEW."SecurityStamp");
                RETURN NEW;
            END $$;
            CREATE TRIGGER teste_registrar_troca AFTER UPDATE ON identidade."AspNetUsers"
                FOR EACH ROW EXECUTE FUNCTION identidade.teste_registrar_troca();
            """);

        Assert.Equal(HttpStatusCode.NoContent, (await ana1.SairDeTodosAsync()).StatusCode);

        var troca = Assert.Single(await ambiente.Banco.ConsultarAsync("SELECT pessoa, antes, depois FROM identidade.teste_trocas"));
        Assert.Equal(idDaAna, troca[0]);
        Assert.Equal(antes, troca[1]);
        Assert.Equal(await ambiente.StampAsync(idDaAna), troca[2]);
        Assert.NotEqual(antes, troca[2]);
    }

    [Fact]
    public async Task Falha_na_troca_do_stamp_desfaz_todas_as_revogacoes()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana1 = api.CriarCliente();
        using var ana2 = api.CriarCliente();
        await ambiente.EntrarAsync(ana1, "ana@exemplo.com");
        await ambiente.EntrarAsync(ana2, "ana@exemplo.com");
        var ana = (await ana1.EuAsync())!.PessoaId;
        var stamp = await ambiente.StampAsync(ana);
        await ambiente.Banco.ExecutarAsync(
            """
            CREATE FUNCTION identidade.teste_falha() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'falha provocada pelo teste';
            END $$;
            CREATE TRIGGER teste_falha BEFORE UPDATE ON identidade."AspNetUsers"
                FOR EACH ROW EXECUTE FUNCTION identidade.teste_falha();
            """);

        var resposta = await ana1.SairDeTodosAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.True(ana1.Cookies.ContainsKey(ClienteWaca.CookieDeSessao));
        Assert.Equal(0, await ambiente.RevogadasAsync(ana));
        Assert.Equal(stamp, await ambiente.StampAsync(ana));
        Assert.Equal(HttpStatusCode.OK, await ana1.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.OK, await ana2.StatusDoEuAsync());
    }

    [Fact]
    public async Task Falha_na_revogacao_nao_confirma_troca_parcial_do_stamp()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana1 = api.CriarCliente();
        using var ana2 = api.CriarCliente();
        await ambiente.EntrarAsync(ana1, "ana@exemplo.com");
        await ambiente.EntrarAsync(ana2, "ana@exemplo.com");
        var ana = (await ana1.EuAsync())!.PessoaId;
        var stamp = await ambiente.StampAsync(ana);
        var segunda = (await ambiente.SessoesAsync(ana))[1];

        // Falha só na segunda linha do mesmo UPDATE: a primeira revogação também não pode permanecer.
        await ambiente.Banco.ExecutarAsync(
            $"""
            CREATE FUNCTION identidade.teste_falha() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF OLD.id = '{segunda}' THEN
                    RAISE EXCEPTION 'falha provocada pelo teste';
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER teste_falha BEFORE UPDATE ON identidade.sessoes
                FOR EACH ROW EXECUTE FUNCTION identidade.teste_falha();
            """);

        var resposta = await ana1.SairDeTodosAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.Equal(0, await ambiente.RevogadasAsync(ana));
        Assert.Equal(stamp, await ambiente.StampAsync(ana));
        Assert.Equal(HttpStatusCode.OK, await ana1.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.OK, await ana2.StatusDoEuAsync());
    }

    [Fact]
    public async Task Revogacao_vale_apos_reinicio_e_em_outra_instancia_imediatamente()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var primeira = ambiente.CriarApi();
        var segunda = ambiente.CriarApi();
        using var naPrimeira = primeira.CriarCliente();
        using var naSegunda = segunda.CriarCliente();
        using var bia = segunda.CriarCliente();
        await ambiente.EntrarAsync(naPrimeira, "ana@exemplo.com");
        await ambiente.EntrarAsync(naSegunda, "ana@exemplo.com");
        await ambiente.EntrarAsync(bia, "bia@exemplo.com");
        var cookiesAntigos = new Dictionary<string, string>(naPrimeira.Cookies);

        // As duas instâncias aceitam a sessão criada na primeira.
        using var copiaNaSegunda = segunda.CriarCliente().ComCookiesDe(naPrimeira);
        Assert.Equal(HttpStatusCode.OK, await copiaNaSegunda.StatusDoEuAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await naSegunda.SairDeTodosAsync()).StatusCode);

        // Sem cache local: a primeira instância e a cópia na segunda recusam já na requisição seguinte.
        Assert.Equal(HttpStatusCode.Unauthorized, await naPrimeira.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, await copiaNaSegunda.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.OK, await bia.StatusDoEuAsync());

        // Reinício: nova instância com as mesmas chaves e banco continua recusando o cookie antigo.
        await primeira.DisposeAsync();
        using var depoisDoReinicio = ambiente.CriarApi().CriarCliente();
        foreach (var (nome, valor) in cookiesAntigos)
        {
            depoisDoReinicio.Cookies[nome] = valor;
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await depoisDoReinicio.StatusDoEuAsync());
    }

    [Fact]
    public async Task Logout_individual_em_uma_instancia_vale_imediatamente_na_outra_e_apos_reinicio()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var primeira = ambiente.CriarApi();
        var segunda = ambiente.CriarApi();
        using var ana = primeira.CriarCliente();
        using var outraDaAna = segunda.CriarCliente();
        await ambiente.EntrarAsync(ana, "ana@exemplo.com");
        await ambiente.EntrarAsync(outraDaAna, "ana@exemplo.com");
        using var copiaNaSegunda = segunda.CriarCliente().ComCookiesDe(ana);
        var cookiesAntigos = new Dictionary<string, string>(ana.Cookies);

        Assert.Equal(HttpStatusCode.NoContent, (await ana.SairAsync()).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, await copiaNaSegunda.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.OK, await outraDaAna.StatusDoEuAsync());

        await primeira.DisposeAsync();
        using var depoisDoReinicio = ambiente.CriarApi().CriarCliente();
        foreach (var (nome, valor) in cookiesAntigos)
        {
            depoisDoReinicio.Cookies[nome] = valor;
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await depoisDoReinicio.StatusDoEuAsync());
    }

    [Fact]
    public async Task Login_posterior_com_novo_codigo_cria_sessao_valida()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var antiga = api.CriarCliente();
        await ambiente.EntrarAsync(ana, "ana@exemplo.com");
        await ambiente.EntrarAsync(antiga, "ana@exemplo.com");
        var pessoa = (await ana.EuAsync())!.PessoaId;

        Assert.Equal(HttpStatusCode.NoContent, (await ana.SairDeTodosAsync()).StatusCode);
        await ambiente.EntrarAsync(ana, "ana@exemplo.com");

        Assert.Equal(pessoa, (await ana.EuAsync())!.PessoaId);
        Assert.Equal(HttpStatusCode.Unauthorized, await antiga.StatusDoEuAsync());
        Assert.Equal(1, await ambiente.AbertasAsync(pessoa));
    }

    [Fact]
    public async Task Anonimo_recebe_401_e_sem_CSRF_ou_com_token_alheio_recebe_400_sem_revogar()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var anonimo = api.CriarCliente();
        using var ana = api.CriarCliente();
        using var bia = api.CriarCliente();
        await anonimo.ObterCsrfAsync();
        await ambiente.EntrarAsync(ana, "ana@exemplo.com");
        await ambiente.EntrarAsync(bia, "bia@exemplo.com");
        var pessoa = (await ana.EuAsync())!.PessoaId;
        var stamp = await ambiente.StampAsync(pessoa);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.SairDeTodosAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await anonimo.SairDeTodosAsync(comCsrf: false)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.SairDeTodosAsync(comCsrf: false)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.SairDeTodosAsync(tokenCsrf: bia.TokenCsrf)).StatusCode);

        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.sessoes WHERE revogada_em IS NOT NULL"));
        Assert.Equal(stamp, await ambiente.StampAsync(pessoa));
        Assert.Equal(HttpStatusCode.OK, await ana.StatusDoEuAsync());
    }

    [Fact]
    public async Task Login_que_leu_o_stamp_antigo_e_confirma_depois_da_revogacao_global_nao_gera_sessao_utilizavel()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var existente = api.CriarCliente();
        using var atrasado = api.CriarCliente();
        await ambiente.EntrarAsync(existente, "ana@exemplo.com");
        var pessoa = (await existente.EuAsync())!.PessoaId;
        using var copiaDoExistente = api.CriarCliente().ComCookiesDe(existente);
        await atrasado.ObterCsrfAsync();
        ambiente.Relogio.Avancar(TimeSpan.FromSeconds(61));
        var referencia = await atrasado.SolicitarCodigoAsync("ana@exemplo.com");
        var codigo = ambiente.Caixa.CodigoDo(referencia);

        // O login atrasado lê a conta (e o stamp atual) e para antes de inserir sua sessão, no bloqueio do teste.
        const long chave = 4_204_202;
        await ambiente.Banco.ExecutarAsync(
            $"""
            CREATE FUNCTION identidade.teste_pausa() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM pg_advisory_xact_lock({chave});
                RETURN NEW;
            END $$;
            CREATE TRIGGER teste_pausa BEFORE INSERT ON identidade.sessoes
                FOR EACH ROW EXECUTE FUNCTION identidade.teste_pausa();
            """);

        Task<HttpResponseMessage> confirmacao;
        await using (var bloqueio = await BloqueiosDeTeste.SegurarBloqueioConsultivoAsync(ambiente.Banco, chave))
        {
            confirmacao = atrasado.ConfirmarAsync(referencia, "ana@exemplo.com", codigo);
            await BloqueiosDeTeste.AguardarEsperasAsync(ambiente.Banco, 1);

            // A revogação global não espera pelo login pendente: conclui e confirma enquanto ele está parado.
            Assert.Equal(HttpStatusCode.NoContent, (await existente.SairDeTodosAsync()).StatusCode);
            Assert.False(confirmacao.IsCompleted);
            await bloqueio.LiberarAsync();
        }

        // O login atrasado conclui (consumo e sessão confirmados), mas seu cookie carrega o stamp anterior à revogação.
        Assert.Equal(HttpStatusCode.NoContent, (await confirmacao).StatusCode);
        await ambiente.Banco.ExecutarAsync("DROP TRIGGER teste_pausa ON identidade.sessoes");

        Assert.Equal(HttpStatusCode.Unauthorized, await copiaDoExistente.StatusDoEuAsync());
        Assert.True(atrasado.Cookies.ContainsKey(ClienteWaca.CookieDeSessao));
        Assert.Equal(HttpStatusCode.Unauthorized, await atrasado.StatusDoEuAsync());

        // A linha do login atrasado não foi vista pelo UPDATE da revogação (confirmada depois), mas não autentica.
        Assert.Equal(1, await ambiente.RevogadasAsync(pessoa));
        Assert.Equal(1, await ambiente.AbertasAsync(pessoa));

        // Um login iniciado depois da revogação autentica normalmente.
        using var novo = api.CriarCliente();
        await ambiente.EntrarAsync(novo, "ana@exemplo.com");
        Assert.Equal(pessoa, (await novo.EuAsync())!.PessoaId);
    }

    [Fact]
    public async Task Duas_revogacoes_globais_simultaneas_sao_serializadas_pela_conta_sem_falha()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana1 = api.CriarCliente();
        using var ana2 = api.CriarCliente();
        await ambiente.EntrarAsync(ana1, "ana@exemplo.com");
        await ambiente.EntrarAsync(ana2, "ana@exemplo.com");
        var pessoa = (await ana1.EuAsync())!.PessoaId;
        var sessaoDaAna1 = (await ambiente.SessoesAsync(pessoa))[0];
        using var copiaDaAna1 = api.CriarCliente().ComCookiesDe(ana1);
        using var copiaDaAna2 = api.CriarCliente().ComCookiesDe(ana2);

        // As duas operações passam pela validação e param: uma no bloqueio da linha de sessão segurada pelo teste
        // (já com a conta bloqueada), a outra no bloqueio da conta.
        Task<HttpResponseMessage>[] saidas;
        await using (var bloqueio = await BloqueiosDeTeste.SegurarSessaoAsync(ambiente.Banco, sessaoDaAna1))
        {
            saidas = [ana1.SairDeTodosAsync(), ana2.SairDeTodosAsync()];
            await BloqueiosDeTeste.AguardarEsperasAsync(ambiente.Banco, 2);
            await bloqueio.LiberarAsync();
        }

        var respostas = await Task.WhenAll(saidas);

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Equal(2, await ambiente.RevogadasAsync(pessoa));
        Assert.Equal(HttpStatusCode.Unauthorized, await copiaDaAna1.StatusDoEuAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, await copiaDaAna2.StatusDoEuAsync());

        // A primeira revogou as duas sessões; a segunda, serializada pela conta, não encontrou sessões abertas.
        Assert.Single(ambiente.Logs.Linhas, l => l.Contains("foram encerradas (2)", StringComparison.Ordinal));
        Assert.Single(ambiente.Logs.Linhas, l => l.Contains("foram encerradas (0)", StringComparison.Ordinal));
    }
}
