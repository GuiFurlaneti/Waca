using Waca.Domain.Convites;
using Waca.Domain.ObjetosDeValor;
using Xunit;

namespace Waca.Domain.Tests.Convites;

public class ConviteTests
{
    private static readonly Guid Id = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b0e01");
    private static readonly Guid Vaquinha = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b0e02");
    private static readonly DateTimeOffset Agora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Validade = TimeSpan.FromDays(7);

    private static Convite Valido(string nome = "Davi", string email = "davi@exemplo.com", decimal cota = 120m) =>
        Convite.Emitir(Id, Vaquinha, nome, email, ValorMonetario.Criar(cota), Agora, Validade);

    [Fact]
    public void Emissao_valida_normaliza_nome_e_email_e_nasce_pendente()
    {
        var convite = Valido("  Davi Souza ", "  Davi@Exemplo.COM ");

        Assert.Equal("Davi Souza", convite.Nome);
        Assert.Equal("davi@exemplo.com", convite.Email);
        Assert.Equal(120m, convite.Cota.Valor);
        Assert.Equal(Agora, convite.CriadoEm);
        Assert.Equal(Agora + Validade, convite.ExpiraEm);
        Assert.Null(convite.RevogadoEm);
        Assert.Equal(EstadoDoConvite.Pendente, convite.EstadoEm(Agora));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Nome_vazio_e_recusado(string nome) =>
        Assert.Equal("nome", Assert.Throws<ArgumentException>(() => Valido(nome: nome)).ParamName);

    [Fact]
    public void Nome_acima_do_limite_e_recusado() =>
        Assert.Equal("nome", Assert.Throws<ArgumentException>(() => Valido(nome: new string('a', Convite.TamanhoMaximoDoNome + 1))).ParamName);

    [Theory]
    [InlineData("")]
    [InlineData("sem-arroba")]
    [InlineData("a@b")]
    [InlineData("a b@c.com")]
    [InlineData("a@@c.com")]
    public void Email_invalido_e_recusado(string email) =>
        Assert.Equal("email", Assert.Throws<ArgumentException>(() => Valido(email: email)).ParamName);

    [Fact]
    public void Cota_zero_e_recusada() =>
        Assert.Equal("cota", Assert.Throws<ArgumentException>(() => Valido(cota: 0m)).ParamName);

    [Fact]
    public void Identificadores_vazios_e_validade_nao_positiva_sao_recusados()
    {
        var cota = ValorMonetario.Criar(10m);

        Assert.Throws<ArgumentException>(() => Convite.Emitir(Guid.Empty, Vaquinha, "A", "a@b.co", cota, Agora, Validade));
        Assert.Throws<ArgumentException>(() => Convite.Emitir(Id, Guid.Empty, "A", "a@b.co", cota, Agora, Validade));
        Assert.Throws<ArgumentOutOfRangeException>(() => Convite.Emitir(Id, Vaquinha, "A", "a@b.co", cota, Agora, TimeSpan.Zero));
    }

    [Fact]
    public void Expira_exatamente_no_fim_da_validade()
    {
        var convite = Valido();

        Assert.Equal(EstadoDoConvite.Pendente, convite.EstadoEm(Agora + Validade - TimeSpan.FromTicks(1)));
        Assert.Equal(EstadoDoConvite.Expirado, convite.EstadoEm(Agora + Validade));
    }

    [Fact]
    public void Revogar_gera_convite_revogado_e_nao_altera_o_original()
    {
        var convite = Valido();
        var revogado = convite.Revogar(Agora.AddHours(1));

        Assert.Equal(EstadoDoConvite.Revogado, revogado.EstadoEm(Agora.AddHours(2)));
        Assert.Equal(Agora.AddHours(1), revogado.RevogadoEm);
        Assert.Null(convite.RevogadoEm);
        Assert.Equal(EstadoDoConvite.Revogado, revogado.EstadoEm(Agora + Validade + Validade));
    }

    [Fact]
    public void Revogar_duas_vezes_e_recusado() =>
        Assert.Throws<InvalidOperationException>(() => Valido().Revogar(Agora.AddHours(1)).Revogar(Agora.AddHours(2)));

    [Fact]
    public void Reconstituir_valida_a_validade_e_a_revogacao()
    {
        var cota = ValorMonetario.Criar(10m);

        Assert.Throws<ArgumentException>(() => Convite.Reconstituir(Id, Vaquinha, "A", "a@b.co", cota, Agora, Agora, null));
        Assert.Throws<ArgumentException>(() => Convite.Reconstituir(Id, Vaquinha, "A", "a@b.co", cota, Agora, Agora + Validade, Agora.AddSeconds(-1)));
        var ok = Convite.Reconstituir(Id, Vaquinha, "A", "a@b.co", cota, Agora, Agora + Validade, Agora.AddHours(1));
        Assert.Equal(EstadoDoConvite.Revogado, ok.EstadoEm(Agora));
    }

    [Theory]
    [InlineData(" A@B.CO ", "a@b.co")]
    [InlineData("invalido", null)]
    [InlineData(null, null)]
    public void NormalizarEmail_funciona(string? entrada, string? esperado) =>
        Assert.Equal(esperado, Convite.NormalizarEmail(entrada));
}

public class ConviteAceiteTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static Convite Pendente() =>
        Convite.Emitir(Guid.NewGuid(), Guid.NewGuid(), "Davi", "davi@exemplo.com", ValorMonetario.Criar(120m), Agora, TimeSpan.FromDays(7));

