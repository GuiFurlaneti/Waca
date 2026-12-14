namespace Waca.Api.Autenticacao;

/// <summary>
/// ATALHO SÓ PARA TESTE LOCAL, pedido pelo proprietário: a conta <see cref="Email"/> entra sempre com o código fixo
/// <see cref="Codigo"/>, sem desafio, validade nem limite de tentativas.
/// </summary>
/// <remarks>
/// Quem souber o código entra nessa conta. Por isso há duas travas: só é registrado em Development <b>e</b> com
/// <see cref="Chave"/> igual a <c>true</c> (desligado por padrão, nunca em <c>appsettings</c>), e o ambiente é
/// conferido de novo a cada uso. Não dê a essa conta dados reais.
/// </remarks>
public sealed class AcessoFixoDeDesenvolvimento(IHostEnvironment ambiente)
{
    public const string Chave = "Waca:Desenvolvimento:CodigoFixoDoAdmin";
    public const string Email = "admin@waca.local";
    public const string Codigo = "1010";

    public bool Aceita(string email, string codigo) =>
        ambiente.IsDevelopment()
        && string.Equals(email.Trim(), Email, StringComparison.OrdinalIgnoreCase)
        && string.Equals(codigo.Trim(), Codigo, StringComparison.Ordinal);
}
