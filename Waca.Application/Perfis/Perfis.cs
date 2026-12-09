using Waca.Domain.ObjetosDeValor;
using Waca.Application.Comum;
using Waca.Domain.Perfis;

namespace Waca.Application.Perfis;

/// <summary>Dados do perfil como são guardados. CPF e valores PIX ficam em texto claro só na memória.</summary>
public sealed record DadosDoPerfil(string? Nome, string? Telefone, string? Cpf, string? TipoDaFoto, bool MostrarTelefone = false, string? EmailDeContato = null, string? Tema = null, string? Apelido = null, string? PrimeiroAcesso = null)
{
    public static DadosDoPerfil Vazio { get; } = new(null, null, null, null);

    /// <summary>Como a pessoa aparece para os outros: o apelido, ou o nome completo se não houver apelido.</summary>
    public string? NomeExibido => string.IsNullOrWhiteSpace(Apelido) ? Nome : Apelido;

    /// <summary>Não expõe dados pessoais em logs.</summary>
    public override string ToString() => nameof(DadosDoPerfil);
}

public sealed record ChavePixDoPerfil(Guid Id, TipoDeChavePix Tipo, string Valor)
{
    public override string ToString() => $"ChavePixDoPerfil({Tipo})";
}

public sealed record Foto(byte[] Conteudo, string Tipo);

/// <summary>O que o próprio dono vê. O CPF sai sempre mascarado.</summary>
public sealed record MeuPerfil(string Email, string? Nome, string? Telefone, string? CpfMascarado, bool TemFoto, IReadOnlyList<ChavePixDoPerfil> ChavesPix, bool MostrarTelefone = false, string? Tema = null, string? Apelido = null, string? PrimeiroAcesso = null)
{
    public override string ToString() => nameof(MeuPerfil);
}

/// <summary>Alteração parcial: campo nulo mantém o valor atual; texto vazio apaga.</summary>
public sealed record AlteracaoDoPerfil(string? Nome, string? Telefone, string? Cpf, bool? MostrarTelefone = null, string? Email = null, string? Apelido = null)
{
    public override string ToString() => nameof(AlteracaoDoPerfil);
}

/// <summary>Aparência escolhida. Nulo no banco significa que a pessoa nunca escolheu.</summary>
public static class TemaDoPerfil
{
    public const string Claro = "claro";
    public const string Escuro = "escuro";
    public const string Automatico = "automatico";

    public static bool Existe(string? tema) => tema is Claro or Escuro or Automatico;
}

/// <summary>Em que ponto está a primeira experiência. Nulo no banco significa que ela não começou.</summary>
public static class PrimeiroAcessoDoPerfil
{
    public const string EmAndamento = "em_andamento";
    public const string Concluido = "concluido";
    public const string Ignorado = "ignorado";

    public static bool Existe(string? estado) => estado is EmAndamento or Concluido or Ignorado;
}

/// <summary>A pessoa já tem o número máximo de chaves PIX, ou já cadastrou esta chave.</summary>
public sealed class ChavePixRecusadaException(string motivo) : Exception("Chave PIX recusada.")
{
    public string Motivo { get; } = motivo;
}

/// <summary>Porta de persistência dos perfis. A implementação protege CPF e chaves PIX em repouso.</summary>
public interface IRepositorioPerfis
{
    Task<DadosDoPerfil> ObterAsync(Guid pessoaId, CancellationToken cancellationToken);

    Task SalvarAsync(Guid pessoaId, DadosDoPerfil dados, CancellationToken cancellationToken);

    /// <summary>Grava só o tema, sem tocar nos demais dados.</summary>
    Task SalvarTemaAsync(Guid pessoaId, string tema, CancellationToken cancellationToken);

    /// <summary>Grava só o ponto da primeira experiência.</summary>
    Task SalvarPrimeiroAcessoAsync(Guid pessoaId, string estado, CancellationToken cancellationToken);

    Task<Foto?> ObterFotoAsync(Guid pessoaId, CancellationToken cancellationToken);

