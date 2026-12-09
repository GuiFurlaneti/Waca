using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Grupos;
using Waca.Application.Pagamentos;
using Waca.Application.Rats;
using Waca.Application.Vaquinhas;
using Waca.Infrastructure.Persistencia.Repositorios;

namespace Waca.Api.Grupos;

public sealed record RespostaDeGrupo(string Tipo, Guid Id, string Nome, bool SouCriador, bool TemImagem, DateTimeOffset AtualizadoEm, int Participantes,
    string? Arrecadado, string? Combinado, string? APagar, string? Saldo, string? Despesas, int Pendencias);

public sealed record RespostaPaginada<T>(IReadOnlyList<T> Itens, int Pagina, int Tamanho, int Total, int TotalDePaginas);

public sealed record RespostaDeParte(string Nome, string Valor);

public sealed record RespostaDePendencia(Guid Id, string Nome, string Valor, DateTimeOffset CriadaEm, bool Voluntaria, string? ObservacaoDaSaida,
    string? Decisao, DateTimeOffset? DecididaEm, string? DecididaPorNome, string? ObservacaoDaDecisao, IReadOnlyList<RespostaDeParte> Partes);

public sealed record RespostaDaSituacao(bool SouCriador, IReadOnlyList<MembroAtivo> Membros, IReadOnlyList<RespostaDePendencia> Pendencias, IReadOnlyList<Saida> Saidas);

public sealed record RespostaDeLink(string Token, string? Cota, DateTimeOffset ExpiraEm, int Usos);

public sealed record RespostaDoLinkAtual(RespostaDeLink? Link);

public sealed record RespostaDeConvitePorLink(string Tipo, Guid GrupoId, string NomeDoGrupo, string? Cota, DateTimeOffset ExpiraEm, bool JaParticipo, bool Administro = false);

public sealed record PedidoDeSaida(Guid? PessoaId, string? Observacao);

public sealed record PedidoDeDecisao(string? Decisao, string? Observacao);

public sealed record PedidoDeLink(string? Cota);

public sealed record PedidoDeEnvio(string? Email);

public sealed record PedidoDeExclusao(bool Confirmar);

public sealed record RespostaDeChaveCompartilhada(string Tipo, string Valor)
{
    public override string ToString() => nameof(RespostaDeChaveCompartilhada);
}

public sealed record RespostaDoPerfilDoMembro(Guid PessoaId, string Nome, bool Criador, bool SouEu, bool TemFoto, string? Telefone,
    IReadOnlyList<RespostaDeChaveCompartilhada> ChavesPix, IReadOnlyList<GrupoEmComum> GruposEmComum, string? NomeCompleto = null, DateTimeOffset? UltimoAcesso = null)
{
    public override string ToString() => nameof(RespostaDoPerfilDoMembro);
}

public sealed record RespostaDoCabecalho(string Nome, string? Descricao, bool TemImagem, bool SouCriador, int Participantes, string Total,
    string? ValorProspectado = null, string? CotaPorParticipante = null, string? Arrecadado = null, string? Categoria = null, bool SouDono = false, bool ExibirFaltantes = false);

/// <summary>Imagem em Base64; ausente mantém a atual, salvo se <see cref="RemoverImagem"/>.</summary>
public sealed record PedidoDeEdicao(string? Nome, string? Descricao, string? Imagem, bool RemoverImagem,
    string? ValorProspectado = null, string? CotaPorParticipante = null, string? Categoria = null, bool? ExibirFaltantes = null)
{
    public override string ToString() => nameof(PedidoDeEdicao);
}

/// <summary>Quem administra além do criador; a lista substitui a anterior.</summary>
public sealed record PedidoDeAdministradores(IReadOnlyList<Guid>? Pessoas);

