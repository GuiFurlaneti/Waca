using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Pagamentos;
using Waca.Application.Tests.Vaquinhas;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Participacoes;
using Waca.Domain.Vaquinhas;
using Xunit;

namespace Waca.Application.Tests.Pagamentos;

/// <summary>Repositório financeiro em memória: a mutação roda sobre uma cópia e só vale se não lançar (como a transação real).</summary>
internal sealed class RepositorioFinanceiroFalso : IRepositorioFinanceiro, IRepositorioDeRegistros
{
    public List<(Participacao Participacao, string Nome)> Itens { get; } = [];

    public Exception? Falha { get; set; }

    public Task<ParticipacaoFinanceira?> ObterDaPessoaAsync(Guid vaquinhaId, Guid pessoaId, CancellationToken cancellationToken) =>
        Task.FromResult(Itens.Where(i => i.Participacao.VaquinhaId == vaquinhaId && i.Participacao.ParticipanteId == pessoaId)
            .Select(i => new ParticipacaoFinanceira(i.Participacao, i.Nome)).FirstOrDefault());

    public Task<ParticipacaoFinanceira?> ObterPorPagamentoAsync(Guid vaquinhaId, Guid pagamentoId, CancellationToken cancellationToken) =>
        Task.FromResult(Itens.Where(i => i.Participacao.VaquinhaId == vaquinhaId && i.Participacao.Pagamentos.Any(p => p.Id == pagamentoId))
            .Select(i => new ParticipacaoFinanceira(i.Participacao, i.Nome)).FirstOrDefault());

    public Task<IReadOnlyList<ParticipacaoFinanceira>> ListarPorVaquinhaAsync(Guid vaquinhaId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ParticipacaoFinanceira>>([.. Itens.Where(i => i.Participacao.VaquinhaId == vaquinhaId).Select(i => new ParticipacaoFinanceira(i.Participacao, i.Nome))]);

    public Task ModificarAsync(Guid participacaoId, Action<Participacao> mutacao, CancellationToken cancellationToken)
    {
        if (Falha is { } falha)
        {
            throw falha;
        }

        var indice = Itens.FindIndex(i => i.Participacao.Id == participacaoId);
        var atual = Itens[indice].Participacao;
        var copia = Participacao.Reconstituir(
            atual.Id,
            atual.VaquinhaId,
            atual.ParticipanteId,
            atual.Cota,
            atual.Pagamentos.Select(p => new EstadoPagamento(p.Id, p.Valor, p.Status, p.DeclaradoPor, p.DeclaradoEm, p.DecididoPor, p.DecididoEm, p.Justificativa)),
            atual.AlteracoesCota.Select(a => new EstadoAlteracaoCota(a.Id, a.ValorAnterior, a.NovoValor, a.AlteradoPor, a.AlteradoEm)));

        mutacao(copia);
        Itens[indice] = (copia, Itens[indice].Nome);
        return Task.CompletedTask;
    }


    /// <summary>Lançamentos com os metadados; a regra da cota é a do domínio, como no repositório real.</summary>
    public List<RegistroDePagamento> Registros { get; } = [];

    public async Task<Waca.Application.Grupos.Pagina<RegistroDePagamento>> PaginarRegistrosAsync(Guid vaquinhaId, Guid? participanteId, string? busca, string? categoria, Waca.Application.Grupos.Paginacao paginacao, CancellationToken cancellationToken)
    {
        var todos = (await ListarRegistrosAsync(vaquinhaId, cancellationToken)).Where(r => participanteId is null || r.ParticipanteId == participanteId).ToArray();
        return new([.. todos.Skip(paginacao.Pular).Take(paginacao.Tamanho)], paginacao.Pagina, paginacao.Tamanho, todos.Length);
    }

    public Task<IReadOnlyList<RegistroDePagamento>> ListarRegistrosAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var ids = Itens.Where(i => i.Participacao.VaquinhaId == vaquinhaId).Select(i => i.Participacao.Id).ToHashSet();
        return Task.FromResult<IReadOnlyList<RegistroDePagamento>>([.. Registros.Where(r => ids.Contains(r.ParticipacaoId))]);
    }