    [Fact]
    public void Aceitar_gera_convite_aceito_e_nao_altera_o_original()
    {
        var convite = Pendente();
        var aceito = convite.Aceitar(Agora.AddHours(1));

        Assert.Equal(EstadoDoConvite.Aceito, aceito.EstadoEm(Agora.AddHours(2)));
        Assert.Equal(Agora.AddHours(1), aceito.AceitoEm);
        Assert.Equal(EstadoDoConvite.Pendente, convite.EstadoEm(Agora.AddHours(2)));
        Assert.Equal(EstadoDoConvite.Aceito, aceito.EstadoEm(Agora.AddDays(30)));
    }

    [Fact]
    public void Recusar_gera_convite_recusado()
    {
        var recusado = Pendente().Recusar(Agora.AddHours(1));

        Assert.Equal(EstadoDoConvite.Recusado, recusado.EstadoEm(Agora.AddHours(2)));
        Assert.Equal(Agora.AddHours(1), recusado.RecusadoEm);
    }

    [Fact]
    public void Convite_expirado_nao_pode_ser_aceito_nem_recusado()
    {
        var convite = Pendente();
        var depois = Agora.AddDays(8);

        Assert.Throws<InvalidOperationException>(() => convite.Aceitar(depois));
        Assert.Throws<InvalidOperationException>(() => convite.Recusar(depois));
    }

    [Fact]
    public void Estado_final_e_definitivo()
    {
        var aceito = Pendente().Aceitar(Agora.AddHours(1));
        var recusado = Pendente().Recusar(Agora.AddHours(1));
        var revogado = Pendente().Revogar(Agora.AddHours(1));

        foreach (var convite in new[] { aceito, recusado, revogado })
        {
            Assert.Throws<InvalidOperationException>(() => convite.Aceitar(Agora.AddHours(2)));
            Assert.Throws<InvalidOperationException>(() => convite.Recusar(Agora.AddHours(2)));
            Assert.Throws<InvalidOperationException>(() => convite.Revogar(Agora.AddHours(2)));
        }
    }

    [Fact]
    public void Reconstituir_recusa_mais_de_um_estado_final()
    {
        var cota = ValorMonetario.Criar(10m);
        var id = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => Convite.Reconstituir(id, id, "A", "a@b.co", cota, Agora, Agora.AddDays(7), Agora.AddHours(1), Agora.AddHours(1)));
        Assert.Throws<ArgumentException>(() => Convite.Reconstituir(id, id, "A", "a@b.co", cota, Agora, Agora.AddDays(7), null, Agora.AddHours(1), Agora.AddHours(1)));
        Assert.Throws<ArgumentException>(() => Convite.Reconstituir(id, id, "A", "a@b.co", cota, Agora, Agora.AddDays(7), null, Agora.AddHours(-1), null));
    }
}
