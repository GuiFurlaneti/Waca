using Waca.Application.Comum;
using Waca.Application.Perfis;
using Waca.Infrastructure.Persistencia.Repositorios;

namespace Waca.Api.Perfis;

using Waca.Api.Autenticacao;
using Waca.Infrastructure.Identidade;

/// <summary>Alteração parcial: campo ausente mantém; texto vazio apaga.</summary>
public sealed record PedidoDePerfil(string? Nome, string? Telefone, string? Cpf, bool? MostrarTelefone = null, string? Email = null, string? Apelido = null)
{
    public override string ToString() => nameof(PedidoDePerfil);
}

public sealed record PedidoDeChavePix(string? Tipo, string? Valor)
{
    public override string ToString() => nameof(PedidoDeChavePix);
}

public sealed record PedidoDeTema(string? Tema);

public sealed record PedidoDePrimeiroAcesso(string? Estado);

/// <summary>Imagem em Base64 (PNG, JPEG ou WebP, até 1 MB).</summary>
public sealed record PedidoDeFoto(string? Conteudo)
{
    public override string ToString() => nameof(PedidoDeFoto);
}

public sealed record RespostaDeChavePix(Guid Id, string Tipo, string Valor);

public sealed record RespostaDoPerfil(string Email, string? Nome, string? Telefone, string? CpfMascarado, bool TemFoto, IReadOnlyList<RespostaDeChavePix> ChavesPix, bool MostrarTelefone,
    bool EmailEditavel = false, bool CpfDeAcesso = false, string? Tema = null, string? Apelido = null, string? PrimeiroAcesso = null);

/// <summary>Perfil da própria pessoa (<c>/api/perfil</c>). Não existe rota para o perfil de terceiros.</summary>
public static class EndpointsDePerfil
{
    public static WebApplicationBuilder AdicionarPerfilWaca(this WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<IRepositorioPerfis, RepositorioPerfis>();
        builder.Services.AddScoped<MeuPerfilCasosDeUso>();
        builder.Services.AddScoped<Waca.Infrastructure.Administracao.AdministracaoDeUsuarios>();
        return builder;
    }

    public static IEndpointRouteBuilder MapearPerfil(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/perfil").RequireAuthorization();

        grupo.MapGet("", (HttpContext http, ContasPorCpf contas, MeuPerfilCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(await ResponderAsync(http, contas, await casos.ObterAsync(ct), ct))));

        grupo.MapPost("", (PedidoDePerfil? p, HttpContext http, ContasPorCpf contas, MeuPerfilCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                // O CPF usado para entrar não muda pelo próprio perfil.
                if (p?.Cpf is not null && await contas.TemCpfAsync(http.Features.Get<ISessaoValidada>()!.PessoaId, ct))
                {
                    return Results.Json(new { erro = "cpf_de_acesso" }, statusCode: StatusCodes.Status409Conflict);
                }

                var novo = await casos.AtualizarAsync(new AlteracaoDoPerfil(p?.Nome, p?.Telefone, p?.Cpf, p?.MostrarTelefone, p?.Email, p?.Apelido), ct);
                return Results.Ok(await ResponderAsync(http, contas, novo, ct));
            }));

        grupo.MapPost("tema", (PedidoDeTema? p, MeuPerfilCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.DefinirTemaAsync(p?.Tema, ct);
                return Results.NoContent();
            }));

        grupo.MapPost("primeiro-acesso", (PedidoDePrimeiroAcesso? p, MeuPerfilCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.DefinirPrimeiroAcessoAsync(p?.Estado, ct);
                return Results.NoContent();
            }));

        grupo.MapPost("chaves-pix", (PedidoDeChavePix? p, MeuPerfilCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Json(Converter(await casos.AdicionarChaveAsync(p?.Tipo, p?.Valor, ct)), statusCode: StatusCodes.Status201Created)));

        grupo.MapPost("chaves-pix/{id:guid}/remover", (Guid id, MeuPerfilCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.RemoverChaveAsync(id, ct);
                return Results.NoContent();
            }));

        grupo.MapGet("foto", (HttpContext http, MeuPerfilCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                var foto = await casos.ObterFotoAsync(ct);
                if (foto is null)
                {
                    return Results.NotFound();
                }

                http.Response.Headers.CacheControl = "private, no-store";
                http.Response.Headers.XContentTypeOptions = "nosniff";
                return Results.Bytes(foto.Conteudo, foto.Tipo);
            }));

        grupo.MapPost("foto", (PedidoDeFoto? p, MeuPerfilCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.DefinirFotoAsync(Decodificar(p?.Conteudo), ct);
                return Results.NoContent();
            }));

        grupo.MapPost("foto/remover", (MeuPerfilCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.RemoverFotoAsync(ct);
                return Results.NoContent();
            }));

        return rotas;
    }

    /// <summary>Nulo para texto ausente, longo demais ou que não seja Base64; o caso de uso recusa.</summary>
    private static byte[]? Decodificar(string? texto)
    {
        // 1 MB em Base64 ocupa cerca de 1,4 milhão de caracteres.
        if (string.IsNullOrEmpty(texto) || texto.Length > 1_500_000)
        {
            return null;
        }

        var destino = new byte[texto.Length * 3 / 4 + 3];
        return Convert.TryFromBase64String(texto, destino, out var lidos) ? destino[..lidos] : null;
    }

    private static RespostaDeChavePix Converter(ChavePixDoPerfil c) => new(c.Id, c.Tipo.ToString().ToLowerInvariant(), c.Valor);

    private static async Task<RespostaDoPerfil> ResponderAsync(HttpContext http, ContasPorCpf contas, MeuPerfil perfil, CancellationToken ct)
    {
        var sessao = http.Features.Get<ISessaoValidada>()!;
        return Converter(perfil) with { EmailEditavel = ContaSemEmail.Eh(sessao.Email), CpfDeAcesso = await contas.TemCpfAsync(sessao.PessoaId, ct) };
    }

    private static RespostaDoPerfil Converter(MeuPerfil p) =>
        new(p.Email, p.Nome, p.Telefone, p.CpfMascarado, p.TemFoto, [.. p.ChavesPix.Select(Converter)], p.MostrarTelefone, Tema: p.Tema, Apelido: p.Apelido, PrimeiroAcesso: p.PrimeiroAcesso);

    private static async Task<IResult> ExecutarAsync(ILoggerFactory logs, Func<Task<IResult>> acao)
    {
        try
        {
            return await acao();
        }
        catch (AtorNaoIdentificadoException)
        {
            return Results.Unauthorized();
        }
        catch (EntradaInvalidaException e)
        {
            return Results.BadRequest(new { erro = "perfil_invalido", campo = e.Campo.ToLowerInvariant() });
        }
        catch (ChavePixRecusadaException e)
        {
            return Results.Json(new { erro = "chave_pix_" + e.Motivo }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            // Só o tipo: a mensagem ou os parâmetros de uma falha de banco poderiam conter dados pessoais.
            logs.CreateLogger(typeof(EndpointsDePerfil)).LogError("Falha ao processar o perfil ({TipoDaFalha}).", falha.GetType().Name);
            return Results.Json(new { erro = "falha_interna" }, statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
