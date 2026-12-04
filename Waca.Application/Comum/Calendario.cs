namespace Waca.Application.Comum;

/// <summary>Dia civil no fuso do produto (Brasil, horário de Brasília), para agrupar e exibir datas.</summary>
public static class Calendario
{
    private static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public static DateOnly Dia(DateTimeOffset instante) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, Fuso).DateTime);
}
