using System.Text.RegularExpressions;

namespace Waca.Domain.Perfis;

/// <summary>Tipos de chave PIX aceitos.</summary>
public enum TipoDeChavePix
{
    Cpf = 1,
    Cnpj = 2,
    Email = 3,
    Telefone = 4,
    Aleatoria = 5,
}

/// <summary>
/// Validação e normalização de dados pessoais. Cada método devolve a forma normalizada, ou
/// <see langword="null"/> se o texto for inválido. Nenhum consulta serviços externos: um valor válido aqui não
/// garante que exista na Receita Federal, na operadora ou no Banco Central.
/// </summary>
public static partial class DadosPessoais
{
    public const int TamanhoMaximoDoNome = 120;

    /// <summary>Nome sem espaços nas pontas nem repetidos, com 2 a 120 caracteres.</summary>
    public static string? NormalizarNome(string? texto)
    {
        var nome = texto is null ? null : Espacos().Replace(texto.Trim(), " ");
        return nome is { Length: >= 2 and <= TamanhoMaximoDoNome } && !nome.Any(char.IsControl) ? nome : null;
    }

    /// <summary>Texto livre, com os espaços arrumados; nulo se vazio, longo demais ou com caracteres de controle.</summary>
    public static string? NormalizarApelido(string? texto)
    {
        var apelido = texto is null ? null : Espacos().Replace(texto.Trim(), " ");
        return apelido is { Length: >= 1 and <= TamanhoMaximoDoNome } && !apelido.Any(char.IsControl) ? apelido : null;
    }

    /// <summary>11 dígitos com os dois dígitos verificadores corretos. Aceita a pontuação usual.</summary>
    public static string? NormalizarCpf(string? texto)
    {
        if (texto is null || !FormatoDeCpf().IsMatch(texto.Trim()))
        {
            return null;
        }

        var d = SoDigitos(texto);
        return d.Distinct().Count() > 1 && Verificador(d, 9, 10) == d[9] - '0' && Verificador(d, 10, 11) == d[10] - '0' ? d : null;
    }

    /// <summary>14 dígitos com os dois dígitos verificadores corretos.</summary>
    public static string? NormalizarCnpj(string? texto)
    {
        if (texto is null || !FormatoDeCnpj().IsMatch(texto.Trim()))
        {
            return null;
        }

        var d = SoDigitos(texto);
        return d.Distinct().Count() > 1 && VerificadorDeCnpj(d, 12) == d[12] - '0' && VerificadorDeCnpj(d, 13) == d[13] - '0' ? d : null;
    }

    /// <summary>Telefone brasileiro: DDD e 8 dígitos (fixo) ou 9 dígitos começando por 9 (celular). Devolve +55…</summary>
    public static string? NormalizarTelefone(string? texto)
    {
        if (texto is null || !FormatoDeTelefone().IsMatch(texto.Trim()))
        {
            return null;
        }

        var d = SoDigitos(texto);
        if (d.Length is 12 or 13 && d.StartsWith("55", StringComparison.Ordinal))
        {
            d = d[2..];
        }

        var valido = d.Length is 10 or 11 && d[0] != '0' && d[1] != '0' && (d.Length == 10 || d[2] == '9');
        return valido ? "+55" + d : null;
    }

    public static string? NormalizarEmail(string? texto)
    {
        var email = texto?.Trim().ToLowerInvariant();
        return email is { Length: > 0 and <= 77 } && FormatoDeEmail().IsMatch(email) ? email : null;
    }

    public static string? NormalizarChavePix(TipoDeChavePix tipo, string? texto) => tipo switch
    {
        TipoDeChavePix.Cpf => NormalizarCpf(texto),
        TipoDeChavePix.Cnpj => NormalizarCnpj(texto),
        TipoDeChavePix.Email => NormalizarEmail(texto),
        TipoDeChavePix.Telefone => NormalizarTelefone(texto),
        TipoDeChavePix.Aleatoria => Guid.TryParseExact(texto?.Trim(), "D", out var chave) && chave != Guid.Empty ? chave.ToString("D") : null,
        _ => null,
    };

    /// <summary>CPF para exibição: só o miolo visível (<c>***.456.789-**</c>).</summary>
    public static string MascararCpf(string cpf) =>
        cpf is { Length: 11 } ? $"***.{cpf[3..6]}.{cpf[6..9]}-**" : "***";

    /// <summary>CPF para a tabela do painel: só os dois últimos dígitos aparecem (<c>***.***.***-02</c>).</summary>
    public static string MascararCpfPeloFim(string cpf) =>
        cpf is { Length: 11 } ? $"***.***.***-{cpf[9..]}" : "***.***.***-**";

    private static string SoDigitos(string texto) => new([.. texto.Where(char.IsAsciiDigit)]);

    private static int Verificador(string d, int quantidade, int pesoInicial)
    {
        var soma = 0;
        for (var i = 0; i < quantidade; i++)
        {
            soma += (d[i] - '0') * (pesoInicial - i);
        }

        var resto = soma * 10 % 11;
        return resto == 10 ? 0 : resto;
    }

    private static int VerificadorDeCnpj(string d, int quantidade)
    {
        var soma = 0;
        var peso = quantidade - 7;
        for (var i = 0; i < quantidade; i++)
        {
            soma += (d[i] - '0') * peso;
            peso = peso == 2 ? 9 : peso - 1;
        }

        var resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();

    [GeneratedRegex(@"^([0-9]{11}|[0-9]{3}\.[0-9]{3}\.[0-9]{3}-[0-9]{2})$")]
    private static partial Regex FormatoDeCpf();

    [GeneratedRegex(@"^([0-9]{14}|[0-9]{2}\.[0-9]{3}\.[0-9]{3}/[0-9]{4}-[0-9]{2})$")]
    private static partial Regex FormatoDeCnpj();

    [GeneratedRegex(@"^\+?[0-9 ()\-]{10,20}$")]
    private static partial Regex FormatoDeTelefone();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex FormatoDeEmail();
}
