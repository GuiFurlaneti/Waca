using Waca.Domain.Perfis;

namespace Waca.Infrastructure.Persistencia.Entidades;

/// <summary>Linha da tabela <c>perfis</c>. O CPF é gravado cifrado.</summary>
internal sealed class PerfilRegistro
{
    public Guid PessoaId { get; set; }

    public string? Nome { get; set; }

    /// <summary>Como a pessoa quer ser chamada; separado do nome completo.</summary>
    public string? Apelido { get; set; }

    public string? Telefone { get; set; }

    /// <summary>Autorização da própria pessoa para quem divide grupos com ela ver o telefone.</summary>
    public bool MostrarTelefone { get; set; }

    public string? CpfCifrado { get; set; }

    public string? EmailDeContato { get; set; }

    /// <summary>"claro", "escuro" ou "automatico"; nulo se nunca escolhido.</summary>
    public string? Tema { get; set; }

    public string? PrimeiroAcesso { get; set; }

    public byte[]? Foto { get; set; }

    public string? FotoTipo { get; set; }
}

/// <summary>Linha da tabela <c>chaves_pix</c>. O valor é gravado cifrado.</summary>
internal sealed class ChavePixRegistro
{
    public Guid Id { get; set; }

    public Guid PessoaId { get; set; }

    public TipoDeChavePix Tipo { get; set; }

    public string ValorCifrado { get; set; } = null!;
}
