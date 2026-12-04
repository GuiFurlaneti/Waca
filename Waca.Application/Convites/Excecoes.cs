namespace Waca.Application.Convites;

/// <summary>A vaquinha não existe ou não é do ator (indistinguíveis de propósito).</summary>
public sealed class VaquinhaNaoEncontradaException : Exception
{
    public VaquinhaNaoEncontradaException() : base("Vaquinha não encontrada.")
    {
    }
}

/// <summary>O convite não existe nessa vaquinha.</summary>
public sealed class ConviteNaoEncontradoException : Exception
{
    public ConviteNaoEncontradoException() : base("Convite não encontrado.")
    {
    }
}

/// <summary>Já existe um convite pendente para este e-mail nesta vaquinha.</summary>
public sealed class ConvitePendenteExistenteException : Exception
{
    public ConvitePendenteExistenteException() : base("Já existe um convite pendente para este e-mail.")
    {
    }
}

/// <summary>O convite expirou e não pode mais ser revogado nem ativado.</summary>
public sealed class ConviteExpiradoException : Exception
{
    public ConviteExpiradoException() : base("O convite expirou.")
    {
    }
}

/// <summary>O convite já foi revogado, aceito ou recusado e não pode mais mudar.</summary>
public sealed class ConviteNaoPendenteException : Exception
{
    public ConviteNaoPendenteException() : base("O convite não está pendente.")
    {
    }
}

/// <summary>A pessoa já participa desta vaquinha (ou o e-mail já tem convite aceito).</summary>
public sealed class ParticipacaoJaExisteException : Exception
{
    public ParticipacaoJaExisteException() : base("A pessoa já participa desta vaquinha.")
    {
    }
}

/// <summary>O organizador não pode aceitar convite da própria vaquinha (contribuição do organizador: D-06, pendente).</summary>
public sealed class OrganizadorNaoPodeAceitarException : Exception
{
    public OrganizadorNaoPodeAceitarException() : base("O organizador não participa como convidado da própria vaquinha.")
    {
    }
}
