namespace Waca.Application.Comum;

internal static class AtorAtualExtensions
{
    /// <summary>
    /// Identificador do ator, ou <see cref="AtorNaoIdentificadoException"/> se ausente ou vazio.
    /// </summary>
    public static Guid ExigirPessoaId(this IAtorAtual atorAtual)
    {
        var pessoaId = atorAtual.PessoaId;
        if (pessoaId is not { } id || id == Guid.Empty)
        {
            throw new AtorNaoIdentificadoException();
        }

        return id;
    }

    /// <summary>
    /// E-mail normalizado do ator, ou <see cref="AtorNaoIdentificadoException"/> se não houver ator ou e-mail.
    /// </summary>
    public static string ExigirEmail(this IAtorAtual atorAtual)
    {
        atorAtual.ExigirPessoaId();
        return Domain.Convites.Convite.NormalizarEmail(atorAtual.Email) ?? throw new AtorNaoIdentificadoException();
    }
}
