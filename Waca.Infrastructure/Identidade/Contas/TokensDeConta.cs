using System.Buffers.Text;
using System.Security.Cryptography;

namespace Waca.Infrastructure.Identidade.Contas;

/// <summary>
/// Geração e hash dos tokens de conta: 32 bytes de <see cref="RandomNumberGenerator"/>, codificados em Base64 para URL
/// (43 caracteres). O banco guarda só o SHA-256 dos bytes: com 256 bits de entropia, um hash rápido basta e um
/// vazamento do banco não revela tokens utilizáveis.
/// </summary>
internal static class TokensDeConta
{
    public const int Bytes = 32;
    public const int Caracteres = 43;

    public static (string Token, byte[] Hash) Gerar()
    {
        var bytes = RandomNumberGenerator.GetBytes(Bytes);
        try
        {
            return (Base64Url.EncodeToString(bytes), SHA256.HashData(bytes));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>Hash do token recebido, ou nulo se ele nem tem o formato de um token.</summary>
    public static byte[]? Hash(string? token)
    {
        if (token is not { Length: Caracteres } || !token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            return null;
        }

        Span<byte> bytes = stackalloc byte[Bytes];
        try
        {
            if (Base64Url.DecodeFromChars(token, bytes) != Bytes)
            {
                return null;
            }
        }
        catch (FormatException)
        {
            return null;
        }

        var hash = SHA256.HashData(bytes);
        CryptographicOperations.ZeroMemory(bytes);
        return hash;
    }
}
