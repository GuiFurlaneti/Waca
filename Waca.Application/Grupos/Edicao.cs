using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Pagamentos;
using Waca.Application.Perfis;
using Waca.Application.Rats;
using Waca.Application.Vaquinhas;
using Waca.Domain.ObjetosDeValor;

namespace Waca.Application.Grupos;

/// <summary>
/// Dados do topo da tela do grupo. <see cref="Total"/> é o total combinado na Waquinha (cotas ativas, o que quem saiu
/// já pagou e pendências em aberto, como na lista de grupos) e a soma das despesas vigentes no Rats.
/// </summary>
public sealed record CabecalhoDoGrupo(string Nome, string? Descricao, bool TemImagem, int Participantes, decimal Total,
    decimal? ValorProspectado = null, decimal? CotaPorParticipante = null, decimal Arrecadado = 0m, string? Categoria = null, bool ExibirFaltantes = false);

/// <summary>Meta e cota enviadas na edição: nulo mantém o valor, texto vazio apaga.</summary>
public sealed record PlanoInformado(string? ValorProspectado, string? CotaPorParticipante, string? Categoria = null, bool? ExibirFaltantes = null);

public sealed record EdicaoRegistrada(Guid Id, string AutorNome, DateTimeOffset Em, string Detalhe);

/// <summary>Imagem nova ou remoção; nula quando a imagem não muda.</summary>
public sealed record MudancaDeImagem(Foto? Nova);

public interface IRepositorioDeEdicao
{
    Task<CabecalhoDoGrupo?> ObterAsync(string tipo, Guid grupoId, CancellationToken ct);

    /// <summary>Em uma transação: grava os dados do grupo e o registro de auditoria.</summary>
    Task SalvarAsync(string tipo, Guid grupoId, string nome, string? descricao, MudancaDeImagem? imagem, Guid autorId, EdicaoRegistrada registro, CancellationToken ct,
        decimal? valorProspectado = null, decimal? cotaPorParticipante = null, string? categoria = null, bool exibirFaltantes = false);

    Task AnotarAsync(string tipo, Guid grupoId, Guid autorId, EdicaoRegistrada registro, CancellationToken ct);

    Task<Foto?> ObterImagemAsync(string tipo, Guid grupoId, CancellationToken ct);

    /// <summary>Em uma transação: marca o grupo como excluído, cancela os links de convite e grava a auditoria.</summary>
    Task ExcluirAsync(string tipo, Guid grupoId, string nome, Guid autorId, EdicaoRegistrada registro, CancellationToken ct);

    Task<bool> FoiExcluidoAsync(Guid grupoId, CancellationToken ct);

    Task<Pagina<EdicaoRegistrada>> ListarAsync(Guid grupoId, Paginacao paginacao, CancellationToken ct);
}

