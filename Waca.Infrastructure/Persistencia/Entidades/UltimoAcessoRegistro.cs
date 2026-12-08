namespace Waca.Infrastructure.Persistencia.Entidades;

/// <summary>Linha de <c>ultimos_acessos</c>: quando a pessoa usou o app pela última vez. Guarda só o instante.</summary>
internal sealed class UltimoAcessoRegistro
{
    public Guid PessoaId { get; set; }

    public DateTimeOffset Em { get; set; }
}