    /// <summary>Grava (ou, com <see langword="null"/>, remove) a foto.</summary>
    Task SalvarFotoAsync(Guid pessoaId, Foto? foto, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChavePixDoPerfil>> ListarChavesAsync(Guid pessoaId, CancellationToken cancellationToken);

    /// <summary>
    /// Acrescenta a chave de forma atômica, respeitando o máximo e sem repetir tipo e valor. Devolve
    /// <c>"limite"</c> ou <c>"repetida"</c> quando recusa, ou <see langword="null"/> quando grava.
    /// </summary>
    Task<string?> AdicionarChaveAsync(Guid pessoaId, ChavePixDoPerfil chave, int maximo, CancellationToken cancellationToken);

    /// <summary>Remove a chave somente se for da pessoa.</summary>
    Task RemoverChaveAsync(Guid pessoaId, Guid chaveId, CancellationToken cancellationToken);
}

/// <summary>
/// Perfil da própria pessoa. A identidade vem sempre da sessão: não há como ler ou alterar o perfil de outra pessoa.
/// </summary>
public sealed class MeuPerfilCasosDeUso(IAtorAtual atorAtual, IRepositorioPerfis repositorio, IGeradorDeIdentificadores gerador)
{
    public const int MaximoDeChavesPix = 5;
    public const int TamanhoMaximoDaFoto = 1024 * 1024;

    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    public async Task<MeuPerfil> ObterAsync(CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        var email = atorAtual.ExigirEmail();
        var dados = await Repositorio(() => repositorio.ObterAsync(pessoaId, cancellationToken));
        var chaves = await Repositorio(() => repositorio.ListarChavesAsync(pessoaId, cancellationToken));
        return new MeuPerfil(
            ContaSemEmail.Eh(email) ? dados.EmailDeContato ?? string.Empty : email,
            dados.Nome,
            dados.Telefone,
            dados.Cpf is null ? null : DadosPessoais.MascararCpf(dados.Cpf),
            dados.TipoDaFoto is not null,
            chaves,
            dados.MostrarTelefone,
            dados.Tema,
            dados.Apelido,
            dados.PrimeiroAcesso);
    }

    /// <exception cref="EntradaInvalidaException">Campo Nome, Telefone ou Cpf inválido; nada é gravado.</exception>
    public async Task<MeuPerfil> AtualizarAsync(AlteracaoDoPerfil alteracao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(alteracao);
        var pessoaId = atorAtual.ExigirPessoaId();
        var atual = await Repositorio(() => repositorio.ObterAsync(pessoaId, cancellationToken));

        var novo = Aplicar(atual, alteracao);

        await Repositorio(async () =>
        {
            await repositorio.SalvarAsync(pessoaId, novo, cancellationToken);
            return true;
        });
        return await ObterAsync(cancellationToken);
    }

    /// <summary>
    /// Aplica a alteração parcial aos dados atuais, com as mesmas validações para a própria pessoa e para a administração.
    /// </summary>
    /// <exception cref="EntradaInvalidaException">Campo inválido; nada é alterado.</exception>
    public static DadosDoPerfil Aplicar(DadosDoPerfil atual, AlteracaoDoPerfil alteracao)
    {
        var novo = atual with
        {
            Nome = Aplicar(alteracao.Nome, atual.Nome, t => DadosPessoais.NormalizarNome(t) is { } n ? Nomes.Capitalizar(n) : null, "Nome"),
            Telefone = Aplicar(alteracao.Telefone, atual.Telefone, DadosPessoais.NormalizarTelefone, "Telefone"),
            Cpf = Aplicar(alteracao.Cpf, atual.Cpf, DadosPessoais.NormalizarCpf, "Cpf"),
            MostrarTelefone = alteracao.MostrarTelefone ?? atual.MostrarTelefone,
            // Contato informado pela pessoa, sem confirmação: nunca vale para entrar nem para receber convites.
            EmailDeContato = Aplicar(alteracao.Email, atual.EmailDeContato, DadosPessoais.NormalizarEmail, "Email"),
            Apelido = Aplicar(alteracao.Apelido, atual.Apelido, DadosPessoais.NormalizarApelido, "Apelido"),
        };

        // No primeiro preenchimento do nome, o apelido começa igual a ele.
        return atual.Nome is null && novo.Apelido is null ? novo with { Apelido = novo.Nome } : novo;
    }

