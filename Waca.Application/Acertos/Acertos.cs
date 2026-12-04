using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Grupos;
using Waca.Domain.ObjetosDeValor;

namespace Waca.Application.Acertos;

/// <summary>
/// Pendência financeira individual de quem a cadastrou, sem relação com Waquinhas ou Rats. A outra pessoa é só um
/// nome: não precisa ter conta.
/// </summary>
public static class TipoDeAcerto
{
    public const string Receber = "receber";
    public const string Pagar = "pagar";

    public static bool Existe(string? tipo) => tipo is Receber or Pagar;
}

public static class FiltroDeAcertos
{
    public const string Todos = "todos";
    public const string Receber = "receber";
    public const string Pagar = "pagar";
    public const string Baixados = "baixados";

    public static bool Existe(string filtro) => filtro is Todos or Receber or Pagar or Baixados;
}

/// <summary>O que a pessoa informa. Dono e instantes são sempre preenchidos pelo servidor.</summary>
public sealed record DadosDoAcerto(string? Tipo, string? Nome, string? Descricao, DateOnly? Data, string? Categoria, string? Valor, string? ChavePix)
{
    /// <summary>Não expõe dados pessoais em logs.</summary>
    public override string ToString() => nameof(DadosDoAcerto);
}

/// <summary>Conteúdo já validado de um acerto.</summary>
public sealed record ConteudoDoAcerto(string Tipo, string Nome, string Descricao, DateOnly Data, string Categoria, decimal Valor, string? ChavePix)
{
    public override string ToString() => nameof(ConteudoDoAcerto);
}

public sealed record Acerto(Guid Id, ConteudoDoAcerto Conteudo, DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm, DateTimeOffset? BaixadoEm)
{
    public override string ToString() => nameof(Acerto);
}

/// <summary>Somente os acertos ativos: nem baixados nem excluídos.</summary>
public sealed record TotaisDeAcertos(decimal AReceber, decimal APagar)
{
    public decimal Liquido => AReceber - APagar;
}

public sealed class AcertoNaoEncontradoException() : Exception("Acerto não encontrado.");

/// <summary>A operação exige um acerto ainda ativo.</summary>
public sealed class AcertoBaixadoException() : Exception("O acerto já foi baixado.");

/// <summary>
/// Porta dos acertos. Toda operação recebe o dono e ignora o que for de outra pessoa ou tiver sido excluído. As
/// alterações guardam os valores anteriores.
/// </summary>
public interface IRepositorioDeAcertos
{
    /// <summary>Repetir a chave do mesmo dono não cria de novo e devolve o identificador já gravado.</summary>
    Task<Guid> CriarAsync(Guid donoId, Guid id, ConteudoDoAcerto conteudo, string? chave, DateTimeOffset agora, CancellationToken cancellationToken);

    Task<Acerto?> ObterAsync(Guid donoId, Guid id, CancellationToken cancellationToken);

    Task<Pagina<Acerto>> ListarAsync(Guid donoId, string filtro, Paginacao paginacao, CancellationToken cancellationToken);

    Task<TotaisDeAcertos> TotaisAsync(Guid donoId, CancellationToken cancellationToken);

