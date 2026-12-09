namespace Waca.Infrastructure.Persistencia.Entidades;

internal sealed class AcertoRegistro
{
    public Guid Id { get; set; }
    public Guid DonoId { get; set; }
    public string Tipo { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Descricao { get; set; } = "";
    public DateOnly Data { get; set; }
    public string Categoria { get; set; } = "";
    public decimal Valor { get; set; }
    public string? ChavePixCifrada { get; set; }
    public string? ChaveDeCriacao { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
    public DateTimeOffset AtualizadoEm { get; set; }
    public DateTimeOffset? BaixadoEm { get; set; }
    public DateTimeOffset? ExcluidoEm { get; set; }
    public Guid? ParcelamentoId { get; set; }
    public int? Parcela { get; set; }
    public int? Parcelas { get; set; }
    public string? Frequencia { get; set; }
    public int? IntervaloDias { get; set; }
}

/// <summary>Um pagamento de um acerto. Só recebe inserções e a marca de cancelamento.</summary>
internal sealed class PagamentoDeAcertoRegistro
{
    public Guid Id { get; set; }
    public Guid AcertoId { get; set; }
    public decimal Valor { get; set; }
    public DateOnly Data { get; set; }
    public string? Observacao { get; set; }
    public string? Chave { get; set; }
    public DateTimeOffset RegistradoEm { get; set; }
    public DateTimeOffset? CanceladoEm { get; set; }

    /// <summary>Por que foi cancelado, quando não é um cancelamento comum (por exemplo, quitação desfeita).</summary>
    public string? MotivoDoCancelamento { get; set; }
}

/// <summary>Um campo alterado, ou a baixa e a exclusão. Só recebe inserções.</summary>
internal sealed class AlteracaoDeAcertoRegistro
{
    public long Id { get; set; }
    public Guid AcertoId { get; set; }
    public string Campo { get; set; } = "";
    public string? Anterior { get; set; }
    public string? Novo { get; set; }
    public DateTimeOffset AlteradoEm { get; set; }
}
