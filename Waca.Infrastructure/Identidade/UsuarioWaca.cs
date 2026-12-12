using Microsoft.AspNetCore.Identity;

namespace Waca.Infrastructure.Identidade;

/// <summary>
/// Conta de usuário do Waca, persistida pelo ASP.NET Core Identity no schema <c>identidade</c>.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="IdentityUser{TKey}.Id"/> é o <c>PessoaId</c> que a Application recebe por <c>IAtorAtual</c>.
/// Ele é fornecido por quem cria a conta (Guid v7 é o formato previsto), nunca é gerado pelo banco
/// e nunca muda. O e-mail pode mudar e, por isso, não identifica a pessoa.
/// </para>
/// <para>
/// O nome de usuário do Identity é derivado do identificador (32 dígitos hexadecimais), não do e-mail.
/// A normalização de e-mail e nome é responsabilidade do Identity (<see cref="ILookupNormalizer"/>);
/// esta classe não normaliza nada.
/// </para>
/// <para>
/// Não há relação com vaquinhas ou participações: criar uma conta não cria organizador, membro nem
/// participação financeira.
/// </para>
/// </remarks>
public sealed class UsuarioWaca : IdentityUser<Guid>
{
    /// <summary>Usado pelo EF Core ao materializar a conta.</summary>
    private UsuarioWaca()
    {
    }

    /// <summary>Prepara uma conta nova, com e-mail ainda não confirmado.</summary>
    /// <param name="id">Identificador interno estável; não pode ser <see cref="Guid.Empty"/>.</param>
    /// <param name="email">Endereço informado; é gravado como recebido.</param>
    /// <param name="estado">Estado administrativo inicial, que deve ser escolhido explicitamente.</param>
    /// <exception cref="ArgumentException">Identificador vazio, e-mail em branco ou estado inexistente.</exception>
    public UsuarioWaca(Guid id, string email, EstadoConta estado)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("O identificador da conta não pode ser vazio.", nameof(id));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        if (!Enum.IsDefined(estado))
        {
            throw new ArgumentException("Estado de conta inexistente.", nameof(estado));
        }

        Id = id;
        UserName = NomeDeUsuarioPara(id);
        Email = email;
        Estado = estado;
    }

    /// <summary>Estado administrativo; independente do bloqueio temporário do Identity.</summary>
    public const string PapelComum = "usuario";
    public const string PapelDeAdministrador = "admin";

    /// <summary>Único nome de usuário aceito no lugar do CPF: o administrador inicial.</summary>
    public const string LoginDoAdministrador = "admin";

    public EstadoConta Estado { get; set; }

    /// <summary>A senha é temporária: nada além da troca é permitido até que seja substituída.</summary>
    public bool TrocarSenha { get; set; }

    /// <summary>Administrador inicial: entra pelo nome de usuário, sem CPF e sem e-mail.</summary>
    public static UsuarioWaca AdministradorInicial(Guid id) => new()
    {
        Id = id,
        UserName = LoginDoAdministrador,
        NormalizedUserName = LoginDoAdministrador.ToUpperInvariant(),
        Estado = EstadoConta.Ativa,
        Papel = PapelDeAdministrador,
    };

    /// <summary>Só o servidor altera; nenhum endpoint recebe este valor.</summary>
    public string Papel { get; set; } = PapelComum;

    /// <summary>HMAC do CPF de acesso; nulo em contas que ainda não foram regularizadas.</summary>
    public string? CpfIndice { get; set; }

    public DateTimeOffset? CriadaEm { get; set; }

    public Guid? CriadaPor { get; set; }

    /// <summary>Conta nova de CPF e senha: ativa e sem e-mail.</summary>
    public static UsuarioWaca SemEmail(Guid id) =>
        new() { Id = id, UserName = NomeDeUsuarioPara(id), NormalizedUserName = NomeDeUsuarioPara(id).ToUpperInvariant(), Estado = EstadoConta.Ativa };

    /// <summary>
    /// Indica se o estado administrativo e a confirmação de e-mail permitem acesso.
    /// </summary>
    /// <remarks>
    /// Exige <see cref="EstadoConta.Ativa"/> <b>e</b> e-mail confirmado: uma conta não verificada nunca é tratada
    /// como habilitada. Não considera o bloqueio temporário do Identity, que deve ser verificado à parte
    /// antes de qualquer emissão de sessão (fora do escopo desta entrega).
    /// </remarks>
    public bool PermiteAcesso() => Estado == EstadoConta.Ativa && (EmailConfirmed || (PasswordHash is not null && !TemEmailReal));

    /// <summary>Sufixo do endereço técnico das contas sem e-mail (ver <c>ContaSemEmail</c>).</summary>
    public const string DominioSemEmail = "@sem-email.invalid";

    /// <summary>A conta tem um endereço de e-mail de verdade (confirmado ou não).</summary>
    public bool TemEmailReal => Email is not null && !Email.EndsWith(DominioSemEmail, StringComparison.OrdinalIgnoreCase);

    /// <summary>Conta do cadastro público: e-mail real, senha, ninguém a criou por ela.</summary>
    public static UsuarioWaca DoCadastroPublico(Guid id, string email, string emailNormalizado, DateTimeOffset agora) => new()
    {
        Id = id,
        UserName = NomeDeUsuarioPara(id),
        NormalizedUserName = NomeDeUsuarioPara(id).ToUpperInvariant(),
        Email = email,
        NormalizedEmail = emailNormalizado,
        EmailConfirmed = false,
        Estado = EstadoConta.Ativa,
        Papel = PapelComum,
        CriadaEm = agora,
    };

    /// <summary>Nome de usuário do Identity derivado do identificador, sem relação com o e-mail.</summary>
    public static string NomeDeUsuarioPara(Guid id) => id.ToString("N");
}
