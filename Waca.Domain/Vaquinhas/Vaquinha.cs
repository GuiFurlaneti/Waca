namespace Waca.Domain.Vaquinhas;

/// <summary>
/// Fundo coletivo criado e conduzido por um único organizador responsável.
/// </summary>
/// <remarks>
/// <para>
/// Guarda identidade, nome, organizador, instante de criação e o planejamento opcional (meta e cota sugerida).
/// Não guarda totais, arrecadado, saldo, despesas nem participantes: o total combinado e o
/// arrecadado serão calculados a partir das participações e dos pagamentos, fora deste agregado.
/// </para>
/// <para>
/// O organizador é o responsável pelo fundo e, quando informa a própria cota na criação, entra também como participante.
/// Receber <see cref="OrganizadorId"/> não significa que a pessoa existe ou está autenticada;
/// isso cabe às camadas externas.
/// </para>
/// <para>
/// Identificador e instante são fornecidos pelo chamador; nada é gerado aqui. Por isso o mesmo
/// construtor serve para criar e para recuperar uma vaquinha já registrada.
/// </para>
/// <para>
/// Erros: argumento inválido gera <see cref="ArgumentException"/> (ou derivada).
/// </para>
/// </remarks>
public sealed class Vaquinha
{
    /// <exception cref="ArgumentNullException">Nome nulo.</exception>
    /// <exception cref="ArgumentException">
    /// Identificador vazio, nome vazio ou só com espaços, organizador vazio ou instante não informado.
    /// </exception>
    public Vaquinha(Guid id, string nome, Guid organizadorId, DateTimeOffset criadaEm, bool somenteCriadorRegistra = false)
    {
        ExigirId(id, nameof(id));
        if (nome is null)
        {
            throw new ArgumentNullException(nameof(nome), "O nome da vaquinha é obrigatório.");
        }

        if (string.IsNullOrWhiteSpace(nome))
        {
            throw new ArgumentException("O nome da vaquinha é obrigatório.", nameof(nome));
        }

        ExigirId(organizadorId, nameof(organizadorId));
        if (criadaEm == default)
        {
            throw new ArgumentException("O instante não foi informado.", nameof(criadaEm));
        }

        Id = id;
        Nome = nome.Trim();
        OrganizadorId = organizadorId;
        CriadaEm = criadaEm.ToUniversalTime();
        SomenteCriadorRegistra = somenteCriadorRegistra;
    }

    public Guid Id { get; }

    /// <summary>Nome informado, sem espaços nas extremidades.</summary>
    public string Nome { get; }

    /// <summary>Único organizador responsável pela vaquinha.</summary>
    public Guid OrganizadorId { get; }

    /// <summary>Instante de criação informado pelo chamador, em UTC.</summary>
    public DateTimeOffset CriadaEm { get; }

    /// <summary>Definido na criação: se verdadeiro, só o organizador lança pagamentos; senão, cada participante lança os seus.</summary>
    public bool SomenteCriadorRegistra { get; }

    /// <summary>Valor que se pretende arrecadar. Planejamento: não é o arrecadado nem a soma das cotas.</summary>
    public decimal? ValorProspectado { get; init; }

    /// <summary>Categoria principal; os pagamentos a herdam. Nula nas Waquinhas anteriores a este campo.</summary>
    public string? Categoria { get; init; }

    /// <summary>Cota sugerida em convites novos. Cada participação guarda a própria cota.</summary>
    public decimal? CotaPorParticipante { get; init; }

    /// <summary>
    /// Cota do próprio organizador, usada só na criação para abrir a participação dele. Não é gravada na vaquinha nem
    /// recuperada depois: a cota vigente é a da participação.
    /// </summary>
    public decimal? CotaDoCriador { get; init; }

    /// <summary>Administradores nomeados, além do organizador, que administra sempre.</summary>
    public Guid[] Administradores { get; init; } = [];

    /// <summary>Se verdadeiro, todos os participantes veem quanto falta de cada um (só o que falta, nunca a cota ou o pago).</summary>
    public bool ExibirFaltantes { get; init; }

    private static void ExigirId(Guid id, string parametro)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("O identificador não pode ser vazio.", parametro);
        }
    }
}

/// <summary>Quem administra a vaquinha. Fica fora da entidade, que só expõe dados.</summary>
public static class PermissoesDaVaquinha
{
    public static bool Administra(this Vaquinha vaquinha, Guid pessoaId) =>
        pessoaId == vaquinha.OrganizadorId || vaquinha.Administradores.Contains(pessoaId);
}
