using Waca.Api.Autenticacao;
using Waca.Api.Grupos;
using Waca.Application.Comum;
using Waca.Application.Grupos;
using Waca.Application.Perfis;
using Waca.Infrastructure.Administracao;
using Waca.Infrastructure.Identidade;

namespace Waca.Api.Administracao;

public sealed record RespostaDoUsuarioNaLista(Guid Id, string? Nome, string CpfMascarado, string Papel);

public sealed record RespostaDeChavePixAdministrada(Guid Id, string Tipo, string Valor);

/// <summary>O CPF completo só sai aqui, para quem administra, porque a edição precisa dele.</summary>
public sealed record RespostaDoUsuario(
    Guid Id, string? Nome, string? Apelido, string? Cpf, string? EmailDaConta, string? EmailDeContato, string? Telefone, bool MostrarTelefone,
    bool TemFoto, string Papel, IReadOnlyList<RespostaDeChavePixAdministrada> ChavesPix)
{
    public override string ToString() => nameof(RespostaDoUsuario);
}

/// <summary>Alteração parcial: campo ausente mantém; texto vazio apaga.</summary>
public sealed record PedidoDeEdicaoDeUsuario(string? Nome, string? Apelido, string? Cpf, string? Telefone, string? Email, bool? MostrarTelefone)
{
    public override string ToString() => nameof(PedidoDeEdicaoDeUsuario);
}

public sealed record PedidoDeNovaSenha(string? NovaSenha)
{
    public override string ToString() => nameof(PedidoDeNovaSenha);
}

public sealed record PedidoDeChavePixAdministrada(string? Tipo, string? Valor)
{
    public override string ToString() => nameof(PedidoDeChavePixAdministrada);
}

public sealed record PedidoDeFotoAdministrada(string? Conteudo)
{
    public override string ToString() => nameof(PedidoDeFotoAdministrada);
}

/// <summary>
/// Painel do administrador: consulta e edição de contas. Toda rota confere a permissão no banco a cada pedido; esconder o
/// menu não protege nada.
/// </summary>
public static class EndpointsDeUsuariosAdministrativos
{
    public static void Mapear(RouteGroupBuilder grupo)
    {
        grupo.AddEndpointFilter(ExigirAdministradorAsync);

        grupo.MapGet("", (string? busca, int? pagina, int? tamanho, AdministracaoDeUsuarios admin, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                var p = await admin.ListarAsync(busca, Paginacao.De(pagina, tamanho), ct);
                return Results.Ok(new RespostaPaginada<RespostaDoUsuarioNaLista>(
                    [.. p.Itens.Select(u => new RespostaDoUsuarioNaLista(u.Id, u.Nome, u.CpfMascarado, u.Papel))], p.Numero, p.Tamanho, p.Total, p.TotalDePaginas));
            }));

        grupo.MapGet("{id:guid}", (Guid id, AdministracaoDeUsuarios admin, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(Converter(await admin.ObterAsync(id, ct)))));

