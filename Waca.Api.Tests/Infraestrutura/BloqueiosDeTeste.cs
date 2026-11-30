using Npgsql;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Infraestrutura;

/// <summary>
/// Sincronização explícita de testes de concorrência pelo próprio PostgreSQL: um teste segura um bloqueio em uma
/// conexão dedicada, espera até que as requisições estejam de fato bloqueadas e só então o libera.
/// </summary>
public static class BloqueiosDeTeste
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(30);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Espera (com limite) até que pelo menos <paramref name="quantidade"/> conexões deste banco estejam aguardando
    /// um bloqueio. Não usa tempo fixo como prova: só observa o estado do servidor.
    /// </summary>
    /// <exception cref="TimeoutException">As esperas não ocorreram dentro do limite.</exception>
    public static async Task AguardarEsperasAsync(BancoDeTeste banco, int quantidade)
    {
        var prazo = DateTime.UtcNow + Limite;
        while (true)
        {
            var esperando = await banco.ContarAsync(
                "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'");
            if (esperando >= quantidade)
            {
                return;
            }

            if (DateTime.UtcNow > prazo)
            {
                throw new TimeoutException($"Esperadas {quantidade} conexões bloqueadas; encontradas {esperando}.");
            }

            await Task.Delay(20, Ct);
        }
    }

    /// <summary>Abre uma transação que segura <c>FOR UPDATE</c> a linha da sessão até ser descartada ou confirmada.</summary>
    public static async Task<TransacaoSegurandoBloqueio> SegurarSessaoAsync(BancoDeTeste banco, Guid sessaoId)
    {
        var conexao = new NpgsqlConnection(banco.ConnectionString);
        await conexao.OpenAsync(Ct);
        var transacao = await conexao.BeginTransactionAsync(Ct);
        await using (var comando = new NpgsqlCommand("SELECT 1 FROM identidade.sessoes WHERE id = @id FOR UPDATE", conexao, transacao))
        {
            comando.Parameters.AddWithValue("id", sessaoId);
            Assert.Equal(1, await comando.ExecuteScalarAsync(Ct));
        }

        return new TransacaoSegurandoBloqueio(conexao, transacao);
    }

    /// <summary>Segura um bloqueio consultivo de sessão até <see cref="BloqueioConsultivo.LiberarAsync"/>.</summary>
    public static async Task<BloqueioConsultivo> SegurarBloqueioConsultivoAsync(BancoDeTeste banco, long chave)
    {
        var conexao = new NpgsqlConnection(banco.ConnectionString);
        await conexao.OpenAsync(Ct);
        await using var comando = new NpgsqlCommand("SELECT pg_advisory_lock(@chave)", conexao);
        comando.Parameters.AddWithValue("chave", chave);
        await comando.ExecuteNonQueryAsync(Ct);
        return new BloqueioConsultivo(conexao, chave);
    }

    public sealed class BloqueioConsultivo(NpgsqlConnection conexao, long chave) : IAsyncDisposable
    {
        private bool _liberado;

        public async Task LiberarAsync()
        {
            if (_liberado)
            {
                return;
            }

            await using var comando = new NpgsqlCommand("SELECT pg_advisory_unlock(@chave)", conexao);
            comando.Parameters.AddWithValue("chave", chave);
            Assert.Equal(true, await comando.ExecuteScalarAsync(Ct));
            _liberado = true;
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await LiberarAsync();
            }
            finally
            {
                await conexao.DisposeAsync();
            }
        }
    }

    public sealed class TransacaoSegurandoBloqueio(NpgsqlConnection conexao, NpgsqlTransaction transacao) : IAsyncDisposable
    {
        public async Task LiberarAsync() => await transacao.CommitAsync(Ct);

        public async ValueTask DisposeAsync()
        {
            await transacao.DisposeAsync();
            await conexao.DisposeAsync();
        }
    }
}
