namespace Waca.Api.Tests.Infraestrutura;

/// <summary>Consultas diretas ao banco descartável para conferir o estado das sessões e das contas.</summary>
public static class SessoesNoBanco
{
    /// <summary>
    /// Login completo depois de avançar o relógio além do intervalo mínimo entre emissões para o mesmo e-mail (60 s),
    /// para que várias sessões da mesma pessoa possam ser criadas no mesmo teste (até 3 por janela de 15 min).
    /// </summary>
    public static Task<Guid> EntrarAsync(this AmbienteHttp ambiente, ClienteWaca cliente, string email)
    {
        ambiente.Relogio.Avancar(TimeSpan.FromSeconds(61));
        return cliente.EntrarAsync(email);
    }

    public static async Task<Guid[]> SessoesAsync(this AmbienteHttp ambiente, Guid pessoaId) =>
        (await ambiente.Banco.ConsultarAsync($"SELECT id FROM identidade.sessoes WHERE pessoa_id = '{pessoaId}' ORDER BY id"))
        .Select(l => (Guid)l[0]!)
        .ToArray();

    public static Task<long> AbertasAsync(this AmbienteHttp ambiente, Guid pessoaId) =>
        ambiente.Banco.ContarAsync($"SELECT count(*) FROM identidade.sessoes WHERE pessoa_id = '{pessoaId}' AND revogada_em IS NULL");

    public static Task<long> RevogadasAsync(this AmbienteHttp ambiente, Guid pessoaId) =>
        ambiente.Banco.ContarAsync($"SELECT count(*) FROM identidade.sessoes WHERE pessoa_id = '{pessoaId}' AND revogada_em IS NOT NULL");

    public static async Task<string> StampAsync(this AmbienteHttp ambiente, Guid pessoaId) =>
        (string)(await ambiente.Banco.ConsultarAsync($"SELECT \"SecurityStamp\" FROM identidade.\"AspNetUsers\" WHERE \"Id\" = '{pessoaId}'"))[0][0]!;

    /// <summary>Linha completa da conta, para provar que o logout não altera nem desativa a conta.</summary>
    public static async Task<string> ContaAsync(this AmbienteHttp ambiente, Guid pessoaId) =>
        string.Join("|", (await ambiente.Banco.ConsultarAsync($"SELECT * FROM identidade.\"AspNetUsers\" WHERE \"Id\" = '{pessoaId}'"))
            .Single()
            .Select(v => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)));
}
