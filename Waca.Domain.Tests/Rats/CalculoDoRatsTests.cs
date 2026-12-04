using Waca.Domain.Rats;
using Xunit;

namespace Waca.Domain.Tests.Rats;

public class CalculoDoRatsTests
{
    private static readonly Guid Joao = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Pedro = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid Lucas = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly Guid Rafael = Guid.Parse("00000000-0000-0000-0000-000000000004");
    private static readonly Guid[] Todos = [Joao, Pedro, Lucas, Rafael];

    private static void Aplicar(Dictionary<Guid, decimal> saldos, IEnumerable<Variacao> variacoes)
    {
        foreach (var v in variacoes)
        {
            saldos[v.PessoaId] = saldos.GetValueOrDefault(v.PessoaId) + v.Valor;
        }
    }

    [Fact]
    public void Exemplo_da_pizza_e_do_sorvete()
    {
        var saldos = new Dictionary<Guid, decimal>();

        Aplicar(saldos, CalculoDoRats.DaDespesa(Joao, CalculoDoRats.Dividir(100m, Todos)));
        Assert.Equal([75m, -25m, -25m, -25m], Todos.Select(p => saldos[p]));

        Aplicar(saldos, CalculoDoRats.DaDespesa(Pedro, CalculoDoRats.Dividir(60m, Todos)));
        Assert.Equal([60m, 20m, -40m, -40m], Todos.Select(p => saldos[p]));
        Assert.Equal(0m, saldos.Values.Sum());
    }

    [Theory]
    [InlineData("100.00", 3, "33.34|33.33|33.33")]
    [InlineData("0.01", 3, "0.01|0.00|0.00")]
    [InlineData("10.00", 4, "2.50|2.50|2.50|2.50")]
    [InlineData("0.05", 4, "0.02|0.01|0.01|0.01")]
    public void Resto_vai_um_centavo_por_pessoa_na_ordem(string total, int pessoas, string esperado)
    {
        var parcelas = CalculoDoRats.Dividir(decimal.Parse(total, System.Globalization.CultureInfo.InvariantCulture), [.. Todos.Take(pessoas)]);

        Assert.Equal(esperado, string.Join("|", parcelas.Select(p => p.Valor.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))));
    }

    [Fact]
    public void Soma_das_variacoes_e_sempre_zero_para_muitos_valores_e_grupos()
    {
        for (var centavos = 1; centavos <= 500; centavos++)
        {
            for (var n = 1; n <= 4; n++)
            {
                var parcelas = CalculoDoRats.Dividir(centavos / 100m, [.. Todos.Take(n)]);
                Assert.Equal(centavos / 100m, parcelas.Sum(p => p.Valor));
                Assert.Equal(0m, CalculoDoRats.DaDespesa(Rafael, parcelas).Sum(v => v.Valor));
            }
        }
    }

    [Fact]
    public void Quem_nao_participa_da_despesa_nao_muda()
    {
        var variacoes = CalculoDoRats.DaDespesa(Joao, CalculoDoRats.Dividir(30m, [Pedro, Lucas]));

        Assert.DoesNotContain(variacoes, v => v.PessoaId == Rafael);
        Assert.Equal(30m, variacoes.Single(v => v.PessoaId == Joao).Valor);
    }

    [Fact]
    public void Despesa_so_para_si_nao_gera_variacao() =>
        Assert.Empty(CalculoDoRats.DaDespesa(Joao, CalculoDoRats.Dividir(10m, [Joao])));

    [Fact]
    public void Acerto_reduz_a_divida_ajuste_aumenta_e_estorno_desfaz()
    {
        Assert.Equal([40m, -40m], CalculoDoRats.DoAcerto(Lucas, Joao, 40m).Select(v => v.Valor));
        Assert.Equal([-5m, 5m], CalculoDoRats.DoAjuste(Lucas, Joao, 5m).Select(v => v.Valor));
        Assert.Equal([5m, -5m], CalculoDoRats.Estornar(CalculoDoRats.DoAjuste(Lucas, Joao, 5m)).Select(v => v.Valor));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1.001)]
    [InlineData(1000000.01)]
    public void Valor_invalido_e_recusado(double valor) =>
        Assert.Throws<ArgumentException>(() => CalculoDoRats.Dividir((decimal)valor, Todos));

    [Fact]
    public void Pessoas_invalidas_sao_recusadas()
    {
        Assert.Throws<ArgumentException>(() => CalculoDoRats.Dividir(1m, []));
        Assert.Throws<ArgumentException>(() => CalculoDoRats.Dividir(1m, [Joao, Joao]));
        Assert.Throws<ArgumentException>(() => CalculoDoRats.DoAcerto(Joao, Joao, 1m));
    }

    [Fact]
    public void Acertos_sugeridos_zeram_os_saldos()
    {
        var saldos = new Dictionary<Guid, decimal> { [Joao] = 60m, [Pedro] = 20m, [Lucas] = -40m, [Rafael] = -40m };

        foreach (var t in CalculoDoRats.SugerirAcertos(saldos))
        {
            Aplicar(saldos, CalculoDoRats.DoAcerto(t.De, t.Para, t.Valor));
        }

        Assert.All(saldos.Values, v => Assert.Equal(0m, v));
    }
}
