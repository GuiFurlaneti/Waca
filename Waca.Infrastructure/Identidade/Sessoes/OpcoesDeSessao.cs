namespace Waca.Infrastructure.Identidade.Sessoes;

/// <summary>Quanto tempo a sessão dura, escolhido na entrada.</summary>
public enum PoliticaDeSessao
{
    /// <summary>Sem "Manter conectado": termina ao fechar o navegador.</summary>
    Padrao,

    /// <summary>"Manter conectado" no navegador do computador.</summary>
    Computador,

    /// <summary>"Manter conectado" no celular ou no aplicativo instalado.</summary>
    Aparelho,
}

public sealed record DuracaoDaSessao(TimeSpan Inatividade, TimeSpan Teto, bool Persistente);

/// <summary>
/// Tempos das sessões. Sem "Manter conectado": 8 horas de inatividade e teto de 7 dias. Com a opção: 7 e 30 dias no
/// computador; 90 dias e 1 ano no celular ou no aplicativo instalado. Nenhuma sessão é eterna.
/// </summary>
public sealed class OpcoesDeSessao
{
    /// <summary>Expiração por inatividade (janela deslizante do cookie). Padrão: 8 horas.</summary>
    public TimeSpan Inatividade { get; init; } = TimeSpan.FromHours(8);

    /// <summary>Teto absoluto a partir da criação; nenhuma renovação o ultrapassa. Padrão: 7 dias.</summary>
    public TimeSpan TetoAbsoluto { get; init; } = TimeSpan.FromDays(7);

    public TimeSpan InatividadeNoComputador { get; init; } = TimeSpan.FromDays(7);

    public TimeSpan TetoNoComputador { get; init; } = TimeSpan.FromDays(30);

    public TimeSpan InatividadeNoAparelho { get; init; } = TimeSpan.FromDays(90);

    public TimeSpan TetoNoAparelho { get; init; } = TimeSpan.FromDays(365);

    /// <summary>De quanto em quanto tempo o cookie de uma sessão em uso é substituído.</summary>
    public TimeSpan IntervaloDeRotacao { get; init; } = TimeSpan.FromHours(24);

    /// <summary>Prazo em que o cookie substituído ainda vale, para requisições que já estavam a caminho.</summary>
    public TimeSpan ToleranciaDaRotacao { get; init; } = TimeSpan.FromMinutes(2);

    public DuracaoDaSessao Duracao(PoliticaDeSessao politica) => politica switch
    {
        PoliticaDeSessao.Computador => new(InatividadeNoComputador, TetoNoComputador, true),
        PoliticaDeSessao.Aparelho => new(InatividadeNoAparelho, TetoNoAparelho, true),
        _ => new(Inatividade, TetoAbsoluto, false),
    };

    /// <exception cref="InvalidOperationException">Tempos fora dos limites aceitos.</exception>
    public void Validar()
    {
        if (Inatividade < TimeSpan.FromMinutes(5) || Inatividade > TimeSpan.FromHours(24))
        {
            throw new InvalidOperationException("Configuração de sessão inválida: Inatividade deve estar entre 5 minutos e 24 horas.");
        }

        if (TetoAbsoluto < Inatividade || TetoAbsoluto > TimeSpan.FromDays(30))
        {
            throw new InvalidOperationException("Configuração de sessão inválida: TetoAbsoluto deve cobrir a Inatividade e não passar de 30 dias.");
        }

        // Os navegadores não guardam cookies por mais de 400 dias.
        if (InatividadeNoComputador < Inatividade || TetoNoComputador < InatividadeNoComputador || TetoNoComputador > TimeSpan.FromDays(90)
            || InatividadeNoAparelho < Inatividade || TetoNoAparelho < InatividadeNoAparelho || TetoNoAparelho > TimeSpan.FromDays(400))
        {
            throw new InvalidOperationException("Configuração de sessão inválida: tempos de \"Manter conectado\" fora dos limites.");
        }

        if (IntervaloDeRotacao < TimeSpan.FromMinutes(5) || ToleranciaDaRotacao < TimeSpan.Zero || ToleranciaDaRotacao > TimeSpan.FromMinutes(5))
        {
            throw new InvalidOperationException("Configuração de sessão inválida: rotação do cookie fora dos limites.");
        }
    }
}
