namespace Waca.Infrastructure.Persistencia.Entidades;

/// <summary>Pessoa nomeada administradora de uma Waquinha ou de um Rats. O criador administra sem precisar de linha.</summary>
internal sealed class AdministradorDeGrupoRegistro
{
    public Guid GrupoId { get; set; }

    public Guid PessoaId { get; set; }

    public Guid ConcedidoPor { get; set; }

    public DateTimeOffset ConcedidoEm { get; set; }
}
