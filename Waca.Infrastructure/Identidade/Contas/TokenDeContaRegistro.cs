namespace Waca.Infrastructure.Identidade.Contas;

/// <summary>Para que serve um token de conta. Gravado como texto; o banco recusa qualquer outro valor.</summary>
public static class FinalidadeDoToken
{
    /// <summary>Confirmação do e-mail informado no cadastro público.</summary>
    public const string ConfirmacaoDeEmail = "confirmacao_email";

    /// <summary>Redefinição de senha pedida em "Esqueci minha senha".</summary>
    public const string RedefinicaoDeSenha = "redefinicao_senha";

    /// <summary>Associação de um e-mail a uma conta antiga (CPF), pedida com sessão e senha.</summary>
    public const string AssociacaoDeEmail = "associacao_email";

    public static bool Existe(string? finalidade) => finalidade is ConfirmacaoDeEmail or RedefinicaoDeSenha or AssociacaoDeEmail;
}

/// <summary>
/// Linha de <c>identidade.tokens_de_conta</c>. O token em si nunca é gravado: só o SHA-256 dos 32 bytes aleatórios.
/// </summary>
/// <remarks>
/// Cada token é ligado à conta, à finalidade e ao e-mail normalizado para o qual foi enviado. Vale até
/// <see cref="ExpiraEm"/>, uma única vez (<see cref="ConsumidoEm"/>), e é invalidado quando outro da mesma finalidade
/// é emitido. <see cref="DadosProtegidos"/> guarda, cifrado pelo Data Protection, o que só vale depois da confirmação
/// (dados opcionais do cadastro).
/// </remarks>
internal sealed class TokenDeContaRegistro
{
    public Guid Id { get; set; }

    public Guid PessoaId { get; set; }

    public string Finalidade { get; set; } = string.Empty;

    public byte[] Hash { get; set; } = [];

    public string EmailNormalizado { get; set; } = string.Empty;

    public DateTimeOffset CriadoEm { get; set; }

    public DateTimeOffset ExpiraEm { get; set; }

    public DateTimeOffset? ConsumidoEm { get; set; }

    public DateTimeOffset? InvalidadoEm { get; set; }

    /// <summary>Senhas erradas informadas com este token; ao atingir o máximo ele é invalidado.</summary>
    public int Tentativas { get; set; }

    public string? DadosProtegidos { get; set; }

    public override string ToString() => $"TokenDeConta({Id}, {Finalidade})";
}

/// <summary>
/// Linha de <c>identidade.emails_pendentes</c>: a fila (outbox) de e-mails transacionais. É gravada na mesma transação
/// que o token, para que nenhum e-mail se perca nem seja enviado sem o token correspondente.
/// </summary>
/// <remarks>
/// O conteúdo (destinatário, nome e link com o token) fica cifrado pelo Data Protection e é apagado assim que o envio
/// termina, com sucesso ou não. A linha sem conteúdo fica alguns dias para auditoria técnica e depois é removida.
/// </remarks>
internal sealed class EmailPendenteRegistro
{
    public Guid Id { get; set; }

    public string Modelo { get; set; } = string.Empty;

    public Guid? PessoaId { get; set; }

    public string? ConteudoProtegido { get; set; }

    public DateTimeOffset CriadoEm { get; set; }

    /// <summary>Depois disso o e-mail não é mais enviado (o link já teria expirado).</summary>
    public DateTimeOffset EnviarAte { get; set; }

    public DateTimeOffset ProximaTentativaEm { get; set; }

    public int Tentativas { get; set; }

    public DateTimeOffset? EnviadoEm { get; set; }

    public DateTimeOffset? DescartadoEm { get; set; }

    /// <summary>Código técnico curto do último problema (nunca a mensagem do provedor).</summary>
    public string? UltimoErro { get; set; }

    /// <summary>Identificador devolvido pelo provedor quando aceita a mensagem.</summary>
    public string? IdNoProvedor { get; set; }

    public override string ToString() => $"EmailPendente({Id}, {Modelo})";
}
