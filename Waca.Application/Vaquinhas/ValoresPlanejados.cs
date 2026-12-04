using System.Globalization;
using Waca.Application.Comum;

namespace Waca.Application.Vaquinhas;

/// <summary>
/// Meta ("valor prospectado") e cota por participante de uma Waquinha. São planejamento: não criam cobrança nem
/// contam como arrecadado, que continua vindo só dos pagamentos registrados.
/// </summary>
public static class ValoresPlanejados
{
    public const decimal MetaMaxima = 999_999_999.99m;
    public const decimal CotaMaxima = 10_000m;

    /// <summary>Texto decimal com ponto. Vazio significa "sem valor".</summary>
    /// <exception cref="EntradaInvalidaException">Formato inválido, zero, negativo, acima do máximo ou com mais de duas casas.</exception>
    public static decimal? Ler(string? texto, decimal maximo, string campo)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        return decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor)
            && valor > 0 && valor <= maximo && decimal.Round(valor, 2) == valor
                ? decimal.Round(valor, 2)
                : throw new EntradaInvalidaException(campo, "Valor inválido.", new FormatException());
    }
}