/// <summary>Edição centralizada do grupo. Todos os membros leem; administradores editam; só o criador exclui.</summary>
public sealed class EdicaoDeGrupoCasosDeUso(
    IAtorAtual atorAtual,
    GruposCasosDeUso grupos,
    IRepositorioDeEdicao repositorio,
    IRepositorioPerfis perfis,
    IGeradorDeIdentificadores gerador,
    TimeProvider relogio)
{
    public async Task<(CabecalhoDoGrupo Cabecalho, bool Administra, bool SouDono)> CabecalhoAsync(string tipo, Guid grupoId, CancellationToken ct)
    {
        var p = await grupos.ExigirMembroAsync(tipo, grupoId, ct);
        var c = await repositorio.ObterAsync(tipo, grupoId, ct) ?? throw new VaquinhaNaoEncontradaException();
        return (c, p.Administra, p.Eu == p.Criador);
    }

    /// <summary>Só o criador, com confirmação explícita. Pendências e saldos em aberto não impedem.</summary>
    public async Task ExcluirAsync(string tipo, Guid grupoId, bool confirmado, CancellationToken ct)
    {
        var p = await grupos.ExigirMembroAsync(tipo, grupoId, ct);
        if (p.Eu != p.Criador)
        {
            throw new SemPermissaoException();
        }

        if (!confirmado)
        {
            throw Invalida("Confirmacao", "Confirme a exclusão.");
        }

        var atual = await repositorio.ObterAsync(tipo, grupoId, ct) ?? throw new VaquinhaNaoEncontradaException();
        await repositorio.ExcluirAsync(tipo, grupoId, atual.Nome, p.Eu, await RegistroAsync(p.Eu, "Grupo excluído", ct), ct);
    }

    public async Task EditarAsync(string tipo, Guid grupoId, string? nome, string? descricao, byte[]? imagem, bool removerImagem, CancellationToken ct, PlanoInformado? plano = null)
    {
        var p = await grupos.ExigirMembroAsync(tipo, grupoId, ct);
        if (!p.Administra)
        {
            throw new SemPermissaoException();
        }

        var atual = await repositorio.ObterAsync(tipo, grupoId, ct) ?? throw new VaquinhaNaoEncontradaException();
        var novoNome = nome?.Trim();
        if (string.IsNullOrEmpty(novoNome) || novoNome.Length > 80)
        {
            throw Invalida("Nome", "Informe um nome de até 80 caracteres.");
        }

        // Só normaliza o que mudou: um nome antigo não é alterado por tabela ao editar outra coisa.
        novoNome = novoNome == atual.Nome ? atual.Nome : Nomes.CapitalizarTitulo(novoNome);
        var novaDescricao = descricao?.Trim();
        if (novaDescricao is { Length: > 500 })
        {
            throw Invalida("Descricao", "Descrição longa demais.");
        }

        novaDescricao = string.IsNullOrEmpty(novaDescricao) ? null : novaDescricao;

        MudancaDeImagem? mudanca = null;
        if (imagem is not null)
        {
            var tipoDaImagem = imagem.Length is > 0 and <= MeuPerfilCasosDeUso.TamanhoMaximoDaFoto ? Imagens.TipoDe(imagem) : null;
            mudanca = tipoDaImagem is null ? throw Invalida("Imagem", "Imagem inválida.") : new MudancaDeImagem(new Foto(imagem, tipoDaImagem));
        }
        else if (removerImagem && atual.TemImagem)
        {
            mudanca = new MudancaDeImagem(null);
        }

        var mudancas = new List<string>();
        if (novoNome != atual.Nome)
        {
            mudancas.Add($"Nome: “{atual.Nome}” → “{novoNome}”");
        }

        if (novaDescricao != atual.Descricao)
        {
            mudancas.Add(novaDescricao is null ? "Descrição removida" : "Descrição alterada");
        }

        if (mudanca is not null)
        {
            mudancas.Add(mudanca.Nova is null ? "Imagem removida" : atual.TemImagem ? "Imagem substituída" : "Imagem adicionada");
        }

        // Só a Waquinha tem planejamento. Alterá-lo não mexe em participações nem em pagamentos.
        var meta = atual.ValorProspectado;
        var cota = atual.CotaPorParticipante;
        var categoria = atual.Categoria;
        var exibirFaltantes = atual.ExibirFaltantes;
        if (tipo == TipoDeGrupo.Waquinha && plano is not null)
        {
            exibirFaltantes = plano.ExibirFaltantes ?? exibirFaltantes;

            if (plano.ValorProspectado is not null)
            {
                meta = ValoresPlanejados.Ler(plano.ValorProspectado, ValoresPlanejados.MetaMaxima, "ValorProspectado");
            }

            if (plano.CotaPorParticipante is not null)
            {
                cota = ValoresPlanejados.Ler(plano.CotaPorParticipante, ValoresPlanejados.CotaMaxima, "CotaPorParticipante");
            }

            // Trocar a categoria muda só a classificação: valores, datas e histórico dos pagamentos ficam como estão.
            if (!string.IsNullOrEmpty(plano.Categoria))
            {
                categoria = CategoriaDePagamento.Existe(plano.Categoria) ? plano.Categoria : throw Invalida("Categoria", "Categoria desconhecida.");
            }
        }

        if (meta != atual.ValorProspectado)
        {
            mudancas.Add($"Valor prospectado: {Reais(atual.ValorProspectado)} → {Reais(meta)}");
        }

        if (cota != atual.CotaPorParticipante)
        {
            mudancas.Add($"Cota por participante: {Reais(atual.CotaPorParticipante)} → {Reais(cota)}");
        }

        if (categoria != atual.Categoria)
        {
            mudancas.Add($"Categoria: {CategoriaDePagamento.Nome(atual.Categoria)} → {CategoriaDePagamento.Nome(categoria)}");
        }

        if (exibirFaltantes != atual.ExibirFaltantes)
        {
            mudancas.Add(exibirFaltantes ? "Pagamentos faltantes agora visíveis para todos" : "Pagamentos faltantes deixaram de ser visíveis para todos");
        }

        if (mudancas.Count == 0)
        {
            return;
        }

        await repositorio.SalvarAsync(tipo, grupoId, novoNome, novaDescricao, mudanca, p.Eu, await RegistroAsync(p.Eu, string.Join("; ", mudancas), ct), ct, meta, cota, categoria, exibirFaltantes);
    }

    /// <summary>Auditoria de alterações feitas por outros caminhos, já autorizados por quem chama.</summary>
    public async Task AnotarAsync(string tipo, Guid grupoId, string detalhe, CancellationToken ct)
    {
        var eu = atorAtual.ExigirPessoaId();
        await repositorio.AnotarAsync(tipo, grupoId, eu, await RegistroAsync(eu, detalhe, ct), ct);
    }

    public async Task<Foto?> ImagemAsync(string tipo, Guid grupoId, CancellationToken ct)
    {
        await grupos.ExigirMembroAsync(tipo, grupoId, ct);
        return await repositorio.ObterImagemAsync(tipo, grupoId, ct);
    }

    public async Task<Pagina<EdicaoRegistrada>> ListarAsync(string tipo, Guid grupoId, Paginacao paginacao, CancellationToken ct)
    {
        await grupos.ExigirMembroAsync(tipo, grupoId, ct);
        return await repositorio.ListarAsync(grupoId, paginacao, ct);
    }

    private async Task<EdicaoRegistrada> RegistroAsync(Guid autorId, string detalhe, CancellationToken ct)
    {
        var nome = (await perfis.ObterAsync(autorId, ct)).NomeExibido ?? ContaSemEmail.Apelido(atorAtual.ExigirEmail());
        return new EdicaoRegistrada(gerador.NovoId(), nome.Length > 80 ? nome[..80] : nome, relogio.GetUtcNow(), detalhe.Length > 500 ? detalhe[..500] : detalhe);
    }

    private static string Reais(decimal? valor) => valor is { } v ? v.ToString("C2", CultureInfo.GetCultureInfo("pt-BR")) : "sem valor";

    private static EntradaInvalidaException Invalida(string campo, string mensagem) => new(campo, mensagem, new FormatException());
}
