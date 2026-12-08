using Microsoft.EntityFrameworkCore;
using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Vaquinhas;
using Waca.Infrastructure.Persistencia;
using Waca.Infrastructure.Persistencia.Repositorios;

namespace Waca.Api.Vaquinhas;

/// <summary>Pedido de criação. O organizador é sempre o ator autenticado: nada além do nome é aceito.</summary>
public sealed record PedidoDeCriacaoDeVaquinha(string? Nome, bool SomenteCriadorRegistra = false,
    string? ValorProspectado = null, string? CotaPorParticipante = null, string? MinhaCota = null, string? Categoria = null,
    bool ExibirFaltantes = false);

/// <summary>Cota do próprio organizador, em texto decimal com ponto.</summary>
public sealed record PedidoDeMinhaCota(string? Cota);

/// <summary>Vaquinha devolvida ao seu organizador. Sem dados financeiros nem de terceiros (DEC-018).</summary>
public sealed record RespostaDeVaquinha(Guid Id, string Nome, DateTimeOffset CriadaEm);

/// <summary>Listagem das vaquinhas do ator, da mais recente para a mais antiga.</summary>
public sealed record RespostaDaListaDeVaquinhas(IReadOnlyList<RespostaDeVaquinha> Itens);

/// <summary>Composição e endpoints das vaquinhas do organizador (<c>/api/vaquinhas</c>).</summary>
public static partial class EndpointsDeVaquinhas
{
    public const string Prefixo = "/api/vaquinhas";

    /// <summary>Tamanho máximo do nome, validado na API (o domínio e o banco não têm limite).</summary>
    public const int LimiteDoNome = 80;

    /// <summary>Connection string das vaquinhas; se ausente, usa a da identidade (mesmo banco, schemas distintos).</summary>
    public const string ConnectionStringDasVaquinhas = "Vaquinhas";

    public const string CabecalhoDaChave = "Idempotency-Key";

    private static readonly object ErroDoNome = new { erro = "nome_invalido" };

    /// <summary>1 a 64 caracteres: letras ASCII, dígitos, hífen e sublinhado.</summary>
    [System.Text.RegularExpressions.GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial System.Text.RegularExpressions.Regex ChaveValida();

    public static WebApplicationBuilder AdicionarVaquinhasWaca(this WebApplicationBuilder builder)
    {
        var configuracao = builder.Configuration;
        var connectionString = configuracao.GetConnectionString(ConnectionStringDasVaquinhas)
            ?? configuracao.GetConnectionString("Identidade");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("A connection string das vaquinhas é obrigatória e deve vir de configuração segura.");
        }

        var servicos = builder.Services;
        servicos.AddDbContext<WacaDbContext>(opcoes => opcoes.UseNpgsql(connectionString));
        servicos.AddScoped<IRepositorioVaquinhas, RepositorioVaquinhas>();
        servicos.AddSingleton<IGeradorDeIdentificadores, GeradorDeIdentificadoresV7>();
        servicos.AddScoped<CriarVaquinha>();
        servicos.AddScoped<IRepositorioDaCotaDoCriador, RepositorioVaquinhas>();
        servicos.AddScoped<EntrarComMinhaCota>();
        servicos.AddScoped<ListarMinhasVaquinhas>();
        servicos.AddScoped<ObterMinhaVaquinha>();
        return builder;
    }

    public static IEndpointRouteBuilder MapearVaquinhas(this IEndpointRouteBuilder rotas)
    {
        // Autorização exigida explicitamente; POST também passa pelo CSRF global.
        var grupo = rotas.MapGroup(Prefixo).RequireAuthorization();

        grupo.MapPost("", CriarAsync);
        grupo.MapGet("", ListarAsync);
        grupo.MapGet("{id:guid}", ObterAsync);
        grupo.MapPost("{id:guid}/minha-cota", EntrarAsync);

        return rotas;
    }