/// <summary>Lista única paginada, membros e pendências (<c>/api/grupos</c>) e links de convite (<c>/api/links</c>).</summary>
public static class EndpointsDeGrupos
{
    public static WebApplicationBuilder AdicionarGruposWaca(this WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<IRepositorioGrupos, RepositorioGrupos>();
        builder.Services.AddScoped<IRepositorioDeLinks, RepositorioDeLinks>();
        builder.Services.AddScoped<GruposCasosDeUso>();
        builder.Services.AddScoped<UltimosAcessos>();
        builder.Services.AddSingleton<Waca.Api.Autenticacao.RitmoDoUltimoAcesso>();
        builder.Services.AddScoped<LinksDeConviteCasosDeUso>();
        builder.Services.AddScoped<IRepositorioDeEdicao, RepositorioDeEdicao>();
        builder.Services.AddScoped<EdicaoDeGrupoCasosDeUso>();
        return builder;
    }

    /// <summary>
    /// Um grupo excluído responde como inexistente em todas as rotas que levam o id dele, antes de qualquer caso de uso.
    /// </summary>
    public static IApplicationBuilder BloquearGruposExcluidos(this IApplicationBuilder app) => app.Use(async (http, proximo) =>
    {
        if (http.User.Identity?.IsAuthenticated == true)
        {
            foreach (var chave in (string[])["id", "vaquinhaId"])
            {
                if (Guid.TryParse(http.Request.RouteValues[chave]?.ToString(), out var grupoId)
                    && await http.RequestServices.GetRequiredService<IRepositorioDeEdicao>().FoiExcluidoAsync(grupoId, http.RequestAborted))
                {
                    http.Response.StatusCode = StatusCodes.Status404NotFound;
                    await http.Response.WriteAsJsonAsync(new { erro = "nao_encontrada" }, http.RequestAborted);
                    return;
                }
            }
        }

        await proximo(http);
    });

    public static IEndpointRouteBuilder MapearGrupos(this IEndpointRouteBuilder rotas)
    {
        var g = rotas.MapGroup("/api/grupos").RequireAuthorization();

        g.MapGet("", (string? busca, string? ordem, string? direcao, int? pagina, int? tamanho, string? tipo, GruposCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            var criterio = (ordem, direcao) switch
            {
                ("nome", "desc") => OrdemDeGrupos.NomeDecrescente,
                ("nome", _) => OrdemDeGrupos.NomeCrescente,
                (_, "asc") => OrdemDeGrupos.Antigos,
                _ => OrdemDeGrupos.Recentes,
            };
            var r = await c.ListarAsync(busca, criterio, Paginacao.De(pagina, tamanho), ct, tipo is "waquinha" or "rats" ? tipo : null);
            return Results.Ok(Paginada(r, x => new RespostaDeGrupo(x.Tipo, x.Id, x.Nome, x.SouCriador, x.TemImagem, x.AtualizadoEm, x.Participantes,
                D(x.Arrecadado), D(x.Combinado), D(x.APagar), D(x.Saldo), D(x.Despesas), x.Pendencias)));
        }));

