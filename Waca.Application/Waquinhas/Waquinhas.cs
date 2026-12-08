using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Pagamentos;
using Waca.Application.Perfis;
using Waca.Application.Vaquinhas;
using Waca.Domain.Vaquinhas;

namespace Waca.Application.Waquinhas;

public sealed record DetalhesDaWaquinha(string? Descricao, string? TipoDaImagem);

/// <summary>Membro de uma Waquinha: o organizador ou um participante ativo.</summary>
public sealed record Membro(Guid PessoaId, string? NomeNoConvite, bool Organizador);

/// <summary>Porta de persistência dos detalhes (descrição e imagem) e da composição dos grupos.</summary>
public interface IRepositorioWaquinhas
{
    Task<DetalhesDaWaquinha> ObterDetalhesAsync(Guid vaquinhaId, CancellationToken cancellationToken);

    Task SalvarDescricaoAsync(Guid vaquinhaId, string? descricao, CancellationToken cancellationToken);

    Task SalvarImagemAsync(Guid vaquinhaId, Foto? imagem, CancellationToken cancellationToken);

    Task<Foto?> ObterImagemAsync(Guid vaquinhaId, CancellationToken cancellationToken);

    /// <summary>Organizador primeiro, depois os participantes por ordem de entrada.</summary>
    Task<IReadOnlyList<Membro>> ListarMembrosAsync(Guid vaquinhaId, CancellationToken cancellationToken);
}

/// <summary>
/// Cartão de uma Waquinha para quem a vê. Os totais são do grupo; <see cref="MinhaCota"/> e <see cref="APagar"/> são
/// só do próprio participante e vêm nulos para o organizador.
/// </summary>
public sealed record CartaoDaWaquinha(
    Guid Id,
    string Nome,
    string? Descricao,
    bool TemImagem,
    bool SouOrganizador,
    string Situacao,
    decimal Arrecadado,
    decimal TotalCombinado,
    int Participantes,
    decimal? MinhaCota,
    decimal? APagar,
    DateTimeOffset CriadaEm);

/// <summary>Cota combinada, pagamentos confirmados e o que falta. <see cref="Restante"/> zero é cota quitada.</summary>
public sealed record SituacaoDaCota(decimal Cota, decimal Pago, decimal Restante);

/// <summary>
/// Membro visto por quem divide o grupo: nome, se tem foto e as chaves PIX para pagar ou receber. <see cref="Cota"/>
/// vem para o organizador (de todos) e para a própria pessoa (DEC-018); nula também para quem não tem cota.
/// </summary>
public sealed record MembroVisivel(Guid PessoaId, string Nome, bool Organizador, bool SouEu, bool TemFoto, IReadOnlyList<ChavePixDoPerfil> ChavesPix,
    SituacaoDaCota? Cota = null, bool Administrador = false, decimal? Falta = null);

/// <summary>Situação derivada dos registros; não há encerramento de Waquinha (DEC-017 em aberto).</summary>
public static class SituacaoDaWaquinha
{
    public const string SemParticipantes = "semParticipantes";
    public const string EmAndamento = "emAndamento";
    public const string Quitada = "quitada";

    public static string De(int participantes, decimal arrecadado, decimal combinado) =>
        participantes == 0 ? SemParticipantes : arrecadado >= combinado ? Quitada : EmAndamento;
}

