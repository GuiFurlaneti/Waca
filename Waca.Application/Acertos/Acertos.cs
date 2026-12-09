using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Grupos;
using Waca.Domain.ObjetosDeValor;

namespace Waca.Application.Acertos;

/// <summary>
/// Pendência financeira individual de quem a cadastrou, sem relação com Waquinhas ou Rats. A outra pessoa é só um
/// nome: não precisa ter conta.
/// </summary>
public static class TipoDeAcerto
{
    public const string Receber = "receber";
    public const string Pagar = "pagar";

    public static bool Existe(string? tipo) => tipo is Receber or Pagar;
}

public static class FiltroDeAcertos
{
    public const string Todos = "todos";
    public const string Receber = "receber";
    public const string Pagar = "pagar";
    public const string Baixados = "baixados";

    public static bool Existe(string filtro) => filtro is Todos or Receber or Pagar or Baixados;
}

/// <summary>De quanto em quanto tempo vence a parcela seguinte. "À vista" é um acerto sem parcelamento.</summary>
public static class FrequenciaDeAcerto
{
    public const string AVista = "avista";
    public const string Mensal = "mensal";
    public const string Bimestral = "bimestral";
    public const string Trimestral = "trimestral";
    public const string Semestral = "semestral";
    public const string Anual = "anual";
    /// <summary>A cada N dias.</summary>
    public const string Personalizado = "personalizado";

    public const int MaximoDeDias = 365;

    public static bool Existe(string frequencia) => frequencia is AVista or Mensal or Bimestral or Trimestral or Semestral or Anual or Personalizado;

    /// <summary>
    /// Vencimento <paramref name="passos"/> parcelas depois da primeira. Parte sempre da primeira, para um dia 31 voltar a
    /// ser 31 depois de um mês curto. Frequência ausente (parcelamentos antigos) é mensal.
    /// </summary>
    public static DateOnly Vencimento(DateOnly primeiro, int passos, string? frequencia, int? dias) => frequencia switch
    {
        Bimestral => primeiro.AddMonths(2 * passos),
        Trimestral => primeiro.AddMonths(3 * passos),
        Semestral => primeiro.AddMonths(6 * passos),
        Anual => primeiro.AddYears(passos),
        Personalizado => primeiro.AddDays((dias ?? 30) * passos),
        _ => primeiro.AddMonths(passos),
    };
}

/// <summary>O que a pessoa informa. Dono e instantes são sempre preenchidos pelo servidor.</summary>
public sealed record DadosDoAcerto(string? Tipo, string? Nome, string? Descricao, DateOnly? Data, string? Categoria, string? Valor, string? ChavePix, int? Parcelas = null,
    string? Frequencia = null, int? IntervaloDias = null, string? Entrada = null)
{
    /// <summary>Não expõe dados pessoais em logs.</summary>
    public override string ToString() => nameof(DadosDoAcerto);
}

/// <summary>Conteúdo já validado de um acerto.</summary>
public sealed record ConteudoDoAcerto(string Tipo, string Nome, string Descricao, DateOnly Data, string Categoria, decimal Valor, string? ChavePix)
{
    public override string ToString() => nameof(ConteudoDoAcerto);
}

/// <summary>Lugar do acerto em um parcelamento. <see cref="Baixadas"/> conta as parcelas já quitadas do mesmo conjunto.</summary>
public sealed record Parcela(Guid ParcelamentoId, int Numero, int Total, int Baixadas = 0, string? Frequencia = null, int? IntervaloDias = null);

/// <summary>O parcelamento visto como um compromisso só, somando as parcelas não excluídas.</summary>
public sealed record Compromisso(decimal Total, decimal Pago, int Parcelas, int Quitadas)
{
    public decimal Restante => Total - Pago;
}

/// <summary>Pagamento (parcial ou o que restava na baixa). Nunca é apagado: um engano é cancelado e continua no histórico.</summary>
public sealed record PagamentoDeAcerto(Guid Id, decimal Valor, DateOnly Data, string? Observacao, DateTimeOffset RegistradoEm, DateTimeOffset? CanceladoEm,
    string? MotivoDoCancelamento = null)
{
    public override string ToString() => nameof(PagamentoDeAcerto);
}

