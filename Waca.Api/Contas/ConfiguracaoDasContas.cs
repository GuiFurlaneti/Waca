using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Waca.Api.Autenticacao;
using Waca.Infrastructure.Email;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Identidade.Contas;

namespace Waca.Api.Contas;

/// <summary>Limites por IP e global dos endpoints públicos de conta (<c>Waca:Contas:Limites</c>).</summary>
public sealed class OpcoesDeLimiteDasContas
{
    /// <summary>Pedidos que disparam e-mail ou alteram conta (cadastro, reenvio, esqueci, redefinir, confirmar) por IP.</summary>
    public int PedidosPorIp { get; init; } = 10;

    public TimeSpan JanelaPorIp { get; init; } = TimeSpan.FromMinutes(15);

    /// <summary>Teto global desses pedidos por minuto, somando todos os IPs.</summary>
    public int PedidosGlobaisPorMinuto { get; init; } = 60;
}

/// <summary>Registro do cadastro público, da recuperação de senha e da fila de e-mails.</summary>
public static class ConfiguracaoDasContas
{
    public const string PoliticaPorIp = "contas-por-ip";
    public const string PoliticaDeConsulta = "contas-consulta";

    public static WebApplicationBuilder AdicionarContasPublicasWaca(this WebApplicationBuilder builder)
    {
        var configuracao = builder.Configuration;
        var servicos = builder.Services;
        var desenvolvimento = builder.Environment.IsDevelopment();
        var email = configuracao.GetSection(OpcoesDeEmail.Secao).Get<OpcoesDeEmail>() ?? new();
        var acesso = configuracao.GetSection(OpcoesDeAcesso.Secao).Get<OpcoesDeAcesso>() ?? new();
        var ciclo = configuracao.GetSection(OpcoesDoCicloDaConta.Secao).Get<OpcoesDoCicloDaConta>() ?? new();
        var limites = configuracao.GetSection(OpcoesDoCicloDaConta.Secao + ":Limites").Get<OpcoesDeLimiteDasContas>() ?? new();

        // Ligar o cadastro ou a recuperação sem e-mail configurado é erro de implantação: a API não sobe.
        if ((acesso.CadastroPublico || acesso.RecuperacaoDeSenha) && email.Problemas(desenvolvimento) is { Count: > 0 } problemas)
        {
            throw new InvalidOperationException(
                $"Cadastro público ou recuperação de senha ligados sem e-mail configurado:{Environment.NewLine}- {string.Join(Environment.NewLine + "- ", problemas)}");
        }

        if (limites.PedidosPorIp < 1 || limites.JanelaPorIp <= TimeSpan.Zero || limites.PedidosGlobaisPorMinuto < 1
            || ciclo.EnviosPorHora < 1 || ciclo.IntervaloEntreEnvios < TimeSpan.Zero || ciclo.TentativasPorLink < 1)
        {
            throw new InvalidOperationException("Configuração de limites das contas inválida.");
        }

        servicos.AddSingleton(email);
        servicos.AddSingleton(ciclo);
        servicos.AddSingleton(new LimiteGlobalDasContas(limites.PedidosGlobaisPorMinuto));
        servicos.AddSingleton<FilaDeEmails>();
        servicos.AddScoped<CicloDaConta>();
        servicos.AddTransient<ProcessadorDeEmails>();

        switch (email.Provedor)
        {
            case OpcoesDeEmail.ProvedorResend:
                servicos.AddHttpClient<IRemetenteDeEmail, RemetenteResend>(http => http.Timeout = Timeout.InfiniteTimeSpan);
                break;
            case OpcoesDeEmail.ProvedorArquivo when desenvolvimento:
                servicos.AddSingleton<IRemetenteDeEmail>(new RemetenteEmArquivo(true, email.Diretorio));
                break;
            default:
                servicos.AddSingleton<IRemetenteDeEmail, RemetenteDesligado>();
                break;
        }

        if (email.TemProvedor && !configuracao.GetValue<bool>("Waca:Email:SemProcessador"))
        {
            servicos.AddHostedService<ServicoDaFilaDeEmails>();
        }

        servicos.AddRateLimiter(opcoes =>
        {
            opcoes.AddPolicy(PoliticaPorIp, contexto => RateLimitPartition.GetFixedWindowLimiter(
                "contas:" + (contexto.Connection.RemoteIpAddress?.ToString() ?? "sem-ip"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = limites.PedidosPorIp, Window = limites.JanelaPorIp, QueueLimit = 0 }));
            opcoes.AddPolicy(PoliticaDeConsulta, contexto => RateLimitPartition.GetFixedWindowLimiter(
                "contas-consulta:" + (contexto.Connection.RemoteIpAddress?.ToString() ?? "sem-ip"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });

        return builder;
    }
}

/// <summary>Teto global (todos os IPs) dos pedidos públicos de conta, para proteger a cota de e-mails.</summary>
public sealed class LimiteGlobalDasContas(int porMinuto) : IDisposable
{
    private readonly FixedWindowRateLimiter _limite = new(new FixedWindowRateLimiterOptions
    {
        PermitLimit = porMinuto,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
    });

    public bool Permitir()
    {
        using var permissao = _limite.AttemptAcquire();
        return permissao.IsAcquired;
    }

    public void Dispose() => _limite.Dispose();
}

/// <summary>
/// Processa a fila de e-mails: acorda a cada 10 segundos ou logo depois de um enfileiramento, e limpa o que venceu uma
/// vez por hora. Falhas são registradas sem conteúdo e não derrubam a API.
/// </summary>
public sealed class ServicoDaFilaDeEmails(IServiceScopeFactory escopos, FilaDeEmails fila, ILogger<ServicoDaFilaDeEmails> log) : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(10);
    private readonly SemaphoreSlim _sinal = new(0, 1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        fila.Enfileirado += Acordar;
        var proximaLimpeza = DateTimeOffset.MinValue;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await using var escopo = escopos.CreateAsyncScope();
                    var processador = escopo.ServiceProvider.GetRequiredService<ProcessadorDeEmails>();
                    await processador.ProcessarAsync(stoppingToken);
                    if (DateTimeOffset.UtcNow >= proximaLimpeza)
                    {
                        await processador.LimparAsync(stoppingToken);
                        proximaLimpeza = DateTimeOffset.UtcNow.AddHours(1);
                    }
                }
                catch (Exception falha) when (falha is not OperationCanceledException)
                {
                    log.LogError("Falha ao processar a fila de e-mails ({TipoDaFalha}).", falha.GetType().Name);
                }

                await _sinal.WaitAsync(Intervalo, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
            }
        }
        finally
        {
            fila.Enfileirado -= Acordar;
        }
    }

    private void Acordar()
    {
        if (_sinal.CurrentCount == 0)
        {
            try
            {
                _sinal.Release();
            }
            catch (SemaphoreFullException)
            {
                // Já acordado.
            }
        }
    }

    public override void Dispose()
    {
        _sinal.Dispose();
        base.Dispose();
    }
}