    public async Task LancarAsync(NovoRegistro novo, CancellationToken cancellationToken)
    {
        var (atual, nome) = Itens.Single(i => i.Participacao.Id == novo.ParticipacaoId);
        var ativos = atual.Pagamentos.Where(p => p.Id != novo.SubstituiId);
        var copia = Copiar(atual, ativos);
        try
        {
            copia.RegistrarPagamento(novo.Id, novo.Valor, novo.Autor, novo.Agora);
        }
        catch (InvalidOperationException)
        {
            throw new ValorExcedeDisponivelException();
        }

        if (novo.SubstituiId is { } antigo)
        {
            await ExcluirAsync(novo.ParticipacaoId, antigo, novo.Autor, novo.Agora, cancellationToken);
            copia = Copiar(atual, ativos);
            copia.RegistrarPagamento(novo.Id, novo.Valor, novo.Autor, novo.Agora);
        }

        Itens[Itens.FindIndex(i => i.Participacao.Id == atual.Id)] = (copia, nome);
        Registros.Add(new RegistroDePagamento(novo.Id, novo.ParticipacaoId, atual.ParticipanteId, nome, novo.Valor.Valor, novo.Titulo, novo.Data,
            novo.Categoria ?? "outros", novo.Autor, novo.Agora, null, null, novo.SubstituiId, false));
    }

    public Task ExcluirAsync(Guid participacaoId, Guid pagamentoId, Guid autor, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        var indice = Registros.FindIndex(r => r.Id == pagamentoId && r.ExcluidoEm is null);
        if (indice < 0)
        {
            throw new PagamentoNaoEncontradoException();
        }

        Registros[indice] = Registros[indice] with { ExcluidoEm = agora, ExcluidoPor = autor };
        var i = Itens.FindIndex(x => x.Participacao.Id == participacaoId);
        var atual = Itens[i].Participacao;
        Itens[i] = (Copiar(atual, atual.Pagamentos.Where(p => p.Id != pagamentoId)), Itens[i].Nome);
        return Task.CompletedTask;
    }

    private static Participacao Copiar(Participacao atual, IEnumerable<Pagamento> pagamentos) => Participacao.Reconstituir(
        atual.Id,
        atual.VaquinhaId,
        atual.ParticipanteId,
        atual.Cota,
        pagamentos.Select(p => new EstadoPagamento(p.Id, p.Valor, p.Status, p.DeclaradoPor, p.DeclaradoEm, p.DecididoPor, p.DecididoEm, p.Justificativa)).ToList(),
        atual.AlteracoesCota.Select(a => new EstadoAlteracaoCota(a.Id, a.ValorAnterior, a.NovoValor, a.AlteradoPor, a.AlteradoEm)).ToList());
}

public class RegistrosDePagamentoTests
{
    private static readonly Guid Ana = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c01");
    private static readonly Guid Davi = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c03");
    private static readonly Guid Eva = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c04");
    private static readonly Guid Fora = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c05");
    private static readonly Guid Id = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b3001");
    private static readonly DateTimeOffset Agora = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private sealed class Gerador : IGeradorDeIdentificadores
    {
        public Guid NovoId() => Guid.NewGuid();
    }

    private sealed class Cenario
    {
        public RepositorioFalso Vaquinhas { get; } = new();

        public RepositorioFinanceiroFalso Financeiro { get; } = new();

        public Cenario(bool somenteCriador)
        {
            Vaquinhas.Gravadas.Add(new Vaquinha(Id, "Viagem", Ana, Agora, somenteCriador));
            Financeiro.Itens.Add((new Participacao(Guid.NewGuid(), Id, Davi, ValorMonetario.Criar(100m)), "Davi"));
            Financeiro.Itens.Add((new Participacao(Guid.NewGuid(), Id, Eva, ValorMonetario.Criar(50m)), "Eva"));
        }

        public RegistrosDePagamento Como(Guid pessoa) =>
            new(new AtorFixo(pessoa), Vaquinhas, Financeiro, Financeiro, new Gerador(), new RelogioFixo(Agora));

        public Guid ParticipacaoDe(Guid pessoa) => Financeiro.Itens.Single(i => i.Participacao.ParticipanteId == pessoa).Participacao.Id;

        public decimal PagoDe(Guid pessoa) => Financeiro.Itens.Single(i => i.Participacao.ParticipanteId == pessoa).Participacao.Confirmado.Valor;
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DadosDoRegistro Dados(string valor = "40", Guid? participacao = null, string? titulo = "Pizza", string? categoria = "alimento", DateOnly? data = null) =>
        new(participacao, valor, titulo, data ?? new DateOnly(2026, 12, 1), categoria);

    [Fact]
    public async Task Lancamento_conta_na_hora_com_autor_e_instante_do_servidor()
    {
        var c = new Cenario(somenteCriador: false);

        await c.Como(Davi).RegistrarAsync(Id, Dados(), null, Ct);
        var visao = await c.Como(Davi).ListarAsync(Id, Ct);

        Assert.Equal(40m, c.PagoDe(Davi));
        var item = Assert.Single(visao.Itens).Registro;
        Assert.Equal((Davi, Agora, new DateOnly(2026, 12, 1), "alimento"), (item.RegistradoPor, item.RegistradoEm, item.Data, item.Categoria));
        Assert.Equal(60m, Assert.Single(visao.PodeRegistrarPara).Disponivel);
    }

