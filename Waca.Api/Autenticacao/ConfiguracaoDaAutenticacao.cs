using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Waca.Application.Comum;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Identidade.Desafios;
using Waca.Infrastructure.Identidade.Sessoes;

namespace Waca.Api.Autenticacao;

/// <summary>Limites por IP da API de autenticação (complementares às cotas persistidas por e-mail).</summary>
public sealed class OpcoesDeLimitePorIp
{
    public int PermissoesPorJanela { get; init; } = 10;

    /// <summary>
    /// Consultas que o site faz a cada abertura (identidade e token CSRF): não conferem senha nem código, então têm
    /// cota própria e folgada, para várias pessoas na mesma rede não se bloquearem.
    /// </summary>
    public int ConsultasPorJanela { get; init; } = 300;

    public TimeSpan Janela { get; init; } = TimeSpan.FromMinutes(1);
}

/// <summary>Limites por pessoa autenticada para operações que alteram dados.</summary>
public sealed class OpcoesDeLimitePorPessoa
{
    public int AlteracoesPorMinuto { get; init; } = 120;

    /// <summary>Convites e conferência de e-mail revelam se há conta: limite mais apertado.</summary>
    public int ConvitesPorMinuto { get; init; } = 20;
}

/// <summary>Proxies reversos confiáveis. Sem configuração, cabeçalhos <c>X-Forwarded-*</c> são ignorados.</summary>
public sealed class OpcoesDeProxy
{
    public string[] ProxiesConfiaveis { get; init; } = [];

    public string[] RedesConfiaveis { get; init; } = [];

    /// <summary>
    /// Cabeçalho em que a plataforma de hospedagem informa o IP do visitante (por exemplo, <c>CF-Connecting-IP</c>),
    /// quando há mais de um proxy no caminho. Só é lido em conexões vindas de <see cref="RedesConfiaveis"/>.
    /// </summary>
    public string? CabecalhoDoIpDoCliente { get; init; }
}

/// <summary>Certificado que protege as chaves do Data Protection em repouso (obrigatório fora de Development).</summary>
public sealed class OpcoesDeProtecaoDeChaves
{
    public string? CaminhoDoCertificado { get; init; }

    public string? SenhaDoCertificado { get; init; }

    /// <summary>O arquivo PFX em Base64, para hospedagens que só aceitam variáveis de ambiente.</summary>
    public string? CertificadoBase64 { get; init; }

    /// <summary>Não expõe a senha.</summary>
    public override string ToString() => nameof(OpcoesDeProtecaoDeChaves);
}

/// <summary>Composição da autenticação do Waca na API.</summary>
public static class ConfiguracaoDaAutenticacao
{
    public const string SecaoDaChaveDeDesafios = "Waca:Desafios:Chave";
    public const string SecaoDeParametrosDosDesafios = "Waca:Desafios:Parametros";
    public const string SecaoDeSessao = "Waca:Sessao";
    public const string SecaoDeLimitePorIp = "Waca:LimitePorIp";
    public const string SecaoDeLimitePorPessoa = "Waca:LimitePorPessoa";
    public const string SecaoDeProxy = "Waca:Proxy";
    public const string SecaoDeProtecaoDeChaves = "Waca:DataProtection";
    public const string ChaveDoDiretorioDeEmails = "Waca:Desenvolvimento:DiretorioDeEmails";
    public const string ConnectionStringDaIdentidade = "Identidade";
    public const string NomeDoCookieDeSessao = "__Host-waca-sessao";

    /// <exception cref="InvalidOperationException">Configuração ausente ou insegura para o ambiente.</exception>
    public static WebApplicationBuilder AdicionarAutenticacaoWaca(this WebApplicationBuilder builder)
    {
        var configuracao = builder.Configuration;
        var ambiente = builder.Environment;
        var servicos = builder.Services;

        var protecaoDeChaves = configuracao.GetSection(SecaoDeProtecaoDeChaves).Get<OpcoesDeProtecaoDeChaves>() ?? new();
        var certificado = ValidarInicializacao(configuracao, ambiente, protecaoDeChaves);

        var connectionString = configuracao.GetConnectionString(ConnectionStringDaIdentidade);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException($"A connection string '{ConnectionStringDaIdentidade}' é obrigatória e deve vir de configuração segura.");
        }

