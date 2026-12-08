namespace Waca.Infrastructure.Persistencia.Entidades;

/// <summary>Linha de <c>notificacoes</c>. A chave é única por pessoa: a mesma ocorrência não se repete.</summary>
internal sealed class NotificacaoRegistro
{
    public Guid Id { get; set; }

    public Guid PessoaId { get; set; }

    public string Chave { get; set; } = null!;

    public string Modo { get; set; } = null!;

    public string Categoria { get; set; } = null!;

    public string Titulo { get; set; } = null!;

    public string Descricao { get; set; } = null!;

    public string Destino { get; set; } = null!;

    public DateTimeOffset CriadaEm { get; set; }

    public DateTimeOffset? LidaEm { get; set; }

    /// <summary>Gerada com o tipo desligado: nunca aparece.</summary>
    public bool Descartada { get; set; }
}

/// <summary>Linha de <c>notificacoes_preferencias</c>: os tipos desligados, separados por vírgula.</summary>
internal sealed class PreferenciaDeNotificacaoRegistro
{
    public Guid PessoaId { get; set; }

    public string Desligadas { get; set; } = "";
}