    [Fact]
    public async Task Todos_registram_so_o_proprio_e_veem_so_o_proprio()
    {
        var c = new Cenario(somenteCriador: false);
        await c.Como(Davi).RegistrarAsync(Id, Dados(), null, Ct);

        await Assert.ThrowsAsync<SemPermissaoException>(() => c.Como(Eva).RegistrarAsync(Id, Dados(participacao: c.ParticipacaoDe(Davi)), null, Ct));
        Assert.Empty((await c.Como(Eva).ListarAsync(Id, Ct)).Itens);
        var idDeDavi = c.Financeiro.Registros[0].Id;
        await Assert.ThrowsAsync<PagamentoNaoEncontradoException>(() => c.Como(Eva).ExcluirAsync(Id, idDeDavi, Ct));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => c.Como(Fora).ListarAsync(Id, Ct));
    }

    [Fact]
    public async Task Criador_registra_por_qualquer_participante_mesmo_quando_todos_registram()
    {
        var c = new Cenario(somenteCriador: false);

        Assert.Equal(2, (await c.Como(Ana).ListarAsync(Id, Ct)).PodeRegistrarPara.Count);
        await c.Como(Ana).RegistrarAsync(Id, Dados(participacao: c.ParticipacaoDe(Eva)), null, Ct);

        Assert.Equal(40m, c.PagoDe(Eva));
    }

    [Fact]
    public async Task Somente_criador_lanca_corrige_e_exclui()
    {
        var c = new Cenario(somenteCriador: true);

        await Assert.ThrowsAsync<SemPermissaoException>(() => c.Como(Davi).RegistrarAsync(Id, Dados(), null, Ct));
        await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.Como(Ana).RegistrarAsync(Id, Dados(), null, Ct));
        await c.Como(Ana).RegistrarAsync(Id, Dados(participacao: c.ParticipacaoDe(Davi)), null, Ct);
        var id = c.Financeiro.Registros[0].Id;
        await Assert.ThrowsAsync<SemPermissaoException>(() => c.Como(Davi).ExcluirAsync(Id, id, Ct));
        await c.Como(Ana).ExcluirAsync(Id, id, Ct);

        Assert.Equal(0m, c.PagoDe(Davi));
        Assert.Equal((Ana, Agora), (c.Financeiro.Registros[0].ExcluidoPor!.Value, c.Financeiro.Registros[0].ExcluidoEm!.Value));
    }

    [Fact]
    public async Task Autor_e_criador_corrigem_sem_sobrescrever()
    {
        var c = new Cenario(somenteCriador: false);
        await c.Como(Davi).RegistrarAsync(Id, Dados("100"), null, Ct);

        await c.Como(Davi).CorrigirAsync(Id, c.Financeiro.Registros[0].Id, Dados("70"), Ct);
        await c.Como(Ana).CorrigirAsync(Id, c.Financeiro.Registros[1].Id, Dados("80"), Ct);

        Assert.Equal(80m, c.PagoDe(Davi));
        Assert.Equal(3, c.Financeiro.Registros.Count);
        Assert.Equal(2, c.Financeiro.Registros.Count(r => r.ExcluidoEm is not null));
    }

    [Theory]
    [InlineData("0", "Pizza", "alimento", 1, "Valor")]
    [InlineData("10", " ", "alimento", 1, "Titulo")]
    [InlineData("10", "Pizza", "inexistente", 1, "Categoria")]
    [InlineData("10", "Pizza", "alimento", 3, "Data")]
    public async Task Entrada_invalida_nao_grava(string valor, string titulo, string categoria, int dia, string campo)
    {
        var c = new Cenario(somenteCriador: false);

        var erro = await Assert.ThrowsAsync<EntradaInvalidaException>(() =>
            c.Como(Davi).RegistrarAsync(Id, Dados(valor, titulo: titulo, categoria: categoria, data: new DateOnly(2026, 12, dia)), null, Ct));

        Assert.Equal(campo, erro.Campo);
        Assert.Empty(c.Financeiro.Registros);
    }

    [Fact]
    public async Task Nao_passa_da_cota()
    {
        var c = new Cenario(somenteCriador: false);

        await Assert.ThrowsAsync<ValorExcedeDisponivelException>(() => c.Como(Davi).RegistrarAsync(Id, Dados("100.01"), null, Ct));
        Assert.Equal(0m, c.PagoDe(Davi));
    }
}
