namespace Waca.Infrastructure.Persistencia.Entidades;

/// <summary>Saída de um membro. Nunca é apagada.</summary>
internal sealed class SaidaRegistro
{
    public Guid Id { get; set; }
    public string Tipo { get; set; } = null!;
    public Guid GrupoId { get; set; }
    public Guid PessoaId { get; set; }
    public string Nome { get; set; } = null!;
    public Guid AutorId { get; set; }
    public string AutorNome { get; set; } = null!;
    public bool Voluntaria { get; set; }
    public string? Observacao { get; set; }
    public DateTimeOffset Em { get; set; }
}

internal sealed class PendenciaRegistro
{
    public Guid Id { get; set; }
    public Guid SaidaId { get; set; }
    public string Tipo { get; set; } = null!;
    public Guid GrupoId { get; set; }
    public Guid PessoaId { get; set; }
    public string Nome { get; set; } = null!;
    public decimal Valor { get; set; }
    public DateTimeOffset CriadaEm { get; set; }
    public string? Decisao { get; set; }
    public DateTimeOffset? DecididaEm { get; set; }
    public Guid? DecididaPor { get; set; }
    public string? DecididaPorNome { get; set; }
    public string? Observacao { get; set; }
}

internal sealed class ParteDaPendenciaRegistro
{
    public Guid PendenciaId { get; set; }
    public Guid PessoaId { get; set; }
    public string Nome { get; set; } = null!;
    public decimal Valor { get; set; }
}

/// <summary>Auditoria de edição de um grupo. Só recebe inserções.</summary>
internal sealed class EdicaoDeGrupoRegistro
{
    public Guid Id { get; set; }
    public string Tipo { get; set; } = null!;
    public Guid GrupoId { get; set; }
    public Guid AutorId { get; set; }
    public string AutorNome { get; set; } = null!;
    public DateTimeOffset Em { get; set; }
    public string Detalhe { get; set; } = null!;
}

/// <summary>Exclusão lógica: o grupo deixa de aparecer, mas nada é apagado.</summary>
internal sealed class ExclusaoDeGrupoRegistro
{
    public Guid GrupoId { get; set; }
    public string Tipo { get; set; } = null!;
    public string Nome { get; set; } = null!;
    public Guid AutorId { get; set; }
    public string AutorNome { get; set; } = null!;
    public DateTimeOffset Em { get; set; }
}

internal sealed class DetalhesDoRatsRegistro
{
    public Guid RatsId { get; set; }
    public byte[]? Imagem { get; set; }
    public string? ImagemTipo { get; set; }
}

internal sealed class LinkDeConviteRegistro
{
    public Guid Id { get; set; }
    public string Tipo { get; set; } = null!;
    public Guid GrupoId { get; set; }
    public string TokenHash { get; set; } = null!;
    public string TokenCifrado { get; set; } = null!;
    public decimal? Cota { get; set; }
    public Guid CriadoPor { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
    public DateTimeOffset ExpiraEm { get; set; }
    public DateTimeOffset? RevogadoEm { get; set; }
    public int Usos { get; set; }
}