    /// <exception cref="AcertoNaoEncontradoException">Não existe, é de outra pessoa ou foi excluído.</exception>
    /// <exception cref="AcertoBaixadoException">Os dados de um acerto baixado são preservados.</exception>
    Task EditarAsync(Guid donoId, Guid id, ConteudoDoAcerto conteudo, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <exception cref="AcertoNaoEncontradoException">Não existe, é de outra pessoa ou foi excluído.</exception>
    /// <exception cref="AcertoBaixadoException">Já tinha sido baixado.</exception>
    Task BaixarAsync(Guid donoId, Guid id, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>Exclusão lógica: some das listas e dos totais, mas o registro permanece no banco.</summary>
    /// <exception cref="AcertoNaoEncontradoException">Não existe, é de outra pessoa ou já foi excluído.</exception>
    Task ExcluirAsync(Guid donoId, Guid id, DateTimeOffset agora, CancellationToken cancellationToken);
}

/// <summary>Acertos da própria pessoa. A identidade vem sempre da sessão.</summary>
public sealed class MeusAcertos(IAtorAtual atorAtual, IRepositorioDeAcertos acertos, IGeradorDeIdentificadores gerador, TimeProvider relogio)
{
    public const int TamanhoDoNome = 80;
    public const int TamanhoDaDescricao = 200;
    public const int TamanhoDaChavePix = 140;
    public const decimal ValorMaximo = 999_999_999.99m;

    public async Task<(Pagina<Acerto> Pagina, TotaisDeAcertos Totais)> ListarAsync(string? filtro, Paginacao paginacao, CancellationToken ct)
    {
        var eu = atorAtual.ExigirPessoaId();
        var escolhido = string.IsNullOrEmpty(filtro) ? FiltroDeAcertos.Todos : filtro;
        if (!FiltroDeAcertos.Existe(escolhido))
        {
            throw Invalido("Filtro");
        }

        return (await acertos.ListarAsync(eu, escolhido, paginacao, ct), await acertos.TotaisAsync(eu, ct));
    }

    public async Task<Acerto> ObterAsync(Guid id, CancellationToken ct) =>
        await acertos.ObterAsync(atorAtual.ExigirPessoaId(), id, ct) ?? throw new AcertoNaoEncontradoException();

    public Task<Guid> CriarAsync(DadosDoAcerto dados, string? chave, CancellationToken ct)
    {
        var eu = atorAtual.ExigirPessoaId();
        if (chave is { Length: > 100 })
        {
            throw Invalido("Chave");
        }

        return acertos.CriarAsync(eu, gerador.NovoId(), Validar(dados), chave, relogio.GetUtcNow(), ct);
    }

    public Task EditarAsync(Guid id, DadosDoAcerto dados, CancellationToken ct) =>
        acertos.EditarAsync(atorAtual.ExigirPessoaId(), id, Validar(dados), relogio.GetUtcNow(), ct);

    public Task BaixarAsync(Guid id, CancellationToken ct) => acertos.BaixarAsync(atorAtual.ExigirPessoaId(), id, relogio.GetUtcNow(), ct);

    public Task ExcluirAsync(Guid id, CancellationToken ct) => acertos.ExcluirAsync(atorAtual.ExigirPessoaId(), id, relogio.GetUtcNow(), ct);

    private static ConteudoDoAcerto Validar(DadosDoAcerto d)
    {
        if (!TipoDeAcerto.Existe(d.Tipo))
        {
            throw Invalido("Tipo");
        }

        var nome = Texto(d.Nome, TamanhoDoNome, "Nome");
        var descricao = Texto(d.Descricao, TamanhoDaDescricao, "Descricao");
        if (d.Data is not { } data || data.Year is < 2000 or > 2100)
        {
            throw Invalido("Data");
        }

        if (!CategoriaDePagamento.Existe(d.Categoria))
        {
            throw Invalido("Categoria");
        }

        if (!decimal.TryParse(d.Valor, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor)
            || valor <= 0 || valor > ValorMaximo || decimal.Round(valor, 2) != valor)
        {
            throw Invalido("Valor");
        }

        // A chave PIX é texto livre: só os espaços das pontas saem.
        var pix = d.ChavePix?.Trim();
        if (pix is { Length: > TamanhoDaChavePix })
        {
            throw Invalido("ChavePix");
        }

        // Na descrição só a primeira palavra é ajustada; o restante fica como foi digitado.
        var espaco = descricao.IndexOf(' ');
        var primeira = espaco < 0 ? descricao : descricao[..espaco];
        descricao = Nomes.Capitalizar(primeira) + descricao[primeira.Length..];

        return new ConteudoDoAcerto(d.Tipo!, Nomes.Capitalizar(nome), descricao, data, d.Categoria!, valor, string.IsNullOrEmpty(pix) ? null : pix);
    }

    private static string Texto(string? texto, int maximo, string campo)
    {
        var limpo = texto?.Trim();
        return string.IsNullOrEmpty(limpo) || limpo.Length > maximo ? throw Invalido(campo) : limpo;
    }

    private static EntradaInvalidaException Invalido(string campo) => new(campo, "Campo inválido.", new FormatException());
}
