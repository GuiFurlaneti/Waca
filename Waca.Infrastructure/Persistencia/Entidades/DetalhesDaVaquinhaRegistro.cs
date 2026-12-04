namespace Waca.Infrastructure.Persistencia.Entidades;

/// <summary>Linha de <c>detalhes_vaquinha</c>: descrição e imagem, fora do agregado <c>Vaquinha</c>.</summary>
internal sealed class DetalhesDaVaquinhaRegistro
{
    public Guid VaquinhaId { get; set; }

    public string? Descricao { get; set; }

    public byte[]? Imagem { get; set; }

    public string? ImagemTipo { get; set; }
}
