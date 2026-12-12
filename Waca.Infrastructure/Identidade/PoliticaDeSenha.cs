using System.Collections.Frozen;

namespace Waca.Infrastructure.Identidade;

/// <summary>
/// Política para senhas <b>novas</b> (cadastro, redefinição, troca e senhas definidas pelo administrador), decidida pela
/// equipe: de 8 a 128 caracteres, ao menos uma letra maiúscula e um caractere especial, fora da lista de senhas comuns e
/// sem conter o CPF ou o início do e-mail. Senhas já gravadas continuam valendo no login.
/// </summary>
/// <remarks>
/// A conferência é toda local: a senha nunca é enviada a serviços externos. Espaços e caracteres Unicode são aceitos,
/// e a senha nunca é truncada (acima do máximo, é recusada).
/// </remarks>
public static class PoliticaDeSenha
{
    public const int Minimo = 8;
    public const int Maximo = 128;

    public const string Tamanho = "tamanho";
    public const string Maiuscula = "maiuscula";
    public const string Especial = "especial";
    public const string Comum = "comum";
    public const string DadosPessoais = "dados_pessoais";

    /// <summary>O primeiro requisito que a senha não cumpre, ou nulo se ela é aceita.</summary>
    public static string? Recusa(string? senha, string? cpf = null, string? email = null)
    {
        if (senha is null || senha.Length is < Minimo or > Maximo || string.IsNullOrWhiteSpace(senha))
        {
            return Tamanho;
        }

        if (!senha.Any(char.IsUpper))
        {
            return Maiuscula;
        }

        if (!senha.Any(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c)))
        {
            return Especial;
        }

        var minuscula = senha.ToLowerInvariant();
        if (Comuns.Contains(minuscula) || senha.Distinct().Count() <= 2 || Comuns.Contains(SemSufixoComum(minuscula)))
        {
            return Comum;
        }

        if (!string.IsNullOrEmpty(cpf) && (senha.Contains(cpf, StringComparison.Ordinal) || new string([.. senha.Where(char.IsAsciiDigit)]) == cpf))
        {
            return DadosPessoais;
        }

        var local = email?.Split('@')[0].Trim().ToLowerInvariant();
        if (local is { Length: >= 4 } && minuscula.Contains(local, StringComparison.Ordinal))
        {
            return DadosPessoais;
        }

        return null;
    }

    public static bool Aceita(string? senha, string? cpf = null, string? email = null) => Recusa(senha, cpf, email) is null;

    // "Senha@123" e "senha!2024" são a mesma senha comum com um enfeite no fim.
    private static string SemSufixoComum(string senha) => senha.TrimEnd('!', '@', '#', '$', '%', '&', '*', '.', '?', '-', '_', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9');

    /// <summary>Senhas e bases de senha mais usadas (listas públicas de vazamentos, em português e inglês), em minúsculas.</summary>
    private static readonly FrozenSet<string> Comuns = new[]
    {
        "senha", "senha123", "senha@123", "senha#123", "minhasenha", "mudar", "mudar123", "mudar@123", "trocar", "trocar123",
        "brasil", "brasil123", "brasil@123", "admin", "admin123", "admin@123", "administrador", "root", "teste", "teste123",
        "teste@123", "acesso", "acesso123", "entrar", "usuario", "usuario123", "waca", "waca123", "waca@123", "vaquinha",
        "password", "password1", "password123", "password@123", "p@ssw0rd", "p@ssword", "passw0rd", "qwerty", "qwerty123",
        "qwerty@123", "qwertyuiop", "asdfgh", "asdfghjkl", "zxcvbnm", "abc", "abc123", "abc@123", "abcd", "abcd1234",
        "abc12345", "abcdef", "abcdefgh", "a1b2c3d4", "iloveyou", "letmein", "welcome", "welcome1", "monkey", "dragon",
        "master", "sunshine", "princess", "football", "baseball", "superman", "batman", "starwars", "trustno1", "whatever",
        "freedom", "shadow", "michael", "jesus", "jesus123", "deus", "deusefiel", "amor", "amor123", "teamo", "eueteamo",
        "flamengo", "corinthians", "palmeiras", "saopaulo", "santos", "vasco", "gremio", "internacional", "cruzeiro",
        "botafogo", "fluminense", "atletico", "familia", "felicidade", "saudade", "liberdade", "estrela", "princesa",
        "gatinha", "beleza", "brasil2024", "brasil2025", "brasil2026", "janeiro", "fevereiro", "marco", "abril", "maio",
        "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro", "segunda", "domingo", "verao", "inverno",
        "12345678", "123456789", "1234567890", "87654321", "11111111", "00000000", "12341234", "11223344", "123123123",
        "aa123456", "q1w2e3r4", "1q2w3e4r", "1q2w3e4r5t", "1qaz2wsx", "zaq12wsx", "qazwsx", "changeme", "default",
        "secret", "login", "user", "guest", "test", "test123", "demo", "temp", "temporaria", "provisoria", "novasenha",
    }.ToFrozenSet(StringComparer.Ordinal);
}
