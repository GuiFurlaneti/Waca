namespace Waca.Domain.ObjetosDeValor;

/// <summary>Formatação de nomes de pessoas e grupos. Não usar em e-mail, chave PIX ou identificadores.</summary>
public static class Nomes
{
    /// <summary>
    /// Título de Waquinha ou Rats: só a primeira letra vira maiúscula; o restante fica como foi digitado. Uma
    /// primeira palavra que já tem maiúscula ("iPhone") não é alterada.
    /// </summary>
    public static string CapitalizarTitulo(string titulo)
    {
        var primeira = titulo.Split(' ')[0];
        return primeira.Length > 0 && char.IsLetter(primeira[0]) && !primeira.Any(char.IsUpper)
            ? char.ToUpperInvariant(titulo[0]) + titulo[1..]
            : titulo;
    }

    /// <summary>
    /// Põe em maiúscula a primeira letra de cada palavra escrita toda em minúsculas. Palavra que já tem alguma
    /// maiúscula (sigla, "McDonald", "iPhone") fica como foi digitada.
    /// </summary>
    public static string Capitalizar(string nome)
    {
        var palavras = nome.Split(' ');
        for (var i = 0; i < palavras.Length; i++)
        {
            var p = palavras[i];
            if (p.Length > 0 && char.IsLetter(p[0]) && !p.Any(char.IsUpper))
            {
                palavras[i] = char.ToUpperInvariant(p[0]) + p[1..];
            }
        }

        return string.Join(' ', palavras);
    }
}
