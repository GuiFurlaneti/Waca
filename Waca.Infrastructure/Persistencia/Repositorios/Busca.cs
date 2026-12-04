namespace Waca.Infrastructure.Persistencia.Repositorios;

internal static class Busca
{
    /// <summary>Padrão para ILIKE com o texto da pessoa tratado como texto, não como curinga.</summary>
    public static string Padrao(string termo)
    {
        var limpo = termo.Trim();
        limpo = limpo.Length > 80 ? limpo[..80] : limpo;
        return "%" + limpo.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
    }
}
