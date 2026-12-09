using Waca.Application.Acertos;
using Waca.Application.Comum;
using Waca.Application.Grupos;
using Waca.Application.Tests.Vaquinhas;
using Xunit;

namespace Waca.Application.Tests.Acertos;

/// <summary>Só o necessário às regras do caso de uso e do painel; a persistência real é testada pela API.</summary>
internal sealed class RepositorioDeAcertosFalso : IRepositorioDeAcertos
{
    public List<(Guid Dono, ConteudoDoAcerto Conteudo)> Criados { get; } = [];

    public TotaisDeAcertos Totais { get; set; } = new(0m, 0m);

    public List<Acerto> Vencimentos { get; } = [];

    public (DateOnly Ate, int Limite)? VencimentosPedidos { get; private set; }

    public Task<bool> TemAlgumAsync(Guid donoId, CancellationToken cancellationToken) => Task.FromResult(Criados.Count > 0 || Vencimentos.Count > 0);

    public Task<IReadOnlyList<Acerto>> VencimentosAsync(Guid donoId, DateOnly ate, int limite, CancellationToken cancellationToken)
    {
        VencimentosPedidos = (ate, limite);
        return Task.FromResult<IReadOnlyList<Acerto>>(Vencimentos);
    }

    public List<(Guid Id, ConteudoDoAcerto Conteudo)> Parcelas { get; } = [];

    /// <summary>A entrada recebida em cada criação.</summary>
    public List<decimal> Entradas { get; } = [];

    public Task<QuitacaoDesfazivel?> UltimaQuitacaoAsync(Guid donoId, Guid compromissoId, CancellationToken cancellationToken) => Task.FromResult<QuitacaoDesfazivel?>(null);

    public Task<QuitacaoDesfazivel> DesfazerUltimaQuitacaoAsync(Guid donoId, Guid compromissoId, DateTimeOffset operacao, DateTimeOffset agora, CancellationToken cancellationToken) =>
        throw new QuitacaoNaoDesfazivelException();

    public Task<Guid> CriarParcelasAsync(Guid donoId, Guid parcelamentoId, IReadOnlyList<(Guid Id, ConteudoDoAcerto Conteudo)> parcelas, string? chave,
        DateTimeOffset agora, CancellationToken cancellationToken, string frequencia = FrequenciaDeAcerto.Mensal, int? intervaloDias = null, decimal entrada = 0m)
    {
        Entradas.Add(entrada);
        Parcelas.AddRange(parcelas);
        return Task.FromResult(parcelas[0].Id);
    }

