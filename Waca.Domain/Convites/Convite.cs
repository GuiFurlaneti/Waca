using System.Text.RegularExpressions;
using Waca.Domain.ObjetosDeValor;

namespace Waca.Domain.Convites;

/// <summary>
/// Convite individual do organizador a uma pessoa, com a cota proposta (DEC-019).
/// </summary>
/// <remarks>
/// <para>
/// Um convite pendente <b>não</b> entra no combinado: a cota só soma depois que o convidado aceita
/// (<see cref="Aceitar"/>), o que ativa a participação. Revogado, recusado, aceito e expirado nunca voltam a pendente.
/// </para>
/// <para>
/// O e-mail é normalizado (sem espaços nas pontas, minúsculas). A validade vem do chamador; o estado
/// <see cref="EstadoDoConvite.Expirado"/> é calculado a partir de <see cref="ExpiraEm"/>.
/// </para>
/// <para>Argumento inválido gera <see cref="ArgumentException"/> (ou derivada) com o nome do parâmetro.</para>
/// </remarks>
public sealed partial class Convite
{
    public const int TamanhoMaximoDoNome = 80;
    public const int TamanhoMaximoDoEmail = 254;

    private Convite(
        Guid id,
        Guid vaquinhaId,
        string nome,
        string email,
        ValorMonetario cota,
        DateTimeOffset criadoEm,
        DateTimeOffset expiraEm,
        DateTimeOffset? revogadoEm,
        DateTimeOffset? aceitoEm,
        DateTimeOffset? recusadoEm)
    {
        Id = id;
        VaquinhaId = vaquinhaId;
        Nome = nome;
        Email = email;
        Cota = cota;
        CriadoEm = criadoEm;
        ExpiraEm = expiraEm;
        RevogadoEm = revogadoEm;
        AceitoEm = aceitoEm;
        RecusadoEm = recusadoEm;
    }

    public Guid Id { get; }

    public Guid VaquinhaId { get; }

    public string Nome { get; }

    public string Email { get; }

    /// <summary>Cota proposta, sempre positiva.</summary>
    public ValorMonetario Cota { get; }

    public DateTimeOffset CriadoEm { get; }

    public DateTimeOffset ExpiraEm { get; }

    public DateTimeOffset? RevogadoEm { get; }

    public DateTimeOffset? AceitoEm { get; }

    public DateTimeOffset? RecusadoEm { get; }

    /// <exception cref="ArgumentException">Identificador vazio, nome ou e-mail inválido, cota não positiva ou validade inválida.</exception>
    public static Convite Emitir(Guid id, Guid vaquinhaId, string nome, string email, ValorMonetario cota, DateTimeOffset criadoEm, TimeSpan validade)
    {
        if (validade <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(validade), "A validade deve ser positiva.");
        }