/// <summary>
/// Casos de uso das Waquinhas vistas por quem faz parte delas. Quem não é membro recebe o mesmo erro de Waquinha
/// inexistente.
/// </summary>
public sealed class WaquinhasCasosDeUso(
    IAtorAtual atorAtual,
    IRepositorioVaquinhas vaquinhas,
    IRepositorioParticipacoes participacoes,
    IRepositorioFinanceiro financeiro,
    IRepositorioWaquinhas waquinhas,
    IRepositorioPerfis perfis)
{
    public const int TamanhoMaximoDaDescricao = 500;

    /// <summary>As que organizo e as de que participo, da mais recente para a mais antiga.</summary>
    public async Task<IReadOnlyList<CartaoDaWaquinha>> ListarAsync(CancellationToken ct)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        return await Repositorio(async () =>
        {
            var organizo = (await vaquinhas.ListarPorOrganizadorAsync(pessoaId, ct)).Where(v => v.OrganizadorId == pessoaId).ToList();
            var ids = organizo.Select(v => v.Id).ToList();
            ids.AddRange((await participacoes.ListarPorPessoaAsync(pessoaId, ct)).Select(p => p.VaquinhaId).Where(id => !ids.Contains(id)));

            var cartoes = new List<CartaoDaWaquinha>();
            foreach (var id in ids)
            {
                var vaquinha = organizo.FirstOrDefault(v => v.Id == id) ?? await vaquinhas.ObterPorIdAsync(id, ct);
                if (vaquinha is null)
                {
                    continue;
                }

                var todas = await financeiro.ListarPorVaquinhaAsync(id, ct);
                var minha = todas.FirstOrDefault(p => p.Participacao.ParticipanteId == pessoaId)?.Participacao;
                var detalhes = await waquinhas.ObterDetalhesAsync(id, ct);
                var arrecadado = todas.Sum(p => p.Participacao.Confirmado.Valor);
                var combinado = todas.Sum(p => p.Participacao.Cota.Valor);
                cartoes.Add(new CartaoDaWaquinha(
                    id,
                    vaquinha.Nome,
                    detalhes.Descricao,
                    detalhes.TipoDaImagem is not null,
                    vaquinha.Administra(pessoaId),
                    SituacaoDaWaquinha.De(todas.Count, arrecadado, combinado),
                    arrecadado,
                    combinado,
                    1 + todas.Count(p => p.Participacao.ParticipanteId != vaquinha.OrganizadorId),
                    minha?.Cota.Valor,
                    minha?.Restante.Valor,
                    vaquinha.CriadaEm));
            }

            return (IReadOnlyList<CartaoDaWaquinha>)[.. cartoes.OrderByDescending(c => c.CriadaEm).ThenByDescending(c => c.Id)];
        });
    }

    public async Task<IReadOnlyList<MembroVisivel>> ListarMembrosAsync(Guid vaquinhaId, CancellationToken ct)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        var membros = await ExigirMembroAsync(vaquinhaId, pessoaId, ct);
        return await Repositorio(async () =>
        {
            var vaquinha = await vaquinhas.ObterPorIdAsync(vaquinhaId, ct) ?? throw new VaquinhaNaoEncontradaException();
            var souOrganizador = vaquinha.Administra(pessoaId);
            var todas = (await financeiro.ListarPorVaquinhaAsync(vaquinhaId, ct)).Select(p => p.Participacao).ToList();
            // Com a opção ligada, todos veem o que falta de cada um; a cota e o pago continuam restritos.
            var faltas = vaquinha.ExibirFaltantes ? todas.ToDictionary(p => p.ParticipanteId, p => p.Restante.Valor) : [];
            var cotas = todas
                .Where(p => souOrganizador || p.ParticipanteId == pessoaId)
                .ToDictionary(p => p.ParticipanteId, p => new SituacaoDaCota(p.Cota.Valor, p.Confirmado.Valor, p.Restante.Valor));
            var visiveis = new List<MembroVisivel>();
            foreach (var membro in membros)
            {
                var perfil = await perfis.ObterAsync(membro.PessoaId, ct);
                visiveis.Add(new MembroVisivel(
                    membro.PessoaId,
                    perfil.NomeExibido ?? membro.NomeNoConvite ?? (membro.Organizador ? "Organizador" : "Participante"),
                    membro.Organizador,
                    membro.PessoaId == pessoaId,
                    perfil.TipoDaFoto is not null,
                    await perfis.ListarChavesAsync(membro.PessoaId, ct),
                    cotas.GetValueOrDefault(membro.PessoaId),
                    vaquinha.Administra(membro.PessoaId),
                    faltas.TryGetValue(membro.PessoaId, out var falta) ? falta : null));
            }

            return (IReadOnlyList<MembroVisivel>)visiveis;
        });
    }

    /// <summary>Foto de um membro, só para quem também é membro da mesma Waquinha.</summary>
    public async Task<Foto?> ObterFotoDeMembroAsync(Guid vaquinhaId, Guid membroId, CancellationToken ct)
    {
        var membros = await ExigirMembroAsync(vaquinhaId, atorAtual.ExigirPessoaId(), ct);
        return membros.Any(m => m.PessoaId == membroId) ? await Repositorio(() => perfis.ObterFotoAsync(membroId, ct)) : null;
    }

    public async Task<Foto?> ObterImagemAsync(Guid vaquinhaId, CancellationToken ct)
    {
        await ExigirMembroAsync(vaquinhaId, atorAtual.ExigirPessoaId(), ct);
        return await Repositorio(() => waquinhas.ObterImagemAsync(vaquinhaId, ct));
    }

    public async Task<DetalhesDaWaquinha> ObterDetalhesAsync(Guid vaquinhaId, CancellationToken ct)
    {
        await ExigirMembroAsync(vaquinhaId, atorAtual.ExigirPessoaId(), ct);
        return await Repositorio(() => waquinhas.ObterDetalhesAsync(vaquinhaId, ct));
    }

    /// <summary>Só o organizador. Texto vazio apaga a descrição.</summary>
    public async Task DefinirDescricaoAsync(Guid vaquinhaId, string? descricao, CancellationToken ct)
    {
        await ExigirOrganizadorAsync(vaquinhaId, ct);
        var texto = descricao?.Trim();
        if (texto is { Length: > TamanhoMaximoDaDescricao })
        {
            throw new EntradaInvalidaException("Descricao", "Descrição longa demais.", new FormatException());
        }

        await Repositorio(async () =>
        {
            await waquinhas.SalvarDescricaoAsync(vaquinhaId, string.IsNullOrEmpty(texto) ? null : texto, ct);
            return true;
        });
    }

    /// <summary>Só o organizador. Conteúdo nulo remove a imagem.</summary>
    public async Task DefinirImagemAsync(Guid vaquinhaId, byte[]? conteudo, bool remover, CancellationToken ct)
    {
        await ExigirOrganizadorAsync(vaquinhaId, ct);
        Foto? imagem = null;
        if (!remover)
        {
            var tipo = conteudo is { Length: > 0 and <= MeuPerfilCasosDeUso.TamanhoMaximoDaFoto } ? Imagens.TipoDe(conteudo) : null;
            imagem = tipo is null
                ? throw new EntradaInvalidaException("Imagem", "A imagem deve ser PNG, JPEG ou WebP, com até 1 MB.", new FormatException())
                : new Foto(conteudo!, tipo);
        }

        await Repositorio(async () =>
        {
            await waquinhas.SalvarImagemAsync(vaquinhaId, imagem, ct);
            return true;
        });
    }

    private Task ExigirOrganizadorAsync(Guid vaquinhaId, CancellationToken ct) =>
        VaquinhaDoOrganizador.ExigirAsync(vaquinhas, vaquinhaId, atorAtual.ExigirPessoaId(), ct);

    private async Task<IReadOnlyList<Membro>> ExigirMembroAsync(Guid vaquinhaId, Guid pessoaId, CancellationToken ct)
    {
        var membros = await Repositorio(() => waquinhas.ListarMembrosAsync(vaquinhaId, ct));
        return membros.Any(m => m.PessoaId == pessoaId) ? membros : throw new VaquinhaNaoEncontradaException();
    }

    private static async Task<T> Repositorio<T>(Func<Task<T>> operacao)
    {
        try
        {
            return await operacao();
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível acessar as Waquinhas.", excecao);
        }
    }
}