    public Task<IReadOnlyList<Acerto>> ListarParcelasAsync(Guid donoId, Guid parcelamentoId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Acerto>>([]);

    public Task EditarParcelasAsync(Guid donoId, Guid parcelamentoId, Func<IReadOnlyList<Acerto>, IReadOnlyDictionary<Guid, ConteudoDoAcerto>> planejar,
        DateTimeOffset agora, CancellationToken cancellationToken, string? frequencia = null, int? intervaloDias = null) => Task.CompletedTask;

    public Task QuitarParcelasAsync(Guid donoId, Guid parcelamentoId, DateTimeOffset agora, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task RegistrarEntradaAsync(Guid donoId, Guid parcelamentoId, decimal valor, DateOnly data, string? observacao, string? chave,
        DateTimeOffset agora, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task ExcluirParcelasAbertasAsync(Guid donoId, Guid parcelamentoId, DateTimeOffset agora, CancellationToken cancellationToken) => Task.CompletedTask;

    public List<decimal> Pagamentos { get; } = [];

    public Task RegistrarPagamentoAsync(Guid donoId, Guid id, Guid pagamentoId, decimal valor, DateOnly data, string? observacao, string? chave,
        DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Pagamentos.Add(valor);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<PagamentoDeAcerto>> ListarPagamentosAsync(Guid donoId, Guid id, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PagamentoDeAcerto>>([]);

    public Task CancelarPagamentoAsync(Guid donoId, Guid id, Guid pagamentoId, DateTimeOffset agora, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<Guid> CriarAsync(Guid donoId, Guid id, ConteudoDoAcerto conteudo, string? chave, DateTimeOffset agora, CancellationToken cancellationToken, decimal entrada = 0m)
    {
        Entradas.Add(entrada);
        Criados.Add((donoId, conteudo));
        return Task.FromResult(id);
    }

    public Task<TotaisDeAcertos> TotaisAsync(Guid donoId, CancellationToken cancellationToken) => Task.FromResult(Totais);

    public Task<Acerto?> ObterAsync(Guid donoId, Guid id, CancellationToken cancellationToken) => Task.FromResult<Acerto?>(null);

    public Task<Pagina<Acerto>> ListarAsync(Guid donoId, string filtro, Paginacao paginacao, CancellationToken cancellationToken, string? busca = null) =>
        Task.FromResult(new Pagina<Acerto>([], paginacao.Pagina, paginacao.Tamanho, 0));

    public Task EditarAsync(Guid donoId, Guid id, ConteudoDoAcerto conteudo, DateTimeOffset agora, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task BaixarAsync(Guid donoId, Guid id, DateTimeOffset agora, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task ExcluirAsync(Guid donoId, Guid id, DateTimeOffset agora, CancellationToken cancellationToken) => Task.CompletedTask;
}

public class AcertosTests
{
    private static readonly Guid Eu = Guid.Parse("00000000-0000-0000-0000-000000000001");

    private sealed class Gerador : IGeradorDeIdentificadores
    {
        public Guid NovoId() => Guid.NewGuid();
    }

    private static MeusAcertos Casos(RepositorioDeAcertosFalso repositorio) =>
        new(new AtorFixo(Eu), repositorio, new Gerador(), new RelogioFixo(new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero)));

    private static DadosDoAcerto Dados(string? tipo = "receber", string? nome = "joão McDonald", string? descricao = "empréstimo do iPhone", string? valor = "150.00", string? categoria = "outros", string? pix = "  Chave@Exemplo.com ") =>
        new(tipo, nome, descricao, new DateOnly(2026, 12, 1), categoria, valor, pix);

    [Theory]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("0", 0)]
    [InlineData("0.00", 0)]
    [InlineData("25.50", 25.50)]
    public async Task Entrada_inicial_e_opcional_e_chega_ao_repositorio(string? entrada, double esperada)
    {
        var repositorio = new RepositorioDeAcertosFalso();

        await Casos(repositorio).CriarAsync(Dados() with { Entrada = entrada }, null, TestContext.Current.CancellationToken);
        await Casos(repositorio).CriarAsync(Dados() with { Entrada = entrada, Parcelas = 3, Frequencia = FrequenciaDeAcerto.Mensal }, null, TestContext.Current.CancellationToken);

        Assert.Equal([(decimal)esperada, (decimal)esperada], repositorio.Entradas);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("10.555")]
    [InlineData("150.00")]
    [InlineData("200")]
    public async Task Entrada_negativa_invalida_ou_que_cobre_o_total_e_recusada(string entrada)
    {
        var repositorio = new RepositorioDeAcertosFalso();

        var erro = await Assert.ThrowsAsync<EntradaInvalidaException>(() => Casos(repositorio).CriarAsync(Dados() with { Entrada = entrada }, null, TestContext.Current.CancellationToken));

        Assert.Equal("Entrada", erro.Campo);
        Assert.Empty(repositorio.Criados);
    }

    [Fact]
    public async Task Grava_para_o_ator_com_capitalizacao_e_chave_pix_como_digitada()
    {
        var repositorio = new RepositorioDeAcertosFalso();

        await Casos(repositorio).CriarAsync(Dados(), null, TestContext.Current.CancellationToken);

        var (dono, c) = Assert.Single(repositorio.Criados);
        Assert.Equal((Eu, "João McDonald", "Empréstimo do iPhone", "Chave@Exemplo.com", 150m), (dono, c.Nome, c.Descricao, c.ChavePix, c.Valor));
    }

    [Fact]
    public async Task Parcelas_somam_o_total_e_mantem_o_dia_quando_o_mes_permite()
    {
        var repositorio = new RepositorioDeAcertosFalso();
        var dados = Dados(valor: "100.00") with { Data = new DateOnly(2027, 1, 31), Parcelas = 3 };

        await Casos(repositorio).CriarAsync(dados, null, TestContext.Current.CancellationToken);

        Assert.Equal([33.34m, 33.33m, 33.33m], repositorio.Parcelas.Select(p => p.Conteudo.Valor));
        Assert.Equal([new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 31)], repositorio.Parcelas.Select(p => p.Conteudo.Data));
    }

    [Theory]
    [InlineData(0, "10.00", "Parcelas")]
    [InlineData(121, "10.00", "Parcelas")]
    [InlineData(3, "0.02", "Valor")]
    public async Task Recusa_parcelamento_invalido(int quantidade, string valor, string campo)
    {
        var repositorio = new RepositorioDeAcertosFalso();

        var erro = await Assert.ThrowsAsync<EntradaInvalidaException>(() =>
            Casos(repositorio).CriarAsync(Dados(valor: valor) with { Parcelas = quantidade }, null, TestContext.Current.CancellationToken));

        Assert.Equal(campo, erro.Campo);
        Assert.Empty(repositorio.Parcelas);
    }

    [Theory]
    [InlineData("mensal", null, "2027-03-31")]
    [InlineData("bimestral", null, "2027-05-31")]
    [InlineData("trimestral", null, "2027-07-31")]
    [InlineData("semestral", null, "2028-01-31")]
    [InlineData("anual", null, "2029-01-31")]
    [InlineData("personalizado", 15, "2027-03-02")]
    public async Task Cada_frequencia_define_o_vencimento_das_parcelas(string frequencia, int? dias, string terceira)
    {
        var repositorio = new RepositorioDeAcertosFalso();
        var dados = Dados(valor: "100.00") with { Data = new DateOnly(2027, 1, 31), Parcelas = 3, Frequencia = frequencia, IntervaloDias = dias };

        await Casos(repositorio).CriarAsync(dados, null, TestContext.Current.CancellationToken);

        Assert.Equal(DateOnly.Parse(terceira, System.Globalization.CultureInfo.InvariantCulture), repositorio.Parcelas[2].Conteudo.Data);
        Assert.Equal(100m, repositorio.Parcelas.Sum(p => p.Conteudo.Valor));
    }

    [Theory]
    [InlineData("semanal", 3, null, "Frequencia")]
    [InlineData("avista", 3, null, "Parcelas")]
    [InlineData("anual", 1, null, "Parcelas")]
    [InlineData("personalizado", 3, null, "IntervaloDias")]
    [InlineData("personalizado", 3, 366, "IntervaloDias")]
    public async Task Recusa_frequencia_invalida(string frequencia, int quantidade, int? dias, string campo)
    {
        var repositorio = new RepositorioDeAcertosFalso();
        var dados = Dados() with { Parcelas = quantidade, Frequencia = frequencia, IntervaloDias = dias };

        var erro = await Assert.ThrowsAsync<EntradaInvalidaException>(() => Casos(repositorio).CriarAsync(dados, null, TestContext.Current.CancellationToken));

        Assert.Equal(campo, erro.Campo);
        Assert.Empty(repositorio.Parcelas);
        Assert.Empty(repositorio.Criados);
    }

    [Theory]
    [InlineData("0", "2026-12-01", "Valor")]
    [InlineData("-1", "2026-12-01", "Valor")]
    [InlineData("1.001", "2026-12-01", "Valor")]
    [InlineData("1.00", "2026-12-04", "Data")]
    public async Task Recusa_pagamento_invalido(string valor, string data, string campo)
    {
        var repositorio = new RepositorioDeAcertosFalso();
        var dados = new DadosDoPagamento(valor, DateOnly.Parse(data, System.Globalization.CultureInfo.InvariantCulture), null);

        var erro = await Assert.ThrowsAsync<EntradaInvalidaException>(() =>
            Casos(repositorio).RegistrarPagamentoAsync(Guid.NewGuid(), dados, null, TestContext.Current.CancellationToken));

        Assert.Equal(campo, erro.Campo);
        Assert.Empty(repositorio.Pagamentos);
    }

    [Theory]
    [InlineData("outro", "Ana", "x", "1.00", "outros", "Tipo")]
    [InlineData("pagar", " ", "x", "1.00", "outros", "Nome")]
    [InlineData("pagar", "Ana", "", "1.00", "outros", "Descricao")]
    [InlineData("pagar", "Ana", "x", "0", "outros", "Valor")]
    [InlineData("pagar", "Ana", "x", "-5", "outros", "Valor")]
    [InlineData("pagar", "Ana", "x", "1.001", "outros", "Valor")]
    [InlineData("pagar", "Ana", "x", "1.00", "nada", "Categoria")]
    public async Task Recusa_entrada_invalida(string tipo, string nome, string descricao, string valor, string categoria, string campo)
    {
        var repositorio = new RepositorioDeAcertosFalso();

        var erro = await Assert.ThrowsAsync<EntradaInvalidaException>(() =>
            Casos(repositorio).CriarAsync(Dados(tipo, nome, descricao, valor, categoria), null, TestContext.Current.CancellationToken));

        Assert.Equal(campo, erro.Campo);
        Assert.Empty(repositorio.Criados);
    }
}
