using System.Collections.Concurrent;
using Waca.Infrastructure.Persistencia.Repositorios;

namespace Waca.Api.Autenticacao;

/// <summary>Evita uma escrita no banco a cada requisição: no máximo uma por pessoa a cada minuto.</summary>
public sealed class RitmoDoUltimoAcesso
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(1);
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _gravados = new();

    public bool Vence(Guid pessoaId, DateTimeOffset agora)
    {
        if (_gravados.TryGetValue(pessoaId, out var anterior) && agora - anterior < Intervalo)
        {
            return false;
        }

        _gravados[pessoaId] = agora;
        return true;
    }

    public void Esquecer(Guid pessoaId) => _gravados.TryRemove(pessoaId, out _);
}

public static class RegistroDeUltimoAcesso
{
    /// <summary>
    /// Anota o acesso de quem tem sessão válida. Uma falha ao anotar é registrada no log e não derruba a requisição.
    /// </summary>
    public static IApplicationBuilder RegistrarUltimoAcesso(this IApplicationBuilder app) => app.Use(async (http, proximo) =>
    {
        if (http.Features.Get<ISessaoValidada>() is { } sessao)
        {
            var ritmo = http.RequestServices.GetRequiredService<RitmoDoUltimoAcesso>();
            var agora = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
            if (ritmo.Vence(sessao.PessoaId, agora))
            {
                try
                {
                    await http.RequestServices.GetRequiredService<UltimosAcessos>().RegistrarAsync(sessao.PessoaId, agora, http.RequestAborted);
                }
                catch (Exception falha) when (falha is not OperationCanceledException)
                {
                    ritmo.Esquecer(sessao.PessoaId);
                    http.RequestServices.GetRequiredService<ILogger<RitmoDoUltimoAcesso>>().LogWarning("Último acesso não registrado: {Tipo}.", falha.GetType().Name);
                }
            }
        }

        await proximo(http);
    });
}