public sealed record DadosDoPagamento(string? Valor, DateOnly? Data, string? Observacao)
{
    public override string ToString() => nameof(DadosDoPagamento);
}

public sealed record Acerto(Guid Id, ConteudoDoAcerto Conteudo, DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm, DateTimeOffset? BaixadoEm,
    Parcela? Parcela = null, decimal Pago = 0m, Compromisso? Compromisso = null)
{
    /// <summary>Quanto ainda falta; zero quando baixado.</summary>
    public decimal Restante => Conteudo.Valor - Pago;

    public override string ToString() => nameof(Acerto);
}

/// <summary>O que ainda falta nos acertos ativos (nem baixados nem excluídos), já descontado o pago em parte.</summary>
public sealed record TotaisDeAcertos(decimal AReceber, decimal APagar)
{
    public decimal Liquido => AReceber - APagar;
}

public sealed class AcertoNaoEncontradoException() : Exception("Acerto não encontrado.");

/// <summary>A operação exige um acerto ainda ativo.</summary>
public sealed class AcertoBaixadoException() : Exception("O acerto já foi baixado.");

public sealed class ValorAcimaDoRestanteException() : Exception("O valor é maior do que o que falta.");

public sealed class ValorAbaixoDoPagoException() : Exception("O valor ficaria menor ou igual ao que já foi pago.");

public sealed class PagamentoJaCanceladoException() : Exception("O pagamento já foi cancelado.");

/// <summary>Só um acerto totalmente quitado tem quitação a desfazer.</summary>
public sealed class AcertoEmAbertoException() : Exception("O acerto não está quitado.");

/// <summary>Não há uma operação de quitação consistente que possa ser desfeita.</summary>
public sealed class QuitacaoNaoDesfazivelException() : Exception("Não há quitação que possa ser desfeita.");

/// <summary>A última operação já não é a que foi mostrada para confirmação.</summary>
public sealed class QuitacaoMudouException() : Exception("A última operação mudou; confira de novo.");

/// <summary>
/// A última operação que quitou o compromisso. <see cref="Operacao"/> identifica o instante dela e volta no pedido de
/// desfazer, para que só a operação mostrada seja revertida.
/// </summary>
public sealed record QuitacaoDesfazivel(decimal Valor, DateTimeOffset Operacao, int Pagamentos);

/// <summary>Valor motivo do cancelamento de pagamentos feito ao desfazer a última quitação.</summary>
public static class MotivoDeCancelamento
{
    public const string QuitacaoDesfeita = "quitacao_desfeita";
}

/// <summary>
/// Porta dos acertos. Toda operação recebe o dono e ignora o que for de outra pessoa ou tiver sido excluído. As
/// alterações guardam os valores anteriores.
/// </summary>
public interface IRepositorioDeAcertos
{
    /// <summary>Repetir a chave do mesmo dono não cria de novo e devolve o identificador já gravado.</summary>
    /// <param name="entrada">Entrada inicial, gravada como pagamento na mesma transação da criação; zero se não houver.</param>
    Task<Guid> CriarAsync(Guid donoId, Guid id, ConteudoDoAcerto conteudo, string? chave, DateTimeOffset agora, CancellationToken cancellationToken, decimal entrada = 0m);

    /// <summary>
    /// Grava todas as parcelas de uma vez ou nenhuma. Repetir a chave não cria de novo. Devolve o id da primeira.
    /// </summary>
    Task<Guid> CriarParcelasAsync(Guid donoId, Guid parcelamentoId, IReadOnlyList<(Guid Id, ConteudoDoAcerto Conteudo)> parcelas, string? chave,
        DateTimeOffset agora, CancellationToken cancellationToken, string frequencia = FrequenciaDeAcerto.Mensal, int? intervaloDias = null, decimal entrada = 0m);