    internal static async Task<IResult> CriarAsync(
        PedidoDeCriacaoDeVaquinha? pedido,
        HttpRequest requisicao,
        CriarVaquinha criar,
        ILoggerFactory logs,
        CancellationToken cancellationToken)
    {
        // Só o corpo (nome) é lido. Organizador, id e data nunca vêm do cliente.
        var nome = pedido?.Nome?.Trim();
        if (string.IsNullOrEmpty(nome) || nome.Length > LimiteDoNome)
        {
            return Results.BadRequest(ErroDoNome);
        }

        // Idempotency-Key é opcional: repetir a mesma chave (e o mesmo nome) devolve a vaquinha já criada.
        string? chave = null;
        if (requisicao.Headers.TryGetValue(CabecalhoDaChave, out var valores))
        {
            if (valores.Count != 1 || valores[0] is not { } valor || !ChaveValida().IsMatch(valor))
            {
                return Results.BadRequest(new { erro = "chave_invalida" });
            }

            chave = valor;
        }

        decimal? meta, cota, minhaCota;
        try
        {
            meta = ValoresPlanejados.Ler(pedido!.ValorProspectado, ValoresPlanejados.MetaMaxima, "valorprospectado");
            cota = ValoresPlanejados.Ler(pedido.CotaPorParticipante, ValoresPlanejados.CotaMaxima, "cotaporparticipante");
            minhaCota = ValoresPlanejados.Ler(pedido.MinhaCota, ValoresPlanejados.CotaMaxima, "minhacota");
        }
        catch (EntradaInvalidaException e)
        {
            return Results.BadRequest(new { erro = "waquinha_invalida", campo = e.Campo });
        }

        var categoria = string.IsNullOrEmpty(pedido.Categoria) ? null : pedido.Categoria;
        if (categoria is not null && !Waca.Domain.ObjetosDeValor.CategoriaDePagamento.Existe(categoria))
        {
            return Results.BadRequest(new { erro = "waquinha_invalida", campo = "categoria" });
        }

        try
        {
            var criada = await criar.ExecutarAsync(new CriarVaquinhaComando(nome, chave, pedido.SomenteCriadorRegistra, meta, cota, minhaCota, categoria, pedido.ExibirFaltantes), cancellationToken);
            return Results.Json(Converter(criada), statusCode: StatusCodes.Status201Created);
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static async Task<IResult> ListarAsync(
        ListarMinhasVaquinhas listar,
        ILoggerFactory logs,
        CancellationToken cancellationToken)
    {
        try
        {
            var vaquinhas = await listar.ExecutarAsync(cancellationToken);
            return Results.Ok(new RespostaDaListaDeVaquinhas([.. vaquinhas.Select(Converter)]));
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    /// <summary>404 igual para vaquinha inexistente e vaquinha de outra pessoa (não revela a existência).</summary>
    internal static async Task<IResult> ObterAsync(
        Guid id,
        ObterMinhaVaquinha obter,
        ILoggerFactory logs,
        CancellationToken cancellationToken)
    {
        try
        {
            var vaquinha = await obter.ExecutarAsync(id, cancellationToken);
            return vaquinha is null
                ? Results.Json(new { erro = "nao_encontrada" }, statusCode: StatusCodes.Status404NotFound)
                : Results.Ok(Converter(vaquinha));
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static async Task<IResult> EntrarAsync(Guid id, PedidoDeMinhaCota? pedido, EntrarComMinhaCota entrar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            if (ValoresPlanejados.Ler(pedido?.Cota, ValoresPlanejados.CotaMaxima, "cota") is not { } cota)
            {
                return Results.BadRequest(new { erro = "waquinha_invalida", campo = "cota" });
            }

            await entrar.ExecutarAsync(id, cota, cancellationToken);
            return Results.NoContent();
        }
        catch (EntradaInvalidaException e)
        {
            return Results.BadRequest(new { erro = "waquinha_invalida", campo = e.Campo });
        }
        catch (VaquinhaNaoEncontradaException)
        {
            return Results.Json(new { erro = "nao_encontrada" }, statusCode: StatusCodes.Status404NotFound);
        }
        catch (CriadorJaParticipaException)
        {
            return Results.Json(new { erro = "criador_ja_participa" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    private static RespostaDeVaquinha Converter(VaquinhaResumo v) => new(v.Id, v.Nome, v.CriadaEm);

    /// <summary>Erros da Application para HTTP, sem detalhes internos na resposta e sem dados pessoais no log.</summary>
    private static IResult Traduzir(Exception falha, ILoggerFactory logs)
    {
        switch (falha)
        {
            case AtorNaoIdentificadoException:
                return Results.Unauthorized();
            case ChaveDeIdempotenciaReutilizadaException:
                return Results.Json(new { erro = "chave_reutilizada" }, statusCode: StatusCodes.Status409Conflict);
            case EntradaInvalidaException:
                return Results.BadRequest(ErroDoNome);
            default:
                // Só o tipo: a mensagem de uma falha de banco poderia conter dados pessoais.
                logs.CreateLogger(typeof(EndpointsDeVaquinhas)).LogError(
                    "Falha ao processar vaquinhas ({TipoDaFalha}).",
                    falha.GetType().Name);
                return Results.Json(new { erro = "falha_interna" }, statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
