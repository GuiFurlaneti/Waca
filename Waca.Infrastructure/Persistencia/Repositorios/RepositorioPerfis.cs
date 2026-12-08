using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Waca.Application.Perfis;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Repositorios;

/// <summary>
/// Persistência dos perfis. CPF e chaves PIX são cifrados com o Data Protection antes de ir ao banco.
/// </summary>
/// <remarks>
/// A proteção depende das chaves do Data Protection. Em Development elas ficam no banco sem certificado: quem tiver o
/// banco inteiro consegue decifrar. Em produção a API exige certificado para protegê-las.
/// </remarks>
public sealed class RepositorioPerfis : IRepositorioPerfis
{
    private readonly WacaDbContext _contexto;
    private readonly IDataProtector _protetor;

    public RepositorioPerfis(WacaDbContext contexto, IDataProtectionProvider protecao)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(protecao);
        _contexto = contexto;
        _protetor = protecao.CreateProtector("Waca.Perfis.v1");
    }

    public async Task<DadosDoPerfil> ObterAsync(Guid pessoaId, CancellationToken cancellationToken)
    {
        var p = await _contexto.Perfis
            .AsNoTracking()
            .Where(x => x.PessoaId == pessoaId)
            .Select(x => new { x.Nome, x.Telefone, x.MostrarTelefone, x.CpfCifrado, x.FotoTipo, x.EmailDeContato, x.Tema, x.Apelido, x.PrimeiroAcesso })
            .SingleOrDefaultAsync(cancellationToken);

        return p is null
            ? DadosDoPerfil.Vazio
            : new DadosDoPerfil(p.Nome, p.Telefone, p.CpfCifrado is null ? null : _protetor.Unprotect(p.CpfCifrado), p.FotoTipo, p.MostrarTelefone, p.EmailDeContato, p.Tema, p.Apelido, p.PrimeiroAcesso);
    }

    public Task SalvarAsync(Guid pessoaId, DadosDoPerfil dados, CancellationToken cancellationToken) =>
        AlterarPerfilAsync(pessoaId, p =>
        {
            p.Nome = dados.Nome;
            p.Apelido = dados.Apelido;
            p.Telefone = dados.Telefone;
            p.MostrarTelefone = dados.MostrarTelefone;
            p.EmailDeContato = dados.EmailDeContato;
            p.CpfCifrado = dados.Cpf is null ? null : _protetor.Protect(dados.Cpf);
        }, cancellationToken);

    public Task SalvarTemaAsync(Guid pessoaId, string tema, CancellationToken cancellationToken) =>
        AlterarPerfilAsync(pessoaId, p => p.Tema = tema, cancellationToken);

    public Task SalvarPrimeiroAcessoAsync(Guid pessoaId, string estado, CancellationToken cancellationToken) =>
        AlterarPerfilAsync(pessoaId, p => p.PrimeiroAcesso = estado, cancellationToken);

    public async Task<Foto?> ObterFotoAsync(Guid pessoaId, CancellationToken cancellationToken)
    {
        var p = await _contexto.Perfis
            .AsNoTracking()
            .Where(x => x.PessoaId == pessoaId)
            .Select(x => new { x.Foto, x.FotoTipo })
            .SingleOrDefaultAsync(cancellationToken);

        return p?.Foto is null ? null : new Foto(p.Foto, p.FotoTipo!);
    }

    public Task SalvarFotoAsync(Guid pessoaId, Foto? foto, CancellationToken cancellationToken) =>
        AlterarPerfilAsync(pessoaId, p =>
        {
            p.Foto = foto?.Conteudo;
            p.FotoTipo = foto?.Tipo;
        }, cancellationToken);

    public async Task<IReadOnlyList<ChavePixDoPerfil>> ListarChavesAsync(Guid pessoaId, CancellationToken cancellationToken)
    {
        var chaves = await _contexto.ChavesPix
            .AsNoTracking()
            .Where(c => c.PessoaId == pessoaId)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);

        return [.. chaves.Select(c => new ChavePixDoPerfil(c.Id, c.Tipo, _protetor.Unprotect(c.ValorCifrado)))];
    }

    public async Task<string?> AdicionarChaveAsync(Guid pessoaId, ChavePixDoPerfil chave, int maximo, CancellationToken cancellationToken)
    {
        await using var transacao = await _contexto.Database.BeginTransactionAsync(cancellationToken);
        await BloquearAsync(pessoaId, cancellationToken);

        var atuais = await ListarChavesAsync(pessoaId, cancellationToken);
        if (atuais.Any(c => c.Tipo == chave.Tipo && c.Valor == chave.Valor))
        {
            return "repetida";
        }

        if (atuais.Count >= maximo)
        {
            return "limite";
        }

        _contexto.ChavesPix.Add(new ChavePixRegistro { Id = chave.Id, PessoaId = pessoaId, Tipo = chave.Tipo, ValorCifrado = _protetor.Protect(chave.Valor) });
        await _contexto.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return null;
    }

    public async Task RemoverChaveAsync(Guid pessoaId, Guid chaveId, CancellationToken cancellationToken) =>
        await _contexto.ChavesPix.Where(c => c.PessoaId == pessoaId && c.Id == chaveId).ExecuteDeleteAsync(cancellationToken);

    private async Task AlterarPerfilAsync(Guid pessoaId, Action<PerfilRegistro> alterar, CancellationToken cancellationToken)
    {
        await using var transacao = await _contexto.Database.BeginTransactionAsync(cancellationToken);
        await BloquearAsync(pessoaId, cancellationToken);

        var perfil = await _contexto.Perfis.SingleOrDefaultAsync(p => p.PessoaId == pessoaId, cancellationToken);
        if (perfil is null)
        {
            perfil = new PerfilRegistro { PessoaId = pessoaId };
            _contexto.Perfis.Add(perfil);
        }

        alterar(perfil);
        await _contexto.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        _contexto.ChangeTracker.Clear();
    }

    private Task BloquearAsync(Guid pessoaId, CancellationToken cancellationToken)
    {
        var chave = $"perfil:{pessoaId:N}";
        return _contexto.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({chave}, 0))", cancellationToken);
    }
}
