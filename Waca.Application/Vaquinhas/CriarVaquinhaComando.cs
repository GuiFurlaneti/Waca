namespace Waca.Application.Vaquinhas;

/// <summary>
/// Dados informados pelo cliente para criar uma vaquinha.
/// </summary>
/// <remarks>
/// Nome e planejamento opcional. Sem <see cref="CotaDoCriador"/>, a cota do organizador é a cota por participante. Organizador, identificador e instante de criação não são aceitos do cliente:
/// vêm do ator atual, do gerador de identificadores e do relógio.
/// </remarks>
public sealed record CriarVaquinhaComando(string Nome, string? ChaveDeIdempotencia = null, bool SomenteCriadorRegistra = false,
    decimal? ValorProspectado = null, decimal? CotaPorParticipante = null, decimal? CotaDoCriador = null,
    string? Categoria = null, bool ExibirFaltantes = false);
