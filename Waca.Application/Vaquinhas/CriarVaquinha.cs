using Waca.Domain.ObjetosDeValor;
using Waca.Application.Comum;
using Waca.Domain.Vaquinhas;

namespace Waca.Application.Vaquinhas;

/// <summary>
/// Caso de uso: o ator atual cria uma vaquinha da qual será o único organizador.
/// </summary>
/// <remarks>
/// <para>
/// O organizador é sempre o ator atual; identificador e instante são gerados aqui. Com cota informada
/// (a própria ou a por participante), o organizador já entra como participante, na mesma gravação.
/// </para>
/// <para>
/// O resultado só é devolvido depois que o repositório confirma a gravação.
/// </para>
/// </remarks>
public sealed class CriarVaquinha
{
    private readonly IAtorAtual _atorAtual;
    private readonly IRepositorioVaquinhas _repositorio;
    private readonly IGeradorDeIdentificadores _geradorDeIdentificadores;
    private readonly TimeProvider _relogio;

    public CriarVaquinha(
        IAtorAtual atorAtual,
        IRepositorioVaquinhas repositorio,
        IGeradorDeIdentificadores geradorDeIdentificadores,
        TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(atorAtual);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(geradorDeIdentificadores);
        ArgumentNullException.ThrowIfNull(relogio);

        _atorAtual = atorAtual;
        _repositorio = repositorio;
        _geradorDeIdentificadores = geradorDeIdentificadores;
        _relogio = relogio;
    }

    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="EntradaInvalidaException">O nome foi rejeitado pelo domínio.</exception>
    /// <exception cref="ChaveDeIdempotenciaReutilizadaException">A chave já foi usada com outro nome.</exception>
    /// <exception cref="FalhaNoRepositorioException">A gravação não foi concluída.</exception>
    /// <exception cref="OperationCanceledException">A operação foi cancelada.</exception>
    public async Task<VaquinhaResumo> ExecutarAsync(CriarVaquinhaComando comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var organizadorId = _atorAtual.ExigirPessoaId();

        // O domínio valida o nome no construtor, que também exige identificador e instante.
        // Um identificador gerado para um nome inválido é apenas descartado.
        Vaquinha vaquinha;
        try
        {
            vaquinha = new Vaquinha(
                _geradorDeIdentificadores.NovoId(),
                comando.Nome is null ? null! : Nomes.CapitalizarTitulo(comando.Nome.Trim()),
                organizadorId,
                _relogio.GetUtcNow(),
                comando.SomenteCriadorRegistra)
            {
                ValorProspectado = comando.ValorProspectado,
                CotaPorParticipante = comando.CotaPorParticipante,
                CotaDoCriador = comando.CotaDoCriador ?? comando.CotaPorParticipante,
                Categoria = comando.Categoria,
                ExibirFaltantes = comando.ExibirFaltantes,
            };
        }
        catch (ArgumentException excecao) when (excecao.ParamName == "nome")
        {
            throw new EntradaInvalidaException(nameof(comando.Nome), excecao.Message, excecao);
        }

        var chave = comando.ChaveDeIdempotencia;
        var gravada = vaquinha;
        try
        {
            if (chave is null)
            {
                await _repositorio.AdicionarAsync(vaquinha, cancellationToken);
            }
            else
            {
                gravada = await _repositorio.AdicionarComChaveAsync(vaquinha, chave, cancellationToken);
            }
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível gravar a vaquinha.", excecao);
        }

        if (gravada is null || gravada.OrganizadorId != organizadorId)
        {
            throw new FalhaNoRepositorioException("O repositório devolveu uma vaquinha inesperada.", null);
        }

        // Repetição da mesma chave: devolve a vaquinha original, desde que o pedido (o nome) seja o mesmo.
        if (gravada.Id != vaquinha.Id && (gravada.Nome != vaquinha.Nome || gravada.SomenteCriadorRegistra != vaquinha.SomenteCriadorRegistra
            || gravada.ValorProspectado != vaquinha.ValorProspectado || gravada.CotaPorParticipante != vaquinha.CotaPorParticipante
            || gravada.Categoria != vaquinha.Categoria))
        {
            throw new ChaveDeIdempotenciaReutilizadaException();
        }

        return new VaquinhaResumo(gravada.Id, gravada.Nome, gravada.CriadaEm);
    }
}
