namespace Waca.Domain.ObjetosDeValor;

/// <summary>Categorias fixas de pagamentos e despesas. O código é o que se grava; nome e ícone são da interface.</summary>
public static class CategoriaDePagamento
{
    public const string Outros = "outros";

    // Para acrescentar uma categoria: uma linha aqui e outra em Waca.Web/src/componentes/Categorias.tsx. Os códigos
    // antigos continuam valendo, então os registros já gravados não mudam. Máximo de 20 caracteres.
    private static readonly (string Codigo, string Nome)[] Lista =
    [
        ("alimento", "Alimentação"), ("bebida", "Bebidas"), ("mercado", "Mercado"), ("restaurante", "Restaurante"),
        ("lazer", "Lazer"), ("transporte", "Transporte"), ("combustivel", "Combustível"), ("viagem", "Viagem"),
        ("hospedagem", "Hospedagem"), ("esportes", "Esportes"), ("academia", "Academia"), ("saude", "Saúde"),
        ("farmacia", "Farmácia"), ("moradia", "Moradia"), ("contas", "Contas"), ("compras", "Compras"),
        ("vestuario", "Vestuário"), ("tecnologia", "Tecnologia"), ("educacao", "Educação"), ("pets", "Pets"),
        ("narguile", "Narguilé"), ("servicos", "Serviços"), ("presentes", "Presentes"), (Outros, "Outros"),
    ];

    public static readonly IReadOnlyList<string> Todas = [.. Lista.Select(c => c.Codigo)];

    public static bool Existe(string? codigo) => codigo is not null && Todas.Contains(codigo);

    public static string Nome(string? codigo) => Lista.FirstOrDefault(c => c.Codigo == codigo).Nome ?? "sem categoria";
}
