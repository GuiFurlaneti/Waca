using Waca.Application.Comum;
using Waca.Application.Perfis;
using Waca.Application.Tests.Vaquinhas;
using Waca.Domain.Perfis;
using Xunit;

namespace Waca.Application.Tests.Perfis;

internal sealed class RepositorioDePerfisFalso : IRepositorioPerfis
{
    public Dictionary<Guid, DadosDoPerfil> Dados { get; } = [];

    public Dictionary<Guid, Foto> Fotos { get; } = [];

    public List<(Guid Pessoa, ChavePixDoPerfil Chave)> Chaves { get; } = [];

    public Task<DadosDoPerfil> ObterAsync(Guid pessoaId, CancellationToken cancellationToken) =>
        Task.FromResult(Dados.GetValueOrDefault(pessoaId, DadosDoPerfil.Vazio) with { TipoDaFoto = Fotos.GetValueOrDefault(pessoaId)?.Tipo });

    public Task SalvarAsync(Guid pessoaId, DadosDoPerfil dados, CancellationToken cancellationToken)
    {
        Dados[pessoaId] = dados;
        return Task.CompletedTask;
    }

    public Task<Foto?> ObterFotoAsync(Guid pessoaId, CancellationToken cancellationToken) => Task.FromResult(Fotos.GetValueOrDefault(pessoaId));

    public List<string> Temas { get; } = [];

    public Task SalvarTemaAsync(Guid pessoaId, string tema, CancellationToken cancellationToken)
    {
        Temas.Add(tema);
        return Task.CompletedTask;
    }

    public List<string> PrimeirosAcessos { get; } = [];

    public Task SalvarPrimeiroAcessoAsync(Guid pessoaId, string estado, CancellationToken cancellationToken)
    {
        PrimeirosAcessos.Add(estado);
        return Task.CompletedTask;
    }

