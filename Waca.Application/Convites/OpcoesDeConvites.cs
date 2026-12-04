namespace Waca.Application.Convites;

/// <summary>Parâmetros provisórios dos convites (F-04): validade e cota máxima. Configuráveis.</summary>
public sealed class OpcoesDeConvites
{
    /// <summary>Só convida quem já tem conta (regra do beta). Desligar volta a permitir convidar qualquer e-mail.</summary>
    public bool ExigirContaExistente { get; init; } = true;

    public TimeSpan Validade { get; init; } = TimeSpan.FromDays(7);

    /// <summary>Limite de negócio por convite, validado na Application (o domínio e o banco não o impõem).</summary>
    public decimal CotaMaxima { get; init; } = 10_000m;

    /// <exception cref="InvalidOperationException">Configuração inválida.</exception>
    public void Validar()
    {
        if (Validade <= TimeSpan.Zero || CotaMaxima <= 0m)
        {
            throw new InvalidOperationException("Configuração de convites inválida.");
        }
    }
}
