namespace Waca.Infrastructure.Persistencia.Entidades;

/// <summary>
/// Linha de <c>auditoria_administrativa</c>: o que a administração fez com uma conta. Só recebe inserções e nunca guarda
/// senhas nem valores de dados pessoais, apenas os nomes dos campos alterados.
/// </summary>
internal sealed class AuditoriaAdministrativaRegistro
{
    public long Id { get; set; }

    public Guid AdministradorId { get; set; }

    public Guid? UsuarioId { get; set; }

    public string Operacao { get; set; } = "";

    public string? Campos { get; set; }

    public string Resultado { get; set; } = "";

    public DateTimeOffset OcorridoEm { get; set; }
}
