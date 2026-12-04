namespace Waca.Domain.ObjetosDeValor;

/// <summary>Categorias fixas de pagamentos e despesas. O código é o que se grava; nome e ícone são da interface.</summary>
public static class CategoriaDePagamento
{
    public const string Outros = "outros";

    public static readonly IReadOnlyList<string> Todas = ["alimento", "bebida", "lazer", "transporte", "esportes", "narguile", Outros];

    public static bool Existe(string? codigo) => codigo is not null && Todas.Contains(codigo);
}
