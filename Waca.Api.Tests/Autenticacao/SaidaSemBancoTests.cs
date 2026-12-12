using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Waca.Api.Autenticacao;
using Waca.Api.Contas;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Identidade;
using Xunit;

namespace Waca.Api.Tests.Autenticacao;

/// <summary>
/// Composição dos endpoints de encerramento sem banco: a connection string aponta para uma porta sem servidor e
/// nenhuma requisição destes testes chega a abrir conexão.
/// </summary>
public class SaidaSemBancoTests
{
    private const string SemBanco = "Host=127.0.0.1;Port=1;Database=waca_sem_banco;Username=waca;Timeout=1";

    private static readonly string[] Saidas = ["/api/autenticacao/sair", "/api/autenticacao/sair-todos"];

    [Fact]
    public async Task Endpoints_de_saida_sao_POST_autenticados_sem_acesso_anonimo_e_fora_do_limite_por_IP()
    {
        await using var api = CriarApi();

        var endpoints = api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToArray();

        foreach (var caminho in Saidas)
        {
            var endpoint = Assert.Single(endpoints, e => "/" + e.RoutePattern.RawText!.TrimStart('/') == caminho);
            Assert.Equal(["POST"], endpoint.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods);
            Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
            Assert.NotEmpty(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>());
            Assert.NotNull(endpoint.Metadata.GetMetadata<DisableRateLimitingAttribute>());
        }

        // Os endpoints públicos continuam com uma política por IP e sem exceção (as contas públicas têm as suas).
        foreach (var publico in endpoints.Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null))
        {
            Assert.Null(publico.Metadata.GetMetadata<DisableRateLimitingAttribute>());
            Assert.Contains(
                publico.Metadata.GetRequiredMetadata<EnableRateLimitingAttribute>().PolicyName,
                new[] { EndpointsDeAutenticacao.PoliticaDeLimite, ConfiguracaoDasContas.PoliticaPorIp, ConfiguracaoDasContas.PoliticaDeConsulta });
        }
    }

    [Fact]
    public async Task Saida_sem_token_CSRF_e_recusada_antes_de_qualquer_acesso_ao_banco()
    {
        await using var api = CriarApi();
        using var cliente = api.CriarCliente();

        foreach (var caminho in Saidas)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await cliente.PostJsonAsync(caminho, new { }, comCsrf: false)).StatusCode);
        }
    }

    [Fact]
    public async Task Limite_por_IP_esgotado_nao_bloqueia_os_endpoints_de_saida()
    {
        await using var api = CriarApi(permissoesPorIp: 1);
        using var cliente = api.CriarCliente();

        // Sem token CSRF: a primeira chamada consome a única permissão e é recusada pelo CSRF; a segunda, pelo limite.
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.PostJsonAsync("/api/autenticacao/codigo", new { email = "a@exemplo.com" }, comCsrf: false)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await cliente.PostJsonAsync("/api/autenticacao/codigo", new { email = "a@exemplo.com" }, comCsrf: false)).StatusCode);

        // Os endpoints de saída não passam pelo limitador: chegam à proteção CSRF (400), nunca a 429.
        foreach (var caminho in Saidas)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await cliente.PostJsonAsync(caminho, new { }, comCsrf: false)).StatusCode);
        }
    }

    [Fact]
    public async Task Encerramento_e_UserManager_compartilham_o_mesmo_contexto_da_requisicao()
    {
        await using var api = CriarApi();
        using var escopo = api.Services.CreateScope();
        var servicos = escopo.ServiceProvider;

        var contexto = servicos.GetRequiredService<WacaIdentidadeDbContext>();
        var loja = Assert.IsType<UserOnlyStore<UsuarioWaca, WacaIdentidadeDbContext, Guid, IdentityUserClaim<Guid>, IdentityUserLogin<Guid>, IdentityUserToken<Guid>>>(
            servicos.GetRequiredService<IUserStore<UsuarioWaca>>());

        Assert.NotNull(servicos.GetRequiredService<EncerramentoDeSessoes>());
        Assert.Same(contexto, loja.Context);
        Assert.NotNull(servicos.GetRequiredService<UserManager<UsuarioWaca>>());
    }

    private static FabricaDaApi CriarApi(int permissoesPorIp = 1000) =>
        new(SemBanco, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)), new RelogioDeTeste(), new CaixaDeTeste(), new LogsDeTeste(), permissoesPorIp);
}