        return Montar(id, vaquinhaId, nome, email, cota, criadoEm, criadoEm + validade, null, null, null);
    }

    /// <summary>Reconstitui um convite já gravado, aplicando as mesmas validações.</summary>
    /// <exception cref="ArgumentException">Dados inconsistentes, inclusive mais de um estado final.</exception>
    public static Convite Reconstituir(
        Guid id,
        Guid vaquinhaId,
        string nome,
        string email,
        ValorMonetario cota,
        DateTimeOffset criadoEm,
        DateTimeOffset expiraEm,
        DateTimeOffset? revogadoEm,
        DateTimeOffset? aceitoEm = null,
        DateTimeOffset? recusadoEm = null)
    {
        if (expiraEm <= criadoEm)
        {
            throw new ArgumentException("A validade deve terminar depois da emissão.", nameof(expiraEm));
        }

        var finais = new[] { revogadoEm, aceitoEm, recusadoEm }.Where(e => e is not null).ToArray();
        if (finais.Length > 1)
        {
            throw new ArgumentException("Um convite tem no máximo um estado final.", nameof(revogadoEm));
        }

        if (finais.Length == 1 && finais[0] < criadoEm)
        {
            throw new ArgumentException("O estado final não pode ser anterior à emissão.", nameof(revogadoEm));
        }

        return Montar(id, vaquinhaId, nome, email, cota, criadoEm, expiraEm, revogadoEm, aceitoEm, recusadoEm);
    }

    public EstadoDoConvite EstadoEm(DateTimeOffset agora)
    {
        if (RevogadoEm is not null)
        {
            return EstadoDoConvite.Revogado;
        }

        if (AceitoEm is not null)
        {
            return EstadoDoConvite.Aceito;
        }

        if (RecusadoEm is not null)
        {
            return EstadoDoConvite.Recusado;
        }

        return agora >= ExpiraEm ? EstadoDoConvite.Expirado : EstadoDoConvite.Pendente;
    }

    /// <summary>Normaliza um e-mail como o convite faz; <see langword="null"/> se for inválido.</summary>
    public static string? NormalizarEmail(string? email)
    {
        var normalizado = email?.Trim().ToLowerInvariant();
        return normalizado is { Length: > 0 and <= TamanhoMaximoDoEmail } && FormatoDeEmail().IsMatch(normalizado) ? normalizado : null;
    }

    /// <summary>Devolve uma cópia revogada. Só um convite ainda não encerrado (pendente ou expirado) pode ser revogado.</summary>
    /// <exception cref="InvalidOperationException">O convite já foi revogado, aceito ou recusado.</exception>
    public Convite Revogar(DateTimeOffset em)
    {
        if (RevogadoEm is not null || AceitoEm is not null || RecusadoEm is not null)
        {
            throw new InvalidOperationException("O convite já foi encerrado.");
        }

        return Reconstituir(Id, VaquinhaId, Nome, Email, Cota, CriadoEm, ExpiraEm, em);
    }

    /// <summary>Devolve uma cópia aceita. Só um convite pendente em <paramref name="em"/> pode ser aceito.</summary>
    /// <exception cref="InvalidOperationException">O convite não está pendente.</exception>
    public Convite Aceitar(DateTimeOffset em)
    {
        ExigirPendente(em);
        return Reconstituir(Id, VaquinhaId, Nome, Email, Cota, CriadoEm, ExpiraEm, null, em);
    }

    /// <summary>Devolve uma cópia recusada. Só um convite pendente em <paramref name="em"/> pode ser recusado.</summary>
    /// <exception cref="InvalidOperationException">O convite não está pendente.</exception>
    public Convite Recusar(DateTimeOffset em)
    {
        ExigirPendente(em);
        return Reconstituir(Id, VaquinhaId, Nome, Email, Cota, CriadoEm, ExpiraEm, null, null, em);
    }

    private void ExigirPendente(DateTimeOffset em)
    {
        if (EstadoEm(em) != EstadoDoConvite.Pendente)
        {
            throw new InvalidOperationException("O convite não está pendente.");
        }
    }

    private static Convite Montar(
        Guid id,
        Guid vaquinhaId,
        string nome,
        string email,
        ValorMonetario cota,
        DateTimeOffset criadoEm,
        DateTimeOffset expiraEm,
        DateTimeOffset? revogadoEm,
        DateTimeOffset? aceitoEm,
        DateTimeOffset? recusadoEm)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("O identificador não pode ser vazio.", nameof(id));
        }

        if (vaquinhaId == Guid.Empty)
        {
            throw new ArgumentException("A vaquinha não pode ser vazia.", nameof(vaquinhaId));
        }

        var nomeNormalizado = nome?.Trim();
        if (string.IsNullOrEmpty(nomeNormalizado) || nomeNormalizado.Length > TamanhoMaximoDoNome)
        {
            throw new ArgumentException($"O nome é obrigatório e tem até {TamanhoMaximoDoNome} caracteres.", nameof(nome));
        }

        var emailNormalizado = NormalizarEmail(email)
            ?? throw new ArgumentException("O e-mail é inválido.", nameof(email));

        if (cota.Valor <= 0m)
        {
            throw new ArgumentException("A cota deve ser positiva.", nameof(cota));
        }

        if (criadoEm == default)
        {
            throw new ArgumentException("O instante não foi informado.", nameof(criadoEm));
        }

        return new Convite(
            id,
            vaquinhaId,
            nomeNormalizado,
            emailNormalizado,
            cota,
            criadoEm.ToUniversalTime(),
            expiraEm.ToUniversalTime(),
            revogadoEm?.ToUniversalTime(),
            aceitoEm?.ToUniversalTime(),
            recusadoEm?.ToUniversalTime());
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex FormatoDeEmail();
}
