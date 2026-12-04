using Waca.Domain.Perfis;
using Xunit;

namespace Waca.Domain.Tests.Perfis;

// Todos os documentos abaixo são fictícios, gerados só para satisfazer os dígitos verificadores.
public class DadosPessoaisTests
{
    [Theory]
    [InlineData("529.982.247-25", "52998224725")]
    [InlineData("52998224725", "52998224725")]
    [InlineData("529.982.247-24", null)]
    [InlineData("111.111.111-11", null)]
    [InlineData("5299822472", null)]
    [InlineData("529a982247-25", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Cpf(string? entrada, string? esperado) => Assert.Equal(esperado, DadosPessoais.NormalizarCpf(entrada));

    [Theory]
    [InlineData("11.222.333/0001-81", "11222333000181")]
    [InlineData("11222333000180", null)]
    [InlineData("00000000000000", null)]
    public void Cnpj(string entrada, string? esperado) => Assert.Equal(esperado, DadosPessoais.NormalizarCnpj(entrada));

    [Theory]
    [InlineData("(11) 91234-5678", "+5511912345678")]
    [InlineData("+55 11 91234-5678", "+5511912345678")]
    [InlineData("1132345678", "+551132345678")]
    [InlineData("11812345678", null)]
    [InlineData("0112345678", null)]
    [InlineData("12345", null)]
    [InlineData("11 9123x-5678", null)]
    public void Telefone(string entrada, string? esperado) => Assert.Equal(esperado, DadosPessoais.NormalizarTelefone(entrada));

    [Theory]
    [InlineData("  Ana   Souza ", "Ana Souza")]
    [InlineData("A", null)]
    [InlineData("   ", null)]
    public void Nome(string entrada, string? esperado) => Assert.Equal(esperado, DadosPessoais.NormalizarNome(entrada));

    [Theory]
    [InlineData(TipoDeChavePix.Email, " Ana@Exemplo.com ", "ana@exemplo.com")]
    [InlineData(TipoDeChavePix.Email, "ana", null)]
    [InlineData(TipoDeChavePix.Cpf, "529.982.247-25", "52998224725")]
    [InlineData(TipoDeChavePix.Telefone, "11912345678", "+5511912345678")]
    [InlineData(TipoDeChavePix.Aleatoria, "123E4567-E89B-12D3-A456-426614174000", "123e4567-e89b-12d3-a456-426614174000")]
    [InlineData(TipoDeChavePix.Aleatoria, "123e4567", null)]
    [InlineData((TipoDeChavePix)99, "x", null)]
    public void ChavePix(TipoDeChavePix tipo, string entrada, string? esperado) =>
        Assert.Equal(esperado, DadosPessoais.NormalizarChavePix(tipo, entrada));

    [Fact]
    public void Cpf_mascarado_esconde_o_inicio_e_os_digitos_verificadores() =>
        Assert.Equal("***.982.247-**", DadosPessoais.MascararCpf("52998224725"));
}