        g.MapGet("{tipo}/{id:guid}/situacao", (string tipo, Guid id, GruposCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            var s = await c.SituacaoAsync(Tipo(tipo), id, ct);
            return Results.Ok(new RespostaDaSituacao(s.SouCriador, s.Membros,
                [.. s.Pendencias.Select(p => new RespostaDePendencia(p.Id, p.Nome, D(p.Valor)!, p.CriadaEm, p.Voluntaria, p.ObservacaoDaSaida, p.Decisao,
                    p.DecididaEm, p.DecididaPorNome, p.ObservacaoDaDecisao, [.. p.Partes.Select(x => new RespostaDeParte(x.Nome, D(x.Valor)!))]))],
                s.Saidas));
        }));

        g.MapPost("{tipo}/{id:guid}/administradores", (string tipo, Guid id, PedidoDeAdministradores? p, GruposCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            if (p?.Pessoas is not { Count: <= 200 } pessoas)
            {
                return Results.BadRequest(new { erro = "dados_invalidos" });
            }

            await c.DefinirAdministradoresAsync(Tipo(tipo), id, pessoas, ct);
            return Results.NoContent();
        }));

        g.MapPost("{tipo}/{id:guid}/saidas", (string tipo, Guid id, PedidoDeSaida? p, GruposCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            await c.RemoverAsync(Tipo(tipo), id, p?.PessoaId ?? Guid.Empty, p?.Observacao, ct);
            return Results.NoContent();
        }));

        g.MapPost("{tipo}/{id:guid}/pendencias/{pendenciaId:guid}", (string tipo, Guid id, Guid pendenciaId, PedidoDeDecisao? p, GruposCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            await c.DecidirAsync(Tipo(tipo), id, pendenciaId, p?.Decisao, p?.Observacao, ct);
            return Results.NoContent();
        }));

        g.MapGet("{tipo}/{id:guid}/link", (string tipo, Guid id, LinksDeConviteCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
            Results.Ok(new RespostaDoLinkAtual(await c.ObterAsync(Tipo(tipo), id, ct) is { } l ? Link(l) : null))));

        g.MapPost("{tipo}/{id:guid}/link", (string tipo, Guid id, PedidoDeLink? p, LinksDeConviteCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
            Results.Ok(new RespostaDoLinkAtual(Link(await c.GerarAsync(Tipo(tipo), id, p?.Cota, ct))))));

        g.MapPost("{tipo}/{id:guid}/link/revogar", (string tipo, Guid id, LinksDeConviteCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            await c.RevogarAsync(Tipo(tipo), id, ct);
            return Results.NoContent();
        }));

        g.MapPost("{tipo}/{id:guid}/link/conferir-email", (string tipo, Guid id, PedidoDeEnvio? p, LinksDeConviteCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            await c.ExigirContaAsync(Tipo(tipo), id, p?.Email, ct);
            return Results.NoContent();
        }));

        g.MapPost("{tipo}/{id:guid}/excluir", (string tipo, Guid id, PedidoDeExclusao? p, EdicaoDeGrupoCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            await c.ExcluirAsync(Tipo(tipo), id, p?.Confirmar == true, ct);
            return Results.NoContent();
        }));

        g.MapGet("{tipo}/{id:guid}/membros/{pessoaId:guid}/perfil", (string tipo, Guid id, Guid pessoaId, HttpContext http, GruposCasosDeUso c, UltimosAcessos acessos, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            // Só chega aqui quem divide o grupo com a pessoa; a leitura do acesso vem depois dessa conferência.
            var m = await c.PerfilDoMembroAsync(Tipo(tipo), id, pessoaId, ct);
            http.Response.Headers.CacheControl = "private, no-store";
            return Results.Ok(new RespostaDoPerfilDoMembro(m.PessoaId, m.Nome, m.Criador, m.SouEu, m.TemFoto, m.Telefone,
                [.. m.ChavesPix.Select(k => new RespostaDeChaveCompartilhada(k.Tipo.ToString().ToLowerInvariant(), k.Valor))], m.GruposEmComum, m.NomeCompleto, await acessos.ObterAsync(m.PessoaId, ct)));
        }));

        g.MapGet("{tipo}/{id:guid}/cabecalho", (string tipo, Guid id, EdicaoDeGrupoCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            var (d, souCriador, souDono) = await c.CabecalhoAsync(Tipo(tipo), id, ct);
            return Results.Ok(new RespostaDoCabecalho(d.Nome, d.Descricao, d.TemImagem, souCriador, d.Participantes, D(d.Total)!,
                D(d.ValorProspectado), souCriador ? D(d.CotaPorParticipante) : null, tipo == TipoDeGrupo.Waquinha ? D(d.Arrecadado) : null, d.Categoria, souDono, d.ExibirFaltantes));
        }));

        g.MapPost("{tipo}/{id:guid}/edicao", (string tipo, Guid id, PedidoDeEdicao? p, EdicaoDeGrupoCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            await c.EditarAsync(Tipo(tipo), id, p?.Nome, p?.Descricao, Imagem(p?.Imagem), p?.RemoverImagem == true, ct,
                new PlanoInformado(p?.ValorProspectado, p?.CotaPorParticipante, p?.Categoria, p?.ExibirFaltantes));
            return Results.NoContent();
        }));

        g.MapGet("{tipo}/{id:guid}/edicoes", (string tipo, Guid id, int? pagina, int? tamanho, EdicaoDeGrupoCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
            Results.Ok(Paginada(await c.ListarAsync(Tipo(tipo), id, Paginacao.De(pagina, tamanho), ct), e => e))));

        g.MapGet("{tipo}/{id:guid}/imagem", (string tipo, Guid id, HttpContext http, EdicaoDeGrupoCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            if (await c.ImagemAsync(Tipo(tipo), id, ct) is not { } foto)
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "private, no-store";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Bytes(foto.Conteudo, foto.Tipo);
        }));

        var links = rotas.MapGroup("/api/links").RequireAuthorization();
        links.MapGet("{token}", (string token, LinksDeConviteCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
            Results.Ok(Convite(await c.VerAsync(token, ct)))));
        links.MapPost("{token}/aceitar", (string token, LinksDeConviteCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
            Results.Ok(Convite(await c.AceitarAsync(token, ct)))));

        return rotas;
    }

    internal static RespostaPaginada<TSaida> Paginada<T, TSaida>(Pagina<T> p, Func<T, TSaida> converter) =>
        new([.. p.Itens.Select(converter)], p.Numero, p.Tamanho, p.Total, p.TotalDePaginas);

    private static RespostaDeLink Link(LinkDeConvite l) => new(l.Token, D(l.Cota), l.ExpiraEm, l.Usos);

    private static RespostaDeConvitePorLink Convite(ConvitePorLink c) => new(c.Tipo, c.GrupoId, c.NomeDoGrupo, D(c.Cota), c.ExpiraEm, c.JaParticipo, c.Administro);

    private static string Tipo(string tipo) => TipoDeGrupo.Existe(tipo) ? tipo : throw new VaquinhaNaoEncontradaException();

    /// <summary>Texto que não é Base64 vira conteúdo vazio, recusado como imagem inválida.</summary>
    private static byte[]? Imagem(string? base64)
    {
        if (string.IsNullOrEmpty(base64))
        {
            return null;
        }

        var destino = new byte[base64.Length > 1_500_000 ? 0 : base64.Length * 3 / 4 + 3];
        return destino.Length > 0 && Convert.TryFromBase64String(base64, destino, out var lidos) ? destino[..lidos] : [];
    }

    private static string? D(decimal? v) => v?.ToString("0.00", CultureInfo.InvariantCulture);

    private static async Task<IResult> Executar(ILoggerFactory logs, Func<Task<IResult>> acao)
    {
        try
        {
            return await acao();
        }
        catch (AtorNaoIdentificadoException)
        {
            return Results.Unauthorized();
        }
        catch (Exception e) when (e is VaquinhaNaoEncontradaException or RatsNaoEncontradoException)
        {
            return Erro("nao_encontrada", StatusCodes.Status404NotFound);
        }
        catch (SemPermissaoException)
        {
            return Erro("sem_permissao", StatusCodes.Status403Forbidden);
        }
        catch (EntradaInvalidaException e)
        {
            return Results.BadRequest(new { erro = "grupo_invalido", campo = e.Campo.ToLowerInvariant() });
        }
        catch (UsuarioNaoCadastradoException)
        {
            return Erro("usuario_nao_cadastrado", StatusCodes.Status409Conflict);
        }
        catch (GrupoRecusadoException e)
        {
            return Erro(e.Codigo, e.Codigo == "link_invalido" ? StatusCodes.Status404NotFound : StatusCodes.Status409Conflict);
        }
        catch (OperacaoRecusadaException e)
        {
            return Erro(e.Codigo, StatusCodes.Status409Conflict);
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            var causa = falha.GetBaseException();
            logs.CreateLogger(typeof(EndpointsDeGrupos)).LogError("Falha ao processar grupos ({TipoDaFalha}; causa {TipoDaCausa}; banco {EstadoDoBanco}).",
                falha.GetType().Name, causa.GetType().Name, (causa as System.Data.Common.DbException)?.SqlState ?? "-");
            return Erro("falha_interna", StatusCodes.Status500InternalServerError);
        }
    }

    private static IResult Erro(string codigo, int status) => Results.Json(new { erro = codigo }, statusCode: status);
}
