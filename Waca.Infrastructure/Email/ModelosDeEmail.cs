using System.Globalization;
using System.Net;
using System.Text;

namespace Waca.Infrastructure.Email;

/// <summary>Assunto, HTML e texto simples de um e-mail.</summary>
public sealed record ConteudoDeEmail(string Assunto, string Html, string Texto)
{
    public override string ToString() => nameof(ConteudoDeEmail);
}

/// <summary>
/// Modelos dos e-mails de conta. Todo dado variável é escapado no HTML. Nenhum modelo cita CPF, valores, grupos ou
/// dados financeiros, e nenhum depende de imagem ou JavaScript para ser entendido.
/// </summary>
public static class ModelosDeEmail
{
    public const string Confirmacao = "confirmacao";
    public const string Redefinicao = "redefinicao";
    public const string SenhaAlterada = "senha_alterada";
    public const string Associacao = "associacao";

    private const string Assinatura = "Waca — Mais momentos, menos contas.";
    private const string Verde = "#245f43";

    public static ConteudoDeEmail DeConfirmacao(string? nome, string link, TimeSpan validade)
    {
        var saudacao = string.IsNullOrWhiteSpace(nome) ? "Olá!" : $"Olá, {nome.Trim()}!";
        return Montar(
            "Confirme seu e-mail no Waca",
            [saudacao, "Que bom ter você por aqui.", "Confirme seu e-mail para começar a organizar seus planos, dividir despesas e acompanhar seus acertos."],
            ("Confirmar meu e-mail", link),
            [$"Este link vale por {Duracao(validade)} e pode ser usado uma única vez.", "Se você não criou uma conta no Waca, pode ignorar esta mensagem."]);
    }

    public static ConteudoDeEmail DeRedefinicao(string link, TimeSpan validade) =>
        Montar(
            "Redefina sua senha do Waca",
            ["Recebemos uma solicitação para redefinir a senha da sua conta.", "Utilize o botão abaixo para criar uma nova senha."],
            ("Redefinir minha senha", link),
            [$"Este link vale por {Duracao(validade)} e pode ser usado uma única vez.", "Se você não solicitou essa alteração, pode ignorar esta mensagem. Sua senha permanecerá a mesma."]);

    public static ConteudoDeEmail DeSenhaAlterada(string? suporte) =>
        Montar(
            "Sua senha do Waca foi alterada",
            ["A senha da sua conta foi atualizada.", "Por segurança, encerramos suas sessões anteriores."],
            null,
            [string.IsNullOrWhiteSpace(suporte)
                ? "Se você não reconhece essa alteração, entre em contato conosco pelo canal oficial de suporte do Waca."
                : $"Se você não reconhece essa alteração, entre em contato conosco pelo canal oficial de suporte: {suporte.Trim()}"]);

    /// <summary>Confirmação do e-mail que uma conta antiga (CPF) está associando ao acesso.</summary>
    public static ConteudoDeEmail DeAssociacao(string? nome, string link, TimeSpan validade)
    {
        var saudacao = string.IsNullOrWhiteSpace(nome) ? "Olá!" : $"Olá, {nome.Trim()}!";
        return Montar(
            "Confirme seu e-mail no Waca",
            [saudacao, "Recebemos um pedido para usar este endereço como e-mail de acesso da sua conta no Waca."],
            ("Confirmar meu e-mail", link),
            [$"Este link vale por {Duracao(validade)} e pode ser usado uma única vez.", "Se você não fez esse pedido, pode ignorar esta mensagem: nada muda na conta."]);
    }

    /// <summary>"24 horas", "30 minutos", "1 hora".</summary>
    public static string Duracao(TimeSpan validade)
    {
        if (validade.TotalMinutes < 60 || validade.TotalMinutes % 60 != 0)
        {
            var minutos = (int)Math.Round(validade.TotalMinutes);
            return minutos == 1 ? "1 minuto" : string.Create(CultureInfo.InvariantCulture, $"{minutos} minutos");
        }

        var horas = (int)validade.TotalHours;
        return horas == 1 ? "1 hora" : string.Create(CultureInfo.InvariantCulture, $"{horas} horas");
    }

    private static ConteudoDeEmail Montar(string assunto, string[] abertura, (string Texto, string Link)? botao, string[] fechamento)
    {
        var html = new StringBuilder()
            .Append("<!DOCTYPE html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\">")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">")
            .Append("<meta name=\"color-scheme\" content=\"light only\">")
            .Append("<title>").Append(H(assunto)).Append("</title></head>")
            .Append("<body style=\"margin:0;padding:0;background:#f4f7f5;\">")
            .Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background:#f4f7f5;\"><tr><td align=\"center\" style=\"padding:24px 12px;\">")
            .Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:520px;background:#ffffff;border:1px solid #d9e4db;border-radius:16px;\">")
            .Append("<tr><td style=\"padding:28px 28px 8px;font-family:Arial,Helvetica,sans-serif;font-size:24px;font-weight:bold;color:")
            .Append(Verde).Append(";\">Waca</td></tr>")
            .Append("<tr><td style=\"padding:8px 28px 0;font-family:Arial,Helvetica,sans-serif;font-size:16px;line-height:1.5;color:#292d2c;\">");
        foreach (var paragrafo in abertura)
        {
            html.Append("<p style=\"margin:0 0 14px;\">").Append(H(paragrafo)).Append("</p>");
        }

        if (botao is { } b)
        {
            html.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:8px 0 20px;\"><tr><td style=\"border-radius:12px;background:")
                .Append(Verde).Append(";\"><a href=\"").Append(H(b.Link))
                .Append("\" style=\"display:inline-block;padding:14px 24px;font-family:Arial,Helvetica,sans-serif;font-size:16px;font-weight:bold;color:#ffffff;text-decoration:none;border-radius:12px;\">")
                .Append(H(b.Texto)).Append("</a></td></tr></table>")
                .Append("<p style=\"margin:0 0 14px;font-size:13px;color:#46584e;\">Se o botão não funcionar, copie e cole este endereço no navegador:<br>")
                .Append("<span style=\"word-break:break-all;color:").Append(Verde).Append(";\">").Append(H(b.Link)).Append("</span></p>");
        }

        foreach (var paragrafo in fechamento)
        {
            html.Append("<p style=\"margin:0 0 14px;font-size:14px;color:#46584e;\">").Append(H(paragrafo)).Append("</p>");
        }

        html.Append("</td></tr><tr><td style=\"padding:8px 28px 28px;font-family:Arial,Helvetica,sans-serif;font-size:13px;color:#46584e;border-top:1px solid #e9efeb;\">")
            .Append("<p style=\"margin:14px 0 0;\">").Append(H(Assinatura)).Append("</p></td></tr></table></td></tr></table></body></html>");

        var texto = new StringBuilder();
        foreach (var paragrafo in abertura)
        {
            texto.Append(paragrafo).Append("\r\n\r\n");
        }

        if (botao is { } t)
        {
            texto.Append(t.Texto).Append(":\r\n").Append(t.Link).Append("\r\n\r\n");
        }

        foreach (var paragrafo in fechamento)
        {
            texto.Append(paragrafo).Append("\r\n\r\n");
        }

        texto.Append(Assinatura).Append("\r\n");
        return new ConteudoDeEmail(assunto, html.ToString(), texto.ToString());
    }

    private static string H(string valor) => WebUtility.HtmlEncode(valor);
}
