namespace Waca.Application.Comum;

/// <summary>
/// Contas que entram por CPF podem não ter e-mail confirmado. Internamente elas recebem um endereço reservado
/// (domínio <c>.invalid</c>, que nunca existe), usado só como chave dos convites; ele nunca é mostrado.
/// </summary>
public static class ContaSemEmail
{
    private const string Dominio = "@sem-email.invalid";

    public static string Para(Guid pessoaId) => pessoaId.ToString("N") + Dominio;

    public static bool Eh(string? email) => email?.EndsWith(Dominio, StringComparison.OrdinalIgnoreCase) == true;

    public static string Visivel(string email) => Eh(email) ? string.Empty : email;

    public static string Apelido(string email) => Eh(email) ? "Participante" : email.Split('@')[0];
}
