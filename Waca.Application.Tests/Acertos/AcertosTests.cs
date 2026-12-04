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

    public Task<Guid> CriarAsync(Guid donoId, Guid id, ConteudoDoAcerto conteudo, string? chave, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Criados.Add((donoId, conteudo));
        return Task.FromResult(id);
    }

    public Task<TotaisDeAcertos> TotaisAsync(Guid donoId, CancellationToken cancellationToken) => Task.FromResult(Totais);

    public Task<Acerto?> ObterAsync(Guid donoId, Guid id, CancellationToken cancellationToken) => Task.FromResult<Acerto?>(null);

    public Task<Pagina<Acerto>> ListarAsync(Guid donoId, string filtro, Paginacao paginacao, CancellationToken cancellationToken) =>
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

    [Fact]
    public async Task Grava_para_o_ator_com_capitalizacao_e_chave_pix_como_digitada()
    {
        var repositorio = new RepositorioDeAcertosFalso();

        await Casos(repositorio).CriarAsync(Dados(), null, TestContext.Current.CancellationToken);

        var (dono, c) = Assert.Single(repositorio.Criados);
        Assert.Equal((Eu, "João McDonald", "Empréstimo do iPhone", "Chave@Exemplo.com", 150m), (dono, c.Nome, c.Descricao, c.ChavePix, c.Valor));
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