        var chaveiro = ChaveiroDeDesafios.DeConfiguracao(configuracao.GetSection(SecaoDaChaveDeDesafios).Get<OpcoesDaChaveDeDesafios>());
        var opcoesDeDesafios = configuracao.GetSection(SecaoDeParametrosDosDesafios).Get<OpcoesDeDesafios>() ?? new();
        opcoesDeDesafios.Validar();
        var opcoesDeSessao = configuracao.GetSection(SecaoDeSessao).Get<OpcoesDeSessao>() ?? new();
        opcoesDeSessao.Validar();
        var limitePorIp = configuracao.GetSection(SecaoDeLimitePorIp).Get<OpcoesDeLimitePorIp>() ?? new();
        if (limitePorIp.PermissoesPorJanela < 1 || limitePorIp.Janela <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("Configuração de limite por IP inválida.");
        }

        var limitePorPessoa = configuracao.GetSection(SecaoDeLimitePorPessoa).Get<OpcoesDeLimitePorPessoa>() ?? new();
        if (limitePorPessoa.AlteracoesPorMinuto < 1 || limitePorPessoa.ConvitesPorMinuto < 1)
        {
            throw new InvalidOperationException("Configuração de limite por pessoa inválida.");
        }

        servicos.TryAddSingleton(TimeProvider.System);