        grupo.MapPost("{id:guid}", (Guid id, PedidoDeEdicaoDeUsuario? p, HttpContext http, AdministracaoDeUsuarios admin, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await admin.EditarAsync(Responsavel(http), id, new AlteracaoDoPerfil(p?.Nome, p?.Telefone, p?.Cpf, p?.MostrarTelefone, p?.Email, p?.Apelido), ct);
                return Results.Ok(Converter(await admin.ObterAsync(id, ct)));
            }));

        grupo.MapPost("{id:guid}/senha", (Guid id, PedidoDeNovaSenha? p, HttpContext http, AdministracaoDeUsuarios admin, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
                Results.Ok(new { sessoesEncerradas = await admin.RedefinirSenhaAsync(Responsavel(http), id, p?.NovaSenha, ct) })));

        grupo.MapPost("{id:guid}/chaves-pix", (Guid id, PedidoDeChavePixAdministrada? p, HttpContext http, AdministracaoDeUsuarios admin, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                var c = await admin.AdicionarChavePixAsync(Responsavel(http), id, p?.Tipo, p?.Valor, ct);
                return Results.Json(new RespostaDeChavePixAdministrada(c.Id, c.Tipo.ToString(), c.Valor), statusCode: StatusCodes.Status201Created);
            }));

        grupo.MapPost("{id:guid}/chaves-pix/{chaveId:guid}/remover", (Guid id, Guid chaveId, HttpContext http, AdministracaoDeUsuarios admin, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await admin.RemoverChavePixAsync(Responsavel(http), id, chaveId, ct);
                return Results.NoContent();
            }));

        grupo.MapGet("{id:guid}/foto", (Guid id, HttpContext http, AdministracaoDeUsuarios admin, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                var foto = await admin.ObterFotoAsync(id, ct);
                if (foto is null)
                {
                    return Results.NotFound();
                }

                http.Response.Headers.CacheControl = "private, no-store";
                http.Response.Headers.XContentTypeOptions = "nosniff";
                return Results.Bytes(foto.Conteudo, foto.Tipo);
            }));

        grupo.MapPost("{id:guid}/foto", (Guid id, PedidoDeFotoAdministrada? p, HttpContext http, AdministracaoDeUsuarios admin, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await admin.DefinirFotoAsync(Responsavel(http), id, Decodificar(p?.Conteudo) ?? [], ct);
                return Results.NoContent();
            }));

        grupo.MapPost("{id:guid}/foto/remover", (Guid id, HttpContext http, AdministracaoDeUsuarios admin, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await admin.DefinirFotoAsync(Responsavel(http), id, null, ct);
                return Results.NoContent();
            }));
    }

    /// <summary>Quem está logado, conforme a sessão validada pelo servidor.</summary>
    internal static Guid Responsavel(HttpContext http) => http.Features.Get<ISessaoValidada>()!.PessoaId;

    /// <summary>A permissão vem do banco a cada pedido; nada que o cliente envie conta.</summary>
    private static async ValueTask<object?> ExigirAdministradorAsync(EndpointFilterInvocationContext contexto, EndpointFilterDelegate proximo)
    {
        var http = contexto.HttpContext;
        if (http.Features.Get<ISessaoValidada>() is not { } sessao)
        {
            return Results.Unauthorized();
        }

        if (!await http.RequestServices.GetRequiredService<ContasPorCpf>().EhAdministradorAsync(sessao.PessoaId, http.RequestAborted))
        {
            // Tentativas que alteram dados ficam registradas; consultas negadas não, para não encher a auditoria.
            if (!HttpMethods.IsGet(http.Request.Method))
            {
                await http.RequestServices.GetRequiredService<AdministracaoDeUsuarios>()
                    .RegistrarAsync(sessao.PessoaId, null, "acesso_negado", null, ResultadoAuditado.Negado);
            }

            return Results.Json(new { erro = "sem_permissao_de_administrador" }, statusCode: StatusCodes.Status403Forbidden);
        }

        return await proximo(contexto);
    }

    private static RespostaDoUsuario Converter(UsuarioDetalhado u) => new(
        u.Id, u.Nome, u.Apelido, u.Cpf, u.EmailDaConta, u.EmailDeContato, u.Telefone, u.MostrarTelefone, u.TemFoto, u.Papel,
        [.. u.ChavesPix.Select(c => new RespostaDeChavePixAdministrada(c.Id, c.Tipo.ToString(), c.Valor))]);

    private static byte[]? Decodificar(string? base64)
    {
        try
        {
            return string.IsNullOrWhiteSpace(base64) ? null : Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static async Task<IResult> ExecutarAsync(ILoggerFactory logs, Func<Task<IResult>> acao)
    {
        try
        {
            return await acao();
        }
        catch (EntradaInvalidaException e)
        {
            return Results.BadRequest(new { erro = "usuario_invalido", campo = e.Campo.ToLowerInvariant() });
        }
        catch (ChavePixRecusadaException e)
        {
            return Results.Json(new { erro = e.Motivo == "limite" ? "chave_pix_limite" : "chave_pix_repetida" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (CpfJaCadastradoException)
        {
            return Results.Json(new { erro = "cpf_ja_cadastrado" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (UsuarioNaoEncontradoException)
        {
            return Results.Json(new { erro = "nao_encontrada" }, statusCode: StatusCodes.Status404NotFound);
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            // Só o tipo: a mensagem poderia conter dados pessoais.
            logs.CreateLogger(typeof(EndpointsDeUsuariosAdministrativos)).LogError("Falha na administração de usuários ({TipoDaFalha}).", falha.GetType().Name);
            return Results.Json(new { erro = "falha_interna" }, statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
