namespace Waca.Application.Grupos;

public static class TipoDeGrupo
{
    public const string Waquinha = "waquinha";
    public const string Rats = "rats";

    public static bool Existe(string? tipo) => tipo is Waquinha or Rats;
}

/// <summary>Página pedida. O tamanho padrão é 10 e nunca passa de 20.</summary>
public sealed record Paginacao(int Pagina, int Tamanho)
{
    public const int Padrao = 10;
    public const int Maximo = 20;

    public static Paginacao De(int? pagina, int? tamanho) =>
        new(Math.Clamp(pagina ?? 1, 1, 100_000), tamanho is { } t && t > 0 ? Math.Min(t, Maximo) : Padrao);

    public int Pular => (Pagina - 1) * Tamanho;
}

public sealed record Pagina<T>(IReadOnlyList<T> Itens, int Numero, int Tamanho, int Total)
{
    public int TotalDePaginas => Math.Max(1, (Total + Tamanho - 1) / Tamanho);
}

public enum OrdemDeGrupos
{
    Recentes,
    Antigos,
    NomeCrescente,
    NomeDecrescente,
}

/// <summary>Uma linha da lista única. Valores que não se aplicam à modalidade ou à pessoa vêm nulos.</summary>
public sealed record GrupoNaLista(
    string Tipo,
    Guid Id,
    string Nome,
    bool SouCriador,
    bool TemImagem,
    DateTimeOffset AtualizadoEm,
    int Participantes,
    decimal? Arrecadado,
    decimal? Combinado,
    decimal? APagar,
    decimal? Saldo,
    decimal? Despesas,
    int Pendencias,
    // Só nos Acertos (tipo "acerto"): o compromisso inteiro, com a próxima parcela em aberto.
    string? AcertoTipo = null,
    string? Descricao = null,
    DateOnly? Vencimento = null,
    decimal? Total = null,
    decimal? Restante = null,
    int? Parcelas = null,
    int? Quitadas = null);

public sealed record MembroAtivo(Guid PessoaId, string Nome, bool Criador, bool SouEu);

public sealed record GrupoEmComum(string Tipo, Guid Id, string Nome, bool SouCriador);

/// <summary>Resumo de um membro para outro do mesmo grupo. O telefone só vem quando a pessoa autorizou.</summary>
public sealed record PerfilDoMembro(Guid PessoaId, string Nome, bool Criador, bool SouEu, bool TemFoto, string? Telefone,
    IReadOnlyList<Waca.Application.Perfis.ChavePixDoPerfil> ChavesPix, IReadOnlyList<GrupoEmComum> GruposEmComum, string? NomeCompleto = null)
{
    public override string ToString() => nameof(PerfilDoMembro);
}

public sealed record Saida(Guid Id, string Nome, string AutorNome, bool Voluntaria, string? Observacao, DateTimeOffset Em, Guid PessoaId = default);

public sealed record ParteDaPendencia(string Nome, decimal Valor);

/// <summary>Dívida deixada por quem saiu. <see cref="Decisao"/> nula significa em aberto.</summary>
public sealed record Pendencia(
    Guid Id,
    string Nome,
    decimal Valor,
    DateTimeOffset CriadaEm,
    bool Voluntaria,
    string? ObservacaoDaSaida,
    string? Decisao,
    DateTimeOffset? DecididaEm,
    string? DecididaPorNome,
    string? ObservacaoDaDecisao,
    IReadOnlyList<ParteDaPendencia> Partes);

public static class Decisao
{
    public const string Ignorada = "ignorada";
    public const string Redistribuida = "redistribuida";
}

public sealed record SituacaoDoGrupo(bool SouCriador, IReadOnlyList<MembroAtivo> Membros, IReadOnlyList<Pendencia> Pendencias, IReadOnlyList<Saida> Saidas);

public sealed record LinkDeConvite(Guid Id, string Token, decimal? Cota, DateTimeOffset ExpiraEm, int Usos);

public sealed record ConvitePorLink(string Tipo, Guid GrupoId, string NomeDoGrupo, decimal? Cota, DateTimeOffset ExpiraEm, bool JaParticipo);

/// <summary>Recusa de regra com código estável.</summary>
public sealed class GrupoRecusadoException(string codigo) : Exception("Operação recusada.")
{
    public string Codigo { get; } = codigo;
}