        // O maior corpo legítimo é uma imagem de 1 MB em Base64.
        builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 2 * 1024 * 1024);

        // Um único contexto por requisição (o mesmo do UserManager); a fábrica atende o emissor de desafios.
        servicos.AddDbContextFactory<WacaIdentidadeDbContext>(opcoes => WacaIdentidadeDbContext.UsarPostgres(opcoes, connectionString));
        servicos.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<WacaIdentidadeDbContext>>().CreateDbContext());

        servicos.AddIdentityCore<UsuarioWaca>(OpcoesDaIdentidade.Configurar)
            .AddEntityFrameworkStores<WacaIdentidadeDbContext>()
            .AddSignInManager();

        servicos.Configure<SecurityStampValidatorOptions>(opcoes =>
            opcoes.OnRefreshingPrincipal = contexto =>
            {
                if (contexto.CurrentPrincipal is not null && contexto.NewPrincipal is not null)
                {
                    ClaimsDaSessao.Preservar(contexto.CurrentPrincipal, contexto.NewPrincipal);
                }

                return Task.CompletedTask;
            });

        servicos.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        servicos.ConfigureApplicationCookie(opcoes =>
        {
            opcoes.Cookie.Name = NomeDoCookieDeSessao;
            opcoes.Cookie.HttpOnly = true;
            opcoes.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            opcoes.Cookie.SameSite = SameSiteMode.Strict;
            opcoes.Cookie.Path = "/";
            opcoes.Cookie.Domain = null;
            opcoes.ExpireTimeSpan = opcoesDeSessao.Inatividade;
            opcoes.SlidingExpiration = true;
            opcoes.EventsType = typeof(ValidadorDeSessao);
        });
        servicos.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
            .Validate(o => o.EventsType == typeof(ValidadorDeSessao), "O cookie de sessão precisa do ValidadorDeSessao.")
            .ValidateOnStart();

        servicos.AddAuthorization(opcoes =>
            opcoes.FallbackPolicy = new AuthorizationPolicyBuilder(IdentityConstants.ApplicationScheme)
                .RequireAuthenticatedUser()
                .Build());

        servicos.AdicionarProtecaoContraCsrf();

        var protecao = servicos.AddDataProtection()
            .SetApplicationName("Waca")
            .PersistKeysToDbContext<WacaIdentidadeDbContext>();
        if (certificado is not null)
        {
            protecao.ProtectKeysWithCertificate(certificado);
        }

        servicos.AddRateLimiter(opcoes =>
        {
            opcoes.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            opcoes.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PorPessoa("alteracao", limitePorPessoa.AlteracoesPorMinuto, _ => true),
                PorPessoa("usuario", 10, caminho => caminho.Equals(EndpointsDeAcesso.RotaDeUsuarios, StringComparison.OrdinalIgnoreCase)),
                PorPessoa("convite", limitePorPessoa.ConvitesPorMinuto, caminho =>
                    caminho.EndsWith("/convites", StringComparison.OrdinalIgnoreCase) || caminho.EndsWith("/conferir-email", StringComparison.OrdinalIgnoreCase)));
            opcoes.AddPolicy(EndpointsDeAutenticacao.PoliticaDeLimite, contexto =>
            {
                // Só estes dois GET ficam na cota de consultas; todo o resto do grupo continua na cota apertada.
                var consulta = HttpMethods.IsGet(contexto.Request.Method)
                    && (contexto.Request.Path.Equals(EndpointsDeAutenticacao.Prefixo + "/eu", StringComparison.OrdinalIgnoreCase)
                        || contexto.Request.Path.Equals(EndpointsDeAutenticacao.Prefixo + "/antiforgery", StringComparison.OrdinalIgnoreCase));
                var permitidas = consulta
                    ? Math.Max(limitePorIp.ConsultasPorJanela, limitePorIp.PermissoesPorJanela)
                    : limitePorIp.PermissoesPorJanela;
                return RateLimitPartition.GetFixedWindowLimiter(
                    (consulta ? "consulta:" : "credencial:") + (contexto.Connection.RemoteIpAddress?.ToString() ?? "sem-ip"),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitidas,
                        Window = limitePorIp.Janela,
                        QueueLimit = 0,
                    });
            });
        });

        ConfigurarProxy(servicos, configuracao.GetSection(SecaoDeProxy).Get<OpcoesDeProxy>() ?? new());

        servicos.AddSingleton(chaveiro);
        servicos.AddSingleton(opcoesDeDesafios);
        servicos.AddSingleton(opcoesDeSessao);
        servicos.AddSingleton<SessoesPersistidas>();
        servicos.AddScoped<EmissorDeDesafios>();
        servicos.AddScoped<VerificadorDeDesafios>();
        servicos.AddSingleton(configuracao.GetSection(OpcoesDeAcesso.Secao).Get<OpcoesDeAcesso>() ?? new());
        servicos.AddScoped<ConfirmacaoDeAcesso>();
        servicos.AddScoped<ContasPorCpf>();
        servicos.AddScoped<EncerramentoDeSessoes>();
        servicos.AddScoped<ValidadorDeSessao>();
        servicos.AddScoped<IAtorAtual, AtorAtualHttp>();
        servicos.AddHttpContextAccessor();

        if (ambiente.IsDevelopment())
        {
            if (configuracao.GetValue<bool>(AcessoFixoDeDesenvolvimento.Chave))
            {
                servicos.AddSingleton<AcessoFixoDeDesenvolvimento>();
            }

            var diretorio = configuracao[ChaveDoDiretorioDeEmails] ?? EntregaEmArquivoParaDesenvolvimento.DiretorioPadrao;
            servicos.AddSingleton<IEntregaDeCodigoDeAcesso>(sp => new EntregaEmArquivoParaDesenvolvimento(sp.GetRequiredService<IHostEnvironment>(), diretorio));
        }

        return builder;
    }

    /// <summary>Pipeline: proxy confiável, HTTPS, limites, autenticação, CSRF, autorização e endpoints.</summary>
    public static WebApplication UsarAutenticacaoWaca(this WebApplication app)
    {
        if (app.Services.GetService<Microsoft.Extensions.Options.IOptions<ForwardedHeadersOptions>>()?.Value.ForwardedHeaders is { } cabecalhos
            && cabecalhos != ForwardedHeaders.None)
        {
            app.UseForwardedHeaders();
        }

        app.UsarIpDaPlataforma();

        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        app.UsarCabecalhosDeSeguranca();
        app.UseHttpsRedirection();
        // O site compilado, quando publicado junto, é público e servido pela mesma origem da API.
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.UseRouting();
        // A autenticação vem antes para os limites poderem contar por pessoa.
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UsarProtecaoContraCsrf();
        app.UseAuthorization();
        app.ExigirTrocaDaSenhaTemporaria();
        app.MapearAutenticacao();
        return app;
    }

    /// <summary>Com senha temporária, a sessão só serve para consultar a identidade, trocar a senha e sair.</summary>
    private static void ExigirTrocaDaSenhaTemporaria(this WebApplication app) =>
        app.Use((contexto, proximo) =>
        {
            if (contexto.Features.Get<ISessaoValidada>() is not { TrocarSenha: true }
                || contexto.Request.Path.StartsWithSegments(EndpointsDeAutenticacao.Prefixo))
            {
                return proximo(contexto);
            }

            contexto.Response.StatusCode = StatusCodes.Status403Forbidden;
            return contexto.Response.WriteAsJsonAsync(new { erro = "troca_de_senha_obrigatoria" });
        });

    private static PartitionedRateLimiter<HttpContext> PorPessoa(string nome, int porMinuto, Func<string, bool> vale) =>
        PartitionedRateLimiter.Create<HttpContext, string>(contexto =>
        {
            var pessoa = contexto.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            return pessoa is null || !HttpMethods.IsPost(contexto.Request.Method) || !vale(contexto.Request.Path.Value ?? string.Empty)
                ? RateLimitPartition.GetNoLimiter(string.Empty)
                : RateLimitPartition.GetFixedWindowLimiter(
                    nome + ":" + pessoa,
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = porMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });
        });

    /// <summary>Mesma política do build do site (vite.config.ts), acrescida de <c>frame-ancestors</c>.</summary>
    private const string PoliticaDoSite =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self' data:; "
        + "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    private static void UsarIpDaPlataforma(this WebApplication app)
    {
        var proxy = app.Services.GetRequiredService<OpcoesDeProxy>();
        if (proxy.CabecalhoDoIpDoCliente is not { Length: > 0 } cabecalho)
        {
            return;
        }

        var redes = proxy.RedesConfiaveis.Select(System.Net.IPNetwork.Parse).ToArray();
        app.Use((contexto, proximo) =>
        {
            var origem = contexto.Connection.RemoteIpAddress;
            if (origem is { IsIPv4MappedToIPv6: true })
            {
                origem = origem.MapToIPv4();
            }

            if (origem is not null && redes.Any(r => r.Contains(origem)))
            {
                if (IPAddress.TryParse(contexto.Request.Headers[cabecalho].ToString(), out var visitante))
                {
                    contexto.Connection.RemoteIpAddress = visitante;
                }

                if (contexto.Request.Headers["X-Forwarded-Proto"].ToString() == "https")
                {
                    contexto.Request.Scheme = "https";
                }
            }

            return proximo(contexto);
        });
    }

    /// <summary>A API só devolve dados e imagens: nada pode ser interpretado, emoldurado ou guardado em cache.</summary>
    private static void UsarCabecalhosDeSeguranca(this WebApplication app) =>
        app.Use((contexto, proximo) =>
        {
            var cabecalhos = contexto.Response.Headers;
            cabecalhos.XContentTypeOptions = "nosniff";
            cabecalhos.XFrameOptions = "DENY";
            cabecalhos["Referrer-Policy"] = "no-referrer";
            var api = contexto.Request.Path.StartsWithSegments("/api");
            cabecalhos.ContentSecurityPolicy = api ? "default-src 'none'; frame-ancestors 'none'" : PoliticaDoSite;
            // Os arquivos de /assets têm o hash no nome; o restante do site é sempre conferido.
            cabecalhos.CacheControl = api ? "no-store"
                : contexto.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable"
                : "no-cache";
            return proximo(contexto);
        });

    /// <summary>
    /// Fora de Development exige <c>AllowedHosts</c> explícito, certificado de proteção das chaves e provedor de e-mail
    /// aprovado. Reúne todos os problemas em uma única exceção. Devolve o certificado carregado, se houver.
    /// </summary>
    /// <exception cref="InvalidOperationException">Configuração insegura.</exception>
    public static X509Certificate2? ValidarInicializacao(IConfiguration configuracao, IHostEnvironment ambiente, OpcoesDeProtecaoDeChaves protecaoDeChaves)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(ambiente);
        ArgumentNullException.ThrowIfNull(protecaoDeChaves);

        if (ambiente.IsDevelopment())
        {
            return null;
        }

        var problemas = new List<string>();

        var hosts = configuracao["AllowedHosts"];
        if (string.IsNullOrWhiteSpace(hosts) || hosts.Split(';').Any(h => h.Trim() == "*"))
        {
            problemas.Add("AllowedHosts deve listar explicitamente os hosts da aplicação.");
        }

        X509Certificate2? certificado = null;
        if (string.IsNullOrWhiteSpace(protecaoDeChaves.CaminhoDoCertificado) && string.IsNullOrWhiteSpace(protecaoDeChaves.CertificadoBase64))
        {
            problemas.Add("As chaves do Data Protection precisam de proteção em repouso: configure o certificado.");
        }
        else
        {
            try
            {
                certificado = string.IsNullOrWhiteSpace(protecaoDeChaves.CertificadoBase64)
                    ? X509CertificateLoader.LoadPkcs12FromFile(protecaoDeChaves.CaminhoDoCertificado!, protecaoDeChaves.SenhaDoCertificado)
                    : X509CertificateLoader.LoadPkcs12(Convert.FromBase64String(protecaoDeChaves.CertificadoBase64), protecaoDeChaves.SenhaDoCertificado);
                if (!certificado.HasPrivateKey)
                {
                    problemas.Add("O certificado de proteção das chaves precisa ter chave privada.");
                }
            }
            catch (Exception falha) when (falha is System.Security.Cryptography.CryptographicException or IOException or UnauthorizedAccessException or FormatException)
            {
                problemas.Add("O certificado de proteção das chaves não pôde ser carregado.");
            }
        }

        if (string.Equals(configuracao[OpcoesDeAcesso.Secao + ":" + nameof(OpcoesDeAcesso.CodigoPorEmail)], "true", StringComparison.OrdinalIgnoreCase))
        {
            problemas.Add("Nenhum provedor de entrega de códigos por e-mail foi aprovado para este ambiente.");
        }

        if (problemas.Count == 0)
        {
            return certificado;
        }

        throw new InvalidOperationException(
            $"Configuração insegura para o ambiente {ambiente.EnvironmentName}:{Environment.NewLine}- {string.Join(Environment.NewLine + "- ", problemas)}");
    }

    private static void ConfigurarProxy(IServiceCollection servicos, OpcoesDeProxy proxy)
    {
        servicos.AddSingleton(proxy);
        if (!string.IsNullOrWhiteSpace(proxy.CabecalhoDoIpDoCliente))
        {
            return;
        }

        if (proxy.ProxiesConfiaveis.Length == 0 && proxy.RedesConfiaveis.Length == 0)
        {
            return;
        }

        var enderecos = proxy.ProxiesConfiaveis.Select(IPAddress.Parse).ToArray();
        var redes = proxy.RedesConfiaveis.Select(System.Net.IPNetwork.Parse).ToArray();

        servicos.Configure<ForwardedHeadersOptions>(opcoes =>
        {
            opcoes.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            opcoes.ForwardLimit = 1;
            opcoes.KnownProxies.Clear();
            opcoes.KnownIPNetworks.Clear();
            foreach (var endereco in enderecos)
            {
                opcoes.KnownProxies.Add(endereco);
            }

            foreach (var rede in redes)
            {
                opcoes.KnownIPNetworks.Add(rede);
            }
        });
    }
}
