namespace Waca.Application.Convites;

/// <summary>Consulta de contas autorizadas. A implementação fica fora da Application.</summary>
public interface IConsultaDeContas
{
    /// <summary>Há conta ativa e confirmada com o e-mail (já normalizado)?</summary>
    Task<bool> ExisteContaAtivaAsync(string email, CancellationToken cancellationToken);
}

/// <summary>O convite só pode ser enviado a quem já tem conta no aplicativo.</summary>
public sealed class UsuarioNaoCadastradoException : Exception
{
    public UsuarioNaoCadastradoException() : base("O convite só pode ser enviado para usuários existentes.")
    {
    }
}