    /// <summary>
    /// Registra um pagamento com o acerto bloqueado; ao zerar o que falta, o acerto é baixado. Repetir a chave no mesmo
    /// acerto não registra de novo.
    /// </summary>
    /// <exception cref="ValorAcimaDoRestanteException">Maior do que o que falta.</exception>
    /// <exception cref="AcertoBaixadoException">Nada mais a pagar.</exception>
    Task RegistrarPagamentoAsync(Guid donoId, Guid id, Guid pagamentoId, decimal valor, DateOnly data, string? observacao, string? chave,
        DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>Do mais antigo ao mais novo, inclusive os cancelados.</summary>
    /// <exception cref="AcertoNaoEncontradoException">Não existe, é de outra pessoa ou foi excluído.</exception>
    Task<IReadOnlyList<PagamentoDeAcerto>> ListarPagamentosAsync(Guid donoId, Guid id, CancellationToken cancellationToken);

    /// <summary>Cancela sem apagar; um acerto baixado volta a ficar em aberto.</summary>
    /// <exception cref="AcertoNaoEncontradoException">Acerto ou pagamento inexistente para esta pessoa.</exception>
    /// <exception cref="PagamentoJaCanceladoException">Já estava cancelado.</exception>
    Task CancelarPagamentoAsync(Guid donoId, Guid id, Guid pagamentoId, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>Parcelas não excluídas, pela ordem. Vazio se o parcelamento não existe ou é de outra pessoa.</summary>
    Task<IReadOnlyList<Acerto>> ListarParcelasAsync(Guid donoId, Guid parcelamentoId, CancellationToken cancellationToken);

    /// <summary>
    /// Em uma transação, com as parcelas bloqueadas: <paramref name="planejar"/> devolve o novo conteúdo das que mudam.
    /// </summary>
    /// <exception cref="AcertoNaoEncontradoException">Não há parcelas desta pessoa com esse identificador.</exception>
    /// <param name="frequencia">Nova frequência do conjunto; nula mantém a atual.</param>
    Task EditarParcelasAsync(Guid donoId, Guid parcelamentoId,
        Func<IReadOnlyList<Acerto>, IReadOnlyDictionary<Guid, ConteudoDoAcerto>> planejar, DateTimeOffset agora, CancellationToken cancellationToken,
        string? frequencia = null, int? intervaloDias = null);

    /// <summary>Paga de uma vez o que falta das parcelas em aberto. Repetir o pedido não grava nada de novo.</summary>
    /// <exception cref="AcertoNaoEncontradoException">Não há parcelas desta pessoa com esse identificador.</exception>
    Task QuitarParcelasAsync(Guid donoId, Guid parcelamentoId, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>Distribui a entrada pelas parcelas em aberto, da primeira em diante; um movimento por parcela alcançada.</summary>
    /// <exception cref="AcertoBaixadoException">Não há parcela em aberto.</exception>
    /// <exception cref="ValorAcimaDoRestanteException">A entrada passa do que falta no conjunto.</exception>
    Task RegistrarEntradaAsync(Guid donoId, Guid parcelamentoId, decimal valor, DateOnly data, string? observacao, string? chave,
        DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>Exclusão lógica das parcelas em aberto; as baixadas ficam no histórico.</summary>
    /// <exception cref="AcertoNaoEncontradoException">Não há parcelas desta pessoa com esse identificador.</exception>
    /// <exception cref="AcertoBaixadoException">Não há parcela em aberto.</exception>
    Task ExcluirParcelasAbertasAsync(Guid donoId, Guid parcelamentoId, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>
    /// A operação que quitou o compromisso (acerto avulso ou parcelamento), se estiver quitado e o histórico for consistente.
    /// </summary>
    Task<QuitacaoDesfazivel?> UltimaQuitacaoAsync(Guid donoId, Guid compromissoId, CancellationToken cancellationToken);

    /// <summary>
    /// Em uma transação, cancela os pagamentos da última operação de quitação e reabre o que ela baixou. Nada é apagado.
    /// </summary>
    /// <exception cref="AcertoNaoEncontradoException">Não existe, é de outra pessoa ou foi excluído.</exception>
    /// <exception cref="AcertoEmAbertoException">Já está em aberto: a quitação já foi desfeita.</exception>
    /// <exception cref="QuitacaoNaoDesfazivelException">Histórico financeiro sem operação consistente.</exception>
    /// <exception cref="QuitacaoMudouException"><paramref name="operacao"/> não é mais a última operação.</exception>
    Task<QuitacaoDesfazivel> DesfazerUltimaQuitacaoAsync(Guid donoId, Guid compromissoId, DateTimeOffset operacao, DateTimeOffset agora, CancellationToken cancellationToken);

    Task<Acerto?> ObterAsync(Guid donoId, Guid id, CancellationToken cancellationToken);

    Task<Pagina<Acerto>> ListarAsync(Guid donoId, string filtro, Paginacao paginacao, CancellationToken cancellationToken, string? busca = null);

    Task<TotaisDeAcertos> TotaisAsync(Guid donoId, CancellationToken cancellationToken);

    /// <summary>Se a pessoa já anotou algum acerto que não foi excluído, quitado ou não.</summary>
    Task<bool> TemAlgumAsync(Guid donoId, CancellationToken cancellationToken);

    /// <summary>Parcelas em aberto com vencimento até <paramref name="ate"/>, das mais antigas para as mais novas.</summary>
    Task<IReadOnlyList<Acerto>> VencimentosAsync(Guid donoId, DateOnly ate, int limite, CancellationToken cancellationToken);

    /// <exception cref="AcertoNaoEncontradoException">Não existe, é de outra pessoa ou foi excluído.</exception>
    /// <exception cref="AcertoBaixadoException">Os dados de um acerto baixado são preservados.</exception>
    Task EditarAsync(Guid donoId, Guid id, ConteudoDoAcerto conteudo, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <exception cref="AcertoNaoEncontradoException">Não existe, é de outra pessoa ou foi excluído.</exception>
    /// <exception cref="AcertoBaixadoException">Já tinha sido baixado.</exception>
    Task BaixarAsync(Guid donoId, Guid id, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>Exclusão lógica: some das listas e dos totais, mas o registro permanece no banco.</summary>
    /// <exception cref="AcertoNaoEncontradoException">Não existe, é de outra pessoa ou já foi excluído.</exception>
    Task ExcluirAsync(Guid donoId, Guid id, DateTimeOffset agora, CancellationToken cancellationToken);
}

/// <summary>Acertos da própria pessoa. A identidade vem sempre da sessão.</summary>
public sealed class MeusAcertos(IAtorAtual atorAtual, IRepositorioDeAcertos acertos, IGeradorDeIdentificadores gerador, TimeProvider relogio)
{
    public const int TamanhoDoNome = 80;
    public const int TamanhoDaDescricao = 200;
    public const int TamanhoDaChavePix = 140;
    public const decimal ValorMaximo = 999_999_999.99m;
    public const int MaximoDeParcelas = 120;

    public async Task<(Pagina<Acerto> Pagina, TotaisDeAcertos Totais)> ListarAsync(string? filtro, Paginacao paginacao, CancellationToken ct, string? busca = null)
    {
        var eu = atorAtual.ExigirPessoaId();
        var escolhido = string.IsNullOrEmpty(filtro) ? FiltroDeAcertos.Todos : filtro;
        if (!FiltroDeAcertos.Existe(escolhido))
        {
            throw Invalido("Filtro");
        }

        return (await acertos.ListarAsync(eu, escolhido, paginacao, ct, busca), await acertos.TotaisAsync(eu, ct));
    }

    public async Task<Acerto> ObterAsync(Guid id, CancellationToken ct) =>
        await acertos.ObterAsync(atorAtual.ExigirPessoaId(), id, ct) ?? throw new AcertoNaoEncontradoException();

    public Task<Guid> CriarAsync(DadosDoAcerto dados, string? chave, CancellationToken ct)
    {
        var eu = atorAtual.ExigirPessoaId();
        if (chave is { Length: > 100 })
        {
            throw Invalido("Chave");
        }

        var quantidade = dados.Parcelas ?? 1;
        if (quantidade is < 1 or > MaximoDeParcelas)
        {
            throw Invalido("Parcelas");
        }

        var frequencia = string.IsNullOrEmpty(dados.Frequencia)
            ? quantidade == 1 ? FrequenciaDeAcerto.AVista : FrequenciaDeAcerto.Mensal
            : dados.Frequencia;
        if (!FrequenciaDeAcerto.Existe(frequencia))
        {
            throw Invalido("Frequencia");
        }

        // À vista é uma parcela só; com outra frequência são pelo menos duas.
        if ((frequencia == FrequenciaDeAcerto.AVista) != (quantidade == 1))
        {
            throw Invalido("Parcelas");
        }

        var dias = frequencia == FrequenciaDeAcerto.Personalizado ? dados.IntervaloDias : null;
        if (frequencia == FrequenciaDeAcerto.Personalizado && dias is not (>= 1 and <= FrequenciaDeAcerto.MaximoDeDias))
        {
            throw Invalido("IntervaloDias");
        }

        var conteudo = Validar(dados);
        var entrada = Entrada(dados.Entrada, conteudo.Valor);
        if (quantidade == 1)
        {
            return acertos.CriarAsync(eu, gerador.NovoId(), conteudo, chave, relogio.GetUtcNow(), ct, entrada);
        }

        if (FrequenciaDeAcerto.Vencimento(conteudo.Data, quantidade - 1, frequencia, dias).Year > 2100)
        {
            throw Invalido("Data");
        }

        var parcelas = Dividir(conteudo.Valor, quantidade)
            .Select((valor, i) => (gerador.NovoId(), conteudo with { Valor = valor, Data = FrequenciaDeAcerto.Vencimento(conteudo.Data, i, frequencia, dias) }))
            .ToList();
        return acertos.CriarParcelasAsync(eu, gerador.NovoId(), parcelas, chave, relogio.GetUtcNow(), ct, frequencia, dias, entrada);
    }

    /// <summary>Vazio ou zero é sem entrada. A entrada é parte do valor: tem de ser menor do que o total.</summary>
    private static decimal Entrada(string? texto, decimal total)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return 0m;
        }

        if (!decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor)
            || valor < 0 || decimal.Round(valor, 2) != valor || valor >= total)
        {
            throw Invalido("Entrada");
        }

        return valor;
    }

    /// <summary>A operação que quitou o compromisso, para o aviso antes de desfazer; nulo se não houver.</summary>
    public Task<QuitacaoDesfazivel?> UltimaQuitacaoAsync(Guid compromissoId, CancellationToken ct) =>
        acertos.UltimaQuitacaoAsync(atorAtual.ExigirPessoaId(), compromissoId, ct);

    public Task<QuitacaoDesfazivel> DesfazerUltimaQuitacaoAsync(Guid compromissoId, string? operacao, CancellationToken ct) =>
        DateTimeOffset.TryParse(operacao, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var instante)
            ? acertos.DesfazerUltimaQuitacaoAsync(atorAtual.ExigirPessoaId(), compromissoId, instante, relogio.GetUtcNow(), ct)
            : throw Invalido("Operacao");

    public Task RegistrarPagamentoAsync(Guid id, DadosDoPagamento dados, string? chave, CancellationToken ct)
    {
        var (eu, valor, data, observacao, agora) = LerPagamento(dados, chave);
        return acertos.RegistrarPagamentoAsync(eu, id, gerador.NovoId(), valor, data, observacao, chave, agora, ct);
    }

    /// <summary>Entrada no compromisso parcelado: valor recebido ou pago, conforme o tipo.</summary>
    public Task RegistrarEntradaAsync(Guid parcelamentoId, DadosDoPagamento dados, string? chave, CancellationToken ct)
    {
        var (eu, valor, data, observacao, agora) = LerPagamento(dados, chave);
        return acertos.RegistrarEntradaAsync(eu, parcelamentoId, valor, data, observacao, chave, agora, ct);
    }

    public Task QuitarParcelamentoAsync(Guid parcelamentoId, CancellationToken ct) =>
        acertos.QuitarParcelasAsync(atorAtual.ExigirPessoaId(), parcelamentoId, relogio.GetUtcNow(), ct);

    private (Guid Eu, decimal Valor, DateOnly Data, string? Observacao, DateTimeOffset Agora) LerPagamento(DadosDoPagamento dados, string? chave)
    {
        var eu = atorAtual.ExigirPessoaId();
        if (chave is { Length: > 100 })
        {
            throw Invalido("Chave");
        }

        var valor = Dinheiro(dados.Valor);
        var agora = relogio.GetUtcNow();
        if (dados.Data is not { } data || data.Year < 2000 || data > Calendario.Dia(agora))
        {
            throw Invalido("Data");
        }

        var observacao = dados.Observacao?.Trim();
        if (observacao is { Length: > TamanhoDaDescricao })
        {
            throw Invalido("Observacao");
        }

        return (eu, valor, data, string.IsNullOrEmpty(observacao) ? null : observacao, agora);
    }

    public Task<IReadOnlyList<PagamentoDeAcerto>> ListarPagamentosAsync(Guid id, CancellationToken ct) =>
        acertos.ListarPagamentosAsync(atorAtual.ExigirPessoaId(), id, ct);

    public Task CancelarPagamentoAsync(Guid id, Guid pagamentoId, CancellationToken ct) =>
        acertos.CancelarPagamentoAsync(atorAtual.ExigirPessoaId(), id, pagamentoId, relogio.GetUtcNow(), ct);

    /// <summary>Divide em centavos inteiros; a sobra vai, um centavo cada, para as primeiras parcelas.</summary>
    public static IReadOnlyList<decimal> Dividir(decimal total, int quantidade)
    {
        var centavos = (long)(total * 100);
        if (centavos < quantidade)
        {
            throw Invalido("Valor");
        }

        var (cada, sobra) = Math.DivRem(centavos, quantidade);
        return [.. Enumerable.Range(0, quantidade).Select(i => (cada + (i < sobra ? 1 : 0)) / 100m)];
    }

    public async Task<IReadOnlyList<Acerto>> ListarParcelasAsync(Guid parcelamentoId, CancellationToken ct)
    {
        var parcelas = await acertos.ListarParcelasAsync(atorAtual.ExigirPessoaId(), parcelamentoId, ct);
        return parcelas.Count > 0 ? parcelas : throw new AcertoNaoEncontradoException();
    }

    /// <summary>
    /// Edita o parcelamento inteiro. Só as parcelas em aberto mudam. O valor informado é o total: o que falta depois das
    /// baixadas é redividido apenas se o total mudou. A data é o vencimento da primeira em aberto; as seguintes só são
    /// remarcadas se ela mudou ou se a frequência mudou.
    /// </summary>
    public Task EditarParcelamentoAsync(Guid parcelamentoId, DadosDoAcerto dados, CancellationToken ct)
    {
        var eu = atorAtual.ExigirPessoaId();
        var novo = Validar(dados);
        var frequencia = string.IsNullOrEmpty(dados.Frequencia) ? null : dados.Frequencia;
        // Um parcelamento não vira à vista.
        if (frequencia is not null && (!FrequenciaDeAcerto.Existe(frequencia) || frequencia == FrequenciaDeAcerto.AVista))
        {
            throw Invalido("Frequencia");
        }

        var dias = frequencia == FrequenciaDeAcerto.Personalizado ? dados.IntervaloDias : null;
        if (frequencia == FrequenciaDeAcerto.Personalizado && dias is not (>= 1 and <= FrequenciaDeAcerto.MaximoDeDias))
        {
            throw Invalido("IntervaloDias");
        }

        return acertos.EditarParcelasAsync(eu, parcelamentoId, todas =>
        {
            var abertas = todas.Where(a => a.BaixadoEm is null).ToList();
            if (abertas.Count == 0)
            {
                throw new AcertoBaixadoException();
            }

            var valores = abertas.Select(a => a.Conteudo.Valor).ToList();
            if (novo.Valor != todas.Sum(a => a.Conteudo.Valor))
            {
                var restante = novo.Valor - todas.Where(a => a.BaixadoEm is not null).Sum(a => a.Conteudo.Valor);
                valores = restante > 0 ? [.. Dividir(restante, abertas.Count)] : throw Invalido("Valor");
            }

            var primeira = abertas[0];
            var mudouFrequencia = frequencia is not null
                && (frequencia != (primeira.Parcela!.Frequencia ?? FrequenciaDeAcerto.Mensal) || dias != primeira.Parcela.IntervaloDias);
            var remarcar = mudouFrequencia || novo.Data != primeira.Conteudo.Data;
            return abertas.Select((a, i) => (a.Id, Conteudo: novo with
            {
                Valor = valores[i],
                Data = remarcar
                    ? FrequenciaDeAcerto.Vencimento(novo.Data, a.Parcela!.Numero - primeira.Parcela!.Numero, frequencia ?? a.Parcela.Frequencia, frequencia is null ? a.Parcela.IntervaloDias : dias)
                    : a.Conteudo.Data,
            })).ToDictionary(x => x.Id, x => x.Conteudo);
        }, relogio.GetUtcNow(), ct, frequencia, dias);
    }

    public Task ExcluirParcelamentoAsync(Guid parcelamentoId, CancellationToken ct) =>
        acertos.ExcluirParcelasAbertasAsync(atorAtual.ExigirPessoaId(), parcelamentoId, relogio.GetUtcNow(), ct);

    public Task EditarAsync(Guid id, DadosDoAcerto dados, CancellationToken ct) =>
        acertos.EditarAsync(atorAtual.ExigirPessoaId(), id, Validar(dados), relogio.GetUtcNow(), ct);

    public Task BaixarAsync(Guid id, CancellationToken ct) => acertos.BaixarAsync(atorAtual.ExigirPessoaId(), id, relogio.GetUtcNow(), ct);

    public Task ExcluirAsync(Guid id, CancellationToken ct) => acertos.ExcluirAsync(atorAtual.ExigirPessoaId(), id, relogio.GetUtcNow(), ct);

    private static ConteudoDoAcerto Validar(DadosDoAcerto d)
    {
        if (!TipoDeAcerto.Existe(d.Tipo))
        {
            throw Invalido("Tipo");
        }

        var nome = Texto(d.Nome, TamanhoDoNome, "Nome");
        var descricao = Texto(d.Descricao, TamanhoDaDescricao, "Descricao");
        if (d.Data is not { } data || data.Year is < 2000 or > 2100)
        {
            throw Invalido("Data");
        }

        if (!CategoriaDePagamento.Existe(d.Categoria))
        {
            throw Invalido("Categoria");
        }

        var valor = Dinheiro(d.Valor);

        // A chave PIX é texto livre: só os espaços das pontas saem.
        var pix = d.ChavePix?.Trim();
        if (pix is { Length: > TamanhoDaChavePix })
        {
            throw Invalido("ChavePix");
        }

        // Na descrição só a primeira palavra é ajustada; o restante fica como foi digitado.
        var espaco = descricao.IndexOf(' ');
        var primeira = espaco < 0 ? descricao : descricao[..espaco];
        descricao = Nomes.Capitalizar(primeira) + descricao[primeira.Length..];

        return new ConteudoDoAcerto(d.Tipo!, Nomes.Capitalizar(nome), descricao, data, d.Categoria!, valor, string.IsNullOrEmpty(pix) ? null : pix);
    }

    private static decimal Dinheiro(string? texto) =>
        decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor)
        && valor > 0 && valor <= ValorMaximo && decimal.Round(valor, 2) == valor
            ? valor
            : throw Invalido("Valor");

    private static string Texto(string? texto, int maximo, string campo)
    {
        var limpo = texto?.Trim();
        return string.IsNullOrEmpty(limpo) || limpo.Length > maximo ? throw Invalido(campo) : limpo;
    }

    private static EntradaInvalidaException Invalido(string campo) => new(campo, "Campo inválido.", new FormatException());
}
