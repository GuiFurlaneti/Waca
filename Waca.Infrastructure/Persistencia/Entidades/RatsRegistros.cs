using Waca.Application.Rats;

namespace Waca.Infrastructure.Persistencia.Entidades;

internal sealed class RatsRegistro
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = null!;
    public string? Descricao { get; set; }
    public Guid CriadoPor { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
    public bool SomenteCriadorRegistra { get; set; }
}

internal sealed class MembroDeRatsRegistro
{
    public Guid RatsId { get; set; }
    public Guid PessoaId { get; set; }
    public DateTimeOffset EntrouEm { get; set; }
    public DateTimeOffset? SaiuEm { get; set; }
}

internal sealed class ConviteDeRatsRegistro
{
    public Guid Id { get; set; }
    public Guid RatsId { get; set; }
    public Guid PessoaId { get; set; }
    public Guid ConvidadoPor { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
    public DateTimeOffset? RespondidoEm { get; set; }
    public bool? Aceito { get; set; }
}

internal sealed class OperacaoDeRatsRegistro
{
    public Guid Id { get; set; }
    public Guid RatsId { get; set; }
    public TipoDeOperacao Tipo { get; set; }
    public Guid AutorId { get; set; }
    public DateTimeOffset CriadaEm { get; set; }
    public string? Descricao { get; set; }
    public decimal Valor { get; set; }
    public Guid? De { get; set; }
    public Guid? Para { get; set; }
    public DateOnly? Data { get; set; }
    public string? Observacao { get; set; }
    public string? Justificativa { get; set; }
    public Guid? EstornaId { get; set; }
    public string? Chave { get; set; }
    public string? Categoria { get; set; }
}

internal sealed class ParcelaDeRatsRegistro
{
    public Guid OperacaoId { get; set; }
    public Guid PessoaId { get; set; }
    public decimal Valor { get; set; }
}

internal sealed class LancamentoDeRatsRegistro
{
    public Guid OperacaoId { get; set; }
    public Guid PessoaId { get; set; }
    public Guid RatsId { get; set; }
    public decimal Variacao { get; set; }
    public decimal SaldoAnterior { get; set; }
    public decimal SaldoDepois { get; set; }
}