    public Task SalvarFotoAsync(Guid pessoaId, Foto? foto, CancellationToken cancellationToken)
    {
        if (foto is null)
        {
            Fotos.Remove(pessoaId);
        }
        else
        {
            Fotos[pessoaId] = foto;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ChavePixDoPerfil>> ListarChavesAsync(Guid pessoaId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ChavePixDoPerfil>>([.. Chaves.Where(c => c.Pessoa == pessoaId).Select(c => c.Chave)]);

    public Task<string?> AdicionarChaveAsync(Guid pessoaId, ChavePixDoPerfil chave, int maximo, CancellationToken cancellationToken)
    {
        var minhas = Chaves.Where(c => c.Pessoa == pessoaId).ToArray();
        if (minhas.Any(c => c.Chave.Tipo == chave.Tipo && c.Chave.Valor == chave.Valor))
        {
            return Task.FromResult<string?>("repetida");
        }

        if (minhas.Length >= maximo)
        {
            return Task.FromResult<string?>("limite");
        }

        Chaves.Add((pessoaId, chave));
        return Task.FromResult<string?>(null);
    }

    public Task RemoverChaveAsync(Guid pessoaId, Guid chaveId, CancellationToken cancellationToken)
    {
        Chaves.RemoveAll(c => c.Pessoa == pessoaId && c.Chave.Id == chaveId);
        return Task.CompletedTask;
    }
}

public class PerfisTests
{
    private static readonly Guid Ana = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c01");
    private static readonly Guid Bruno = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c02");
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private sealed class Gerador : IGeradorDeIdentificadores
    {
        public Guid NovoId() => Guid.NewGuid();
    }

    private static MeuPerfilCasosDeUso Caso(RepositorioDePerfisFalso repositorio, Guid? pessoa, string email = "ana@exemplo.com") =>
        new(new AtorFixo(pessoa, email), repositorio, new Gerador());

    [Fact]
    public async Task Perfil_novo_vem_so_com_o_email_da_sessao()
    {
        var perfil = await Caso(new(), Ana).ObterAsync(CancellationToken.None);

        Assert.Equal("ana@exemplo.com", perfil.Email);
        Assert.Null(perfil.Nome);
        Assert.Null(perfil.CpfMascarado);
        Assert.False(perfil.TemFoto);
        Assert.Empty(perfil.ChavesPix);
    }

    [Fact]
    public async Task Atualiza_normaliza_mascara_o_cpf_mantem_campos_nulos_e_apaga_campos_vazios()
    {
        var r = new RepositorioDePerfisFalso();
        var caso = Caso(r, Ana);

        var salvo = await caso.AtualizarAsync(new AlteracaoDoPerfil(" Ana  Souza ", "(11) 91234-5678", "529.982.247-25"), CancellationToken.None);
        Assert.Equal(("Ana Souza", "+5511912345678", "***.982.247-**"), (salvo.Nome, salvo.Telefone, salvo.CpfMascarado));

        var depois = await caso.AtualizarAsync(new AlteracaoDoPerfil(null, "", null), CancellationToken.None);
        Assert.Equal(("Ana Souza", (string?)null, "***.982.247-**"), (depois.Nome, depois.Telefone, depois.CpfMascarado));
    }

    [Theory]
    [InlineData("A", null, null, "Nome")]
    [InlineData(null, "123", null, "Telefone")]
    [InlineData(null, null, "111.111.111-11", "Cpf")]
    public async Task Campo_invalido_indica_o_campo_e_nada_e_gravado(string? nome, string? telefone, string? cpf, string campo)
    {
        var r = new RepositorioDePerfisFalso();

        var erro = await Assert.ThrowsAsync<EntradaInvalidaException>(
            () => Caso(r, Ana).AtualizarAsync(new AlteracaoDoPerfil(nome, telefone, cpf), CancellationToken.None));

        Assert.Equal(campo, erro.Campo);
        Assert.Empty(r.Dados);
    }

    [Fact]
    public async Task Chaves_pix_sao_validadas_sem_repeticao_e_com_limite()
    {
        var r = new RepositorioDePerfisFalso();
        var caso = Caso(r, Ana);

        await caso.AdicionarChaveAsync("email", "ana@exemplo.com", CancellationToken.None);
        Assert.Equal("repetida", (await Assert.ThrowsAsync<ChavePixRecusadaException>(
            () => caso.AdicionarChaveAsync("Email", "ANA@exemplo.com", CancellationToken.None))).Motivo);
        Assert.Equal("Tipo", (await Assert.ThrowsAsync<EntradaInvalidaException>(() => caso.AdicionarChaveAsync("3", "x", CancellationToken.None))).Campo);
        Assert.Equal("Valor", (await Assert.ThrowsAsync<EntradaInvalidaException>(() => caso.AdicionarChaveAsync("cpf", "123", CancellationToken.None))).Campo);

        for (var i = 0; i < 4; i++)
        {
            await caso.AdicionarChaveAsync("email", $"a{i}@exemplo.com", CancellationToken.None);
        }

        Assert.Equal("limite", (await Assert.ThrowsAsync<ChavePixRecusadaException>(
            () => caso.AdicionarChaveAsync("email", "outra@exemplo.com", CancellationToken.None))).Motivo);
    }

    [Fact]
    public async Task Ninguem_remove_a_chave_de_outra_pessoa()
    {
        var r = new RepositorioDePerfisFalso();
        var chave = await Caso(r, Ana).AdicionarChaveAsync("email", "ana@exemplo.com", CancellationToken.None);

        await Caso(r, Bruno, "bruno@exemplo.com").RemoverChaveAsync(chave.Id, CancellationToken.None);

        Assert.Single(r.Chaves);
    }

    [Fact]
    public async Task Foto_e_aceita_pelo_conteudo_e_pode_ser_removida()
    {
        var r = new RepositorioDePerfisFalso();
        var caso = Caso(r, Ana);

        await caso.DefinirFotoAsync(Png, CancellationToken.None);
        Assert.Equal("image/png", r.Fotos[Ana].Tipo);
        await caso.RemoverFotoAsync(CancellationToken.None);
        Assert.Empty(r.Fotos);
    }

    [Fact]
    public async Task Foto_vazia_grande_ou_de_outro_formato_e_recusada()
    {
        var r = new RepositorioDePerfisFalso();
        var grande = new byte[MeuPerfilCasosDeUso.TamanhoMaximoDaFoto + 1];
        Png.CopyTo(grande, 0);

        foreach (var conteudo in new[] { null, [], "<svg/>"u8.ToArray(), grande })
        {
            await Assert.ThrowsAsync<EntradaInvalidaException>(() => Caso(r, Ana).DefinirFotoAsync(conteudo, CancellationToken.None));
        }

        Assert.Empty(r.Fotos);
    }

    [Fact]
    public async Task Sem_ator_nada_e_lido_nem_gravado()
    {
        var caso = Caso(new(), null);

        await Assert.ThrowsAsync<AtorNaoIdentificadoException>(() => caso.ObterAsync(CancellationToken.None));
        await Assert.ThrowsAsync<AtorNaoIdentificadoException>(() => caso.AdicionarChaveAsync("email", "a@b.co", CancellationToken.None));
    }
}
