using Npgsql;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Identidade.Sessoes;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;
using static Waca.Infrastructure.Tests.Identidade.IdentidadeNoBancoDeTeste;

namespace Waca.Infrastructure.Tests.Identidade.Sessoes;

/// <summary>Pré-condições da revogação que não dependem de banco.</summary>
public class RevogacaoDeSessoesSemBancoTests
{
    private const string SemBanco = "Host=127.0.0.1;Port=1;Database=waca_sem_banco;Username=waca;Timeout=1";

    [Fact]
    public async Task Revogacao_global_e_bloqueio_da_conta_exigem_transacao_aberta_pelo_chamador()
    {
        await using var contexto = new WacaIdentidadeDbContext(WacaIdentidadeDbContext.CriarOpcoesForaDaAplicacao(SemBanco));
        var sessoes = new SessoesPersistidas(new OpcoesDeSessao());
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<InvalidOperationException>(() => sessoes.RevogarTodasAsync(contexto, Guid.CreateVersion7(), DateTimeOffset.UtcNow, ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => sessoes.BloquearContaAsync(contexto, Guid.CreateVersion7(), ct));
    }
}

[Collection(ColecaoPostgres.Nome)]
public class RevogacaoDeSessoesTests(ServidorPostgres servidor)
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Revogacao_individual_exige_a_pessoa_dona_da_sessao_e_nunca_reabre_nem_sobrescreve()
    {
        await using var banco = await servidor.CriarBancoComIdentidadeAsync();
        var ana = await CriarContaAsync(banco);
        var bia = await CriarContaAsync(banco);
        var sessoes = new SessoesPersistidas(new OpcoesDeSessao());
        var daAna = await CriarSessaoAsync(banco, sessoes, ana.Id);

        await using var contexto = banco.CriarContextoDeIdentidade();

        Assert.False(await sessoes.RevogarDaPessoaAsync(contexto, daAna.Id, bia.Id, Agora.AddMinutes(1), Ct));
        Assert.Null(await RevogadaEmAsync(banco, daAna.Id));

        Assert.True(await sessoes.RevogarDaPessoaAsync(contexto, daAna.Id, ana.Id, Agora.AddMinutes(1), Ct));
        Assert.False(await sessoes.RevogarDaPessoaAsync(contexto, daAna.Id, ana.Id, Agora.AddMinutes(2), Ct));
        Assert.Equal(Agora.AddMinutes(1).UtcDateTime, await RevogadaEmAsync(banco, daAna.Id));
    }

    [Fact]
    public async Task Relogio_atrasado_de_outra_instancia_nao_viola_a_restricao_de_revogacao()
    {
        await using var banco = await servidor.CriarBancoComIdentidadeAsync();
        var ana = await CriarContaAsync(banco);
        var sessoes = new SessoesPersistidas(new OpcoesDeSessao());
        var primeira = await CriarSessaoAsync(banco, sessoes, ana.Id);
        var segunda = await CriarSessaoAsync(banco, sessoes, ana.Id);

        await using var contexto = banco.CriarContextoDeIdentidade();
        Assert.True(await sessoes.RevogarDaPessoaAsync(contexto, primeira.Id, ana.Id, Agora.AddSeconds(-5), Ct));
        await using (var transacao = await contexto.Database.BeginTransactionAsync(Ct))
        {
            Assert.Equal(1, await sessoes.RevogarTodasAsync(contexto, ana.Id, Agora.AddSeconds(-5), Ct));
            await transacao.CommitAsync(Ct);
        }

        // A data gravada nunca é anterior à criação (ck_sessoes_revogacao).
        Assert.Equal(Agora.UtcDateTime, await RevogadaEmAsync(banco, primeira.Id));
        Assert.Equal(Agora.UtcDateTime, await RevogadaEmAsync(banco, segunda.Id));
    }

