namespace Waca.Api.Autenticacao;

/// <summary>
/// Controle de acesso. No beta o cadastro é fechado (padrão): só entra quem já foi cadastrado e autorizado no banco,
/// e confirmar um código nunca cria conta. Ligar <see cref="CadastroAberto"/> restaura o cadastro no primeiro acesso,
/// ponto de partida de um futuro fluxo público.
/// </summary>
public sealed class OpcoesDeAcesso
{
    public const string Secao = "Waca:Acesso";

    public bool CadastroAberto { get; init; }

    /// <summary>Entrada por código enviado ao e-mail. Desligada: nesta fase só se entra por CPF e senha.</summary>
    public bool CodigoPorEmail { get; init; }
}