    /// <exception cref="EntradaInvalidaException">Campo Tema desconhecido.</exception>
    public async Task DefinirTemaAsync(string? tema, CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        if (!TemaDoPerfil.Existe(tema))
        {
            throw new EntradaInvalidaException("Tema", "Tema desconhecido.", new FormatException());
        }

        await Repositorio(async () =>
        {
            await repositorio.SalvarTemaAsync(pessoaId, tema!, cancellationToken);
            return true;
        });
    }

    /// <exception cref="EntradaInvalidaException">Campo Estado desconhecido.</exception>
    public async Task DefinirPrimeiroAcessoAsync(string? estado, CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        if (!PrimeiroAcessoDoPerfil.Existe(estado))
        {
            throw new EntradaInvalidaException("Estado", "Estado desconhecido.", new FormatException());
        }

        await Repositorio(async () =>
        {
            await repositorio.SalvarPrimeiroAcessoAsync(pessoaId, estado!, cancellationToken);
            return true;
        });
    }

    /// <exception cref="EntradaInvalidaException">Campo Tipo ou Valor inválido.</exception>
    /// <exception cref="ChavePixRecusadaException">Limite atingido ou chave repetida.</exception>
    public async Task<ChavePixDoPerfil> AdicionarChaveAsync(string? tipo, string? valor, CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        if (!Enum.TryParse<TipoDeChavePix>(tipo, ignoreCase: true, out var tipoDaChave) || !Enum.IsDefined(tipoDaChave) || int.TryParse(tipo, out _))
        {
            throw new EntradaInvalidaException("Tipo", "Tipo de chave PIX desconhecido.", new FormatException());
        }

        var normalizado = DadosPessoais.NormalizarChavePix(tipoDaChave, valor)
            ?? throw new EntradaInvalidaException("Valor", "Chave PIX inválida para o tipo informado.", new FormatException());

        var chave = new ChavePixDoPerfil(gerador.NovoId(), tipoDaChave, normalizado);
        var recusa = await Repositorio(() => repositorio.AdicionarChaveAsync(pessoaId, chave, MaximoDeChavesPix, cancellationToken));
        return recusa is null ? chave : throw new ChavePixRecusadaException(recusa);
    }

    public async Task RemoverChaveAsync(Guid chaveId, CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        await Repositorio(async () =>
        {
            await repositorio.RemoverChaveAsync(pessoaId, chaveId, cancellationToken);
            return true;
        });
    }

    public async Task<Foto?> ObterFotoAsync(CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        return await Repositorio(() => repositorio.ObterFotoAsync(pessoaId, cancellationToken));
    }

    /// <summary>Aceita PNG, JPEG ou WebP de até 1 MB. O tipo é decidido pelo conteúdo, não pelo que o cliente diz.</summary>
    /// <exception cref="EntradaInvalidaException">Campo Foto: vazia, grande demais ou de outro formato.</exception>
    public async Task DefinirFotoAsync(byte[]? conteudo, CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        var tipo = conteudo is { Length: > 0 and <= TamanhoMaximoDaFoto } ? TipoDaImagem(conteudo) : null;
        if (tipo is null)
        {
            throw new EntradaInvalidaException("Foto", "A foto deve ser PNG, JPEG ou WebP, com até 1 MB.", new FormatException());
        }

        await Repositorio(async () =>
        {
            await repositorio.SalvarFotoAsync(pessoaId, new Foto(conteudo!, tipo), cancellationToken);
            return true;
        });
    }

    public async Task RemoverFotoAsync(CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        await Repositorio(async () =>
        {
            await repositorio.SalvarFotoAsync(pessoaId, null, cancellationToken);
            return true;
        });
    }

    /// <summary>PNG, JPEG ou WebP pelo conteúdo; nulo para qualquer outra coisa.</summary>
    public static string? TipoDaImagem(byte[] c) => c switch
    {
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..] => "image/png",
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => "image/webp",
        _ => null,
    };

    private static string? Aplicar(string? pedido, string? atual, Func<string?, string?> normalizar, string campo)
    {
        if (pedido is null)
        {
            return atual;
        }

        if (pedido.Trim().Length == 0)
        {
            return null;
        }

        return normalizar(pedido) ?? throw new EntradaInvalidaException(campo, "Valor inválido.", new FormatException());
    }

    private static async Task<T> Repositorio<T>(Func<Task<T>> operacao)
    {
        try
        {
            return await operacao();
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível acessar o perfil.", excecao);
        }
    }
}