    [Fact]
    public async Task Revogacao_global_atinge_so_as_sessoes_abertas_da_pessoa_e_participa_da_transacao()
    {
        await using var banco = await servidor.CriarBancoComIdentidadeAsync();
        var ana = await CriarContaAsync(banco);
        var bia = await CriarContaAsync(banco);
        var sessoes = new SessoesPersistidas(new OpcoesDeSessao());
        var jaRevogada = await CriarSessaoAsync(banco, sessoes, ana.Id);
        var aberta1 = await CriarSessaoAsync(banco, sessoes, ana.Id);
        var aberta2 = await CriarSessaoAsync(banco, sessoes, ana.Id);
        var daBia = await CriarSessaoAsync(banco, sessoes, bia.Id);

        await using (var contexto = banco.CriarContextoDeIdentidade())
        {
            Assert.True(await sessoes.RevogarDaPessoaAsync(contexto, jaRevogada.Id, ana.Id, Agora.AddMinutes(1), Ct));

            // Desfeita: nada muda.
            await using (var transacao = await contexto.Database.BeginTransactionAsync(Ct))
            {
                Assert.Equal(2, await sessoes.RevogarTodasAsync(contexto, ana.Id, Agora.AddMinutes(2), Ct));
                await transacao.RollbackAsync(Ct);
            }

            Assert.Null(await RevogadaEmAsync(banco, aberta1.Id));

            await using (var transacao = await contexto.Database.BeginTransactionAsync(Ct))
            {
                Assert.Equal(2, await sessoes.RevogarTodasAsync(contexto, ana.Id, Agora.AddMinutes(3), Ct));
                await transacao.CommitAsync(Ct);
            }
        }

        Assert.Equal(Agora.AddMinutes(1).UtcDateTime, await RevogadaEmAsync(banco, jaRevogada.Id));
        Assert.Equal(Agora.AddMinutes(3).UtcDateTime, await RevogadaEmAsync(banco, aberta1.Id));
        Assert.Equal(Agora.AddMinutes(3).UtcDateTime, await RevogadaEmAsync(banco, aberta2.Id));
        Assert.Null(await RevogadaEmAsync(banco, daBia.Id));
    }

    [Fact]
    public async Task Bloqueio_da_conta_serializa_revogacoes_sem_bloquear_a_insercao_de_sessoes()
    {
        await using var banco = await servidor.CriarBancoComIdentidadeAsync();
        var ana = await CriarContaAsync(banco);
        var sessoes = new SessoesPersistidas(new OpcoesDeSessao());

        await using var contexto = banco.CriarContextoDeIdentidade();
        await using var transacao = await contexto.Database.BeginTransactionAsync(Ct);

        Assert.Null(await sessoes.BloquearContaAsync(contexto, Guid.CreateVersion7(), Ct));
        var bloqueada = await sessoes.BloquearContaAsync(contexto, ana.Id, Ct);
        Assert.NotNull(bloqueada);
        Assert.Equal(ana.SecurityStamp, bloqueada.SecurityStamp);

        // Uma segunda leitura bloqueante da mesma conta no mesmo contexto seria resolvida para a instância já
        // rastreada, sem os valores atuais: é recusada.
        await Assert.ThrowsAsync<InvalidOperationException>(() => sessoes.BloquearContaAsync(contexto, ana.Id, Ct));

        await using var outra = new NpgsqlConnection(banco.ConnectionString);
        await outra.OpenAsync(Ct);
        await ExecutarAsync(outra, "SET lock_timeout = '500ms'");

        // Outra revogação global da mesma conta espera (aqui, desiste pelo lock_timeout).
        var espera = await Assert.ThrowsAsync<PostgresException>(() =>
            ExecutarAsync(outra, $"SELECT 1 FROM identidade.\"AspNetUsers\" WHERE \"Id\" = '{ana.Id}' FOR NO KEY UPDATE"));
        Assert.Equal(PostgresErrorCodes.LockNotAvailable, espera.SqlState);

        // Um login que só insere sua sessão (chave estrangeira: FOR KEY SHARE) não é bloqueado.
        await ExecutarAsync(
            outra,
            $"INSERT INTO identidade.sessoes (id, pessoa_id, criada_em, expira_absoluta_em) VALUES ('{Guid.CreateVersion7()}', '{ana.Id}', now(), now() + interval '1 day')");

        await transacao.RollbackAsync(Ct);
    }

    private static async Task<UsuarioWaca> CriarContaAsync(BancoDeTeste banco)
    {
        var conta = NovaConta($"pessoa{Guid.NewGuid():N}@exemplo.com");
        conta.SecurityStamp = Guid.NewGuid().ToString("N");
        await using var contexto = banco.CriarContextoDeIdentidade();
        contexto.Users.Add(conta);
        await contexto.SaveChangesAsync(Ct);
        return conta;
    }

    private static async Task<SessaoCriada> CriarSessaoAsync(BancoDeTeste banco, SessoesPersistidas sessoes, Guid pessoa)
    {
        await using var contexto = banco.CriarContextoDeIdentidade();
        return await sessoes.CriarAsync(contexto, pessoa, Agora, Ct);
    }

    private static async Task<DateTime?> RevogadaEmAsync(BancoDeTeste banco, Guid sessao) =>
        (DateTime?)(await banco.ConsultarAsync($"SELECT revogada_em FROM identidade.sessoes WHERE id = '{sessao}'")).Single()[0];

    private static async Task ExecutarAsync(NpgsqlConnection conexao, string sql)
    {
        await using var comando = new NpgsqlCommand(sql, conexao);
        await comando.ExecuteNonQueryAsync(Ct);
    }
}
