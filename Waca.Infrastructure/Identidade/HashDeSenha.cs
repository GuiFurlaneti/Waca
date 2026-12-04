using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace Waca.Infrastructure.Identidade;

/// <summary>Argon2id (parâmetros mínimos do OWASP: 19 MiB, 2 passadas, 1 linha), com sal por senha.</summary>
public static class HashDeSenha
{
    private const int Memoria = 19456;
    private const int Passadas = 2;
    private const int Paralelismo = 1;
    private const string Prefixo = "argon2id";

    public static string Gerar(string senha)
    {
        var sal = RandomNumberGenerator.GetBytes(16);
        var hash = Calcular(senha, sal, Memoria, Passadas, Paralelismo, 32);
        return FormattableString.Invariant($"{Prefixo}${Memoria}${Passadas}${Paralelismo}${Convert.ToBase64String(sal)}${Convert.ToBase64String(hash)}");
    }

    public static bool Confere(string senha, string? gravado)
    {
        if (gravado?.Split('$') is not [Prefixo, var m, var t, var p, var sal, var hash])
        {
            return false;
        }

        var esperado = Convert.FromBase64String(hash);
        var calculado = Calcular(senha, Convert.FromBase64String(sal), int.Parse(m, CultureInfo.InvariantCulture),
            int.Parse(t, CultureInfo.InvariantCulture), int.Parse(p, CultureInfo.InvariantCulture), esperado.Length);
        return CryptographicOperations.FixedTimeEquals(calculado, esperado);
    }

    private static byte[] Calcular(string senha, byte[] sal, int memoria, int passadas, int paralelismo, int tamanho)
    {
        using var argon = new Argon2id(Encoding.UTF8.GetBytes(senha))
        {
            Salt = sal,
            MemorySize = memoria,
            Iterations = passadas,
            DegreeOfParallelism = paralelismo,
        };
        return argon.GetBytes(tamanho);
    }
}
