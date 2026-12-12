using Waca.Infrastructure.Identidade;
using Xunit;

namespace Waca.Infrastructure.Tests.Identidade;

public class PoliticaDeSenhaTests
{
    [Theory]
    [InlineData("Montanha-Azul-7")]
    [InlineData("Ab#cdefg")]
    [InlineData("Café com pão & leite")]
    [InlineData("ÁRVORE*verde")]
    public void Aceita_senhas_com_maiuscula_e_caractere_especial(string senha) => Assert.Null(PoliticaDeSenha.Recusa(senha));

    [Theory]
    [InlineData(null, PoliticaDeSenha.Tamanho)]
    [InlineData("Ab#cdef", PoliticaDeSenha.Tamanho)]
    [InlineData("        ", PoliticaDeSenha.Tamanho)]
    [InlineData("sem-maiuscula", PoliticaDeSenha.Maiuscula)]
    [InlineData("SemEspecial1", PoliticaDeSenha.Especial)]
    [InlineData("Com Espaco Apenas", PoliticaDeSenha.Especial)]
    [InlineData("Senha@123", PoliticaDeSenha.Comum)]
    [InlineData("P@ssw0rd!", PoliticaDeSenha.Comum)]
    [InlineData("Brasil2026!", PoliticaDeSenha.Comum)]
    [InlineData("AAAAAAA!", PoliticaDeSenha.Comum)]
    public void Recusa_com_o_requisito_que_faltou(string? senha, string requisito) => Assert.Equal(requisito, PoliticaDeSenha.Recusa(senha));

    [Fact]
    public void Aceita_ate_128_caracteres_sem_truncar_e_recusa_acima()
    {
        Assert.Null(PoliticaDeSenha.Recusa("A!" + new string('x', 126)));
        Assert.Equal(PoliticaDeSenha.Tamanho, PoliticaDeSenha.Recusa("A!" + new string('x', 127)));
    }

    [Fact]
    public void Recusa_senha_com_cpf_ou_inicio_do_email()
    {
        Assert.Equal(PoliticaDeSenha.DadosPessoais, PoliticaDeSenha.Recusa("Doc#52998224725", cpf: "52998224725"));
        Assert.Equal(PoliticaDeSenha.DadosPessoais, PoliticaDeSenha.Recusa("Joana.Silva#1", email: "joana.silva@exemplo.com"));
        Assert.Null(PoliticaDeSenha.Recusa("Montanha-Azul-7", cpf: "52998224725", email: "ana@exemplo.com"));
    }

    [Fact]
    public void Senhas_ja_gravadas_continuam_conferindo_independentemente_da_politica()
    {
        var antiga = HashDeSenha.Gerar("senhafraca");
        Assert.True(HashDeSenha.Confere("senhafraca", antiga));
        Assert.False(ContasPorCpf.SenhaAceitavel("senhafraca", string.Empty));
    }
}
