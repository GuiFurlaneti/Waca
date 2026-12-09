using Microsoft.EntityFrameworkCore;
using Waca.Application.Comum;
using Waca.Application.Grupos;
using Waca.Application.Perfis;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Perfis;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Identidade.Sessoes;
using Waca.Infrastructure.Persistencia;
using Waca.Infrastructure.Persistencia.Entidades;
using Waca.Infrastructure.Persistencia.Repositorios;

namespace Waca.Infrastructure.Administracao;

/// <summary>Uma linha da tabela do painel. O CPF só aparece mascarado.</summary>
public sealed record UsuarioNaLista(Guid Id, string? Nome, string CpfMascarado, string Papel)
{
    public override string ToString() => nameof(UsuarioNaLista);
}

/// <summary>Tudo o que a administração pode ver e editar de uma conta.</summary>
public sealed record UsuarioDetalhado(
    Guid Id, string? Nome, string? Apelido, string? Cpf, string? EmailDaConta, string? EmailDeContato, string? Telefone, bool MostrarTelefone,
    bool TemFoto, string Papel, IReadOnlyList<ChavePixDoPerfil> ChavesPix)
{
    public override string ToString() => nameof(UsuarioDetalhado);
}

public sealed class UsuarioNaoEncontradoException() : Exception("Usuário não encontrado.");

public sealed class CpfJaCadastradoException() : Exception("Já existe uma conta com esse CPF.");

/// <summary>Resultados gravados na auditoria. Nunca incluem senhas.</summary>
public static class ResultadoAuditado
{
    public const string Sucesso = "sucesso";
    public const string Recusado = "recusado";
    public const string Conflito = "conflito";
    public const string NaoEncontrado = "nao_encontrado";
    public const string Negado = "negado";
    public const string Falha = "falha";
}

/// <summary>
/// Administração das contas pelo ADMIN: lista paginada, edição do perfil (inclusive o CPF), redefinição de senha e auditoria.
/// A permissão é conferida por quem chama, a cada pedido. O identificador da conta nunca muda, então grupos, histórico
/// financeiro e propriedade de grupos não são afetados por nenhuma destas operações.
/// </summary>
public sealed class AdministracaoDeUsuarios(
    WacaIdentidadeDbContext identidade,
    WacaDbContext banco,
    ContasPorCpf contas,
    SessoesPersistidas sessoes,
    IRepositorioPerfis perfis,
    TimeProvider relogio)
{
    public const int TamanhoMaximoDaBusca = 80;

    public async Task<Pagina<UsuarioNaLista>> ListarAsync(string? busca, Paginacao paginacao, CancellationToken ct)
    {
        var termo = busca?.Trim();
        // Dois caminhos em vez de um parâmetro nulo: o PostgreSQL não infere o tipo de "NULL IS NULL".
        var filtrar = !string.IsNullOrEmpty(termo);
        var padrao = filtrar ? Busca.Padrao(termo!) : string.Empty;
        var total = filtrar
            ? await identidade.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM identidade."AspNetUsers" u LEFT JOIN perfis p ON p.pessoa_id = u."Id"
                WHERE p.nome ILIKE {padrao} ESCAPE '\'
                """).SingleAsync(ct)
            : await identidade.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM identidade."AspNetUsers"
                """).SingleAsync(ct);
        var linhas = filtrar
            ? await identidade.Database.SqlQuery<LinhaDaLista>($"""
                SELECT u."Id" AS "Id", p.nome AS "Nome", u."Papel" AS "Papel" FROM identidade."AspNetUsers" u LEFT JOIN perfis p ON p.pessoa_id = u."Id"
                WHERE p.nome ILIKE {padrao} ESCAPE '\'
                ORDER BY lower(p.nome), u."Id" OFFSET {paginacao.Pular} LIMIT {paginacao.Tamanho}
                """).ToListAsync(ct)
            : await identidade.Database.SqlQuery<LinhaDaLista>($"""
                SELECT u."Id" AS "Id", p.nome AS "Nome", u."Papel" AS "Papel" FROM identidade."AspNetUsers" u LEFT JOIN perfis p ON p.pessoa_id = u."Id"
                ORDER BY lower(p.nome) NULLS LAST, u."Id" OFFSET {paginacao.Pular} LIMIT {paginacao.Tamanho}
                """).ToListAsync(ct);

        var itens = new List<UsuarioNaLista>();
        foreach (var linha in linhas)
        {
            var cpf = (await perfis.ObterAsync(linha.Id, ct)).Cpf;
            itens.Add(new UsuarioNaLista(linha.Id, linha.Nome, cpf is null ? "—" : DadosPessoais.MascararCpfPeloFim(cpf), linha.Papel));
        }

        return new Pagina<UsuarioNaLista>(itens, paginacao.Pagina, paginacao.Tamanho, total);
    }

    /// <exception cref="UsuarioNaoEncontradoException">Não existe conta com esse identificador.</exception>
    public async Task<UsuarioDetalhado> ObterAsync(Guid id, CancellationToken ct)
    {
        var conta = await identidade.Users.AsNoTracking().Where(u => u.Id == id).Select(u => new { u.Email, u.Papel }).SingleOrDefaultAsync(ct)
            ?? throw new UsuarioNaoEncontradoException();
        var dados = await perfis.ObterAsync(id, ct);
        return new UsuarioDetalhado(
            id, dados.Nome, dados.Apelido, dados.Cpf,
            ContaSemEmail.Eh(conta.Email) ? null : conta.Email, dados.EmailDeContato, dados.Telefone, dados.MostrarTelefone,
            dados.TipoDaFoto is not null, conta.Papel, await perfis.ListarChavesAsync(id, ct));
    }

    /// <summary>
    /// Altera só o que foi enviado. O CPF é validado, conferido contra duplicidade e trocado junto com o perfil; se o perfil
    /// não for gravado, o CPF de acesso volta ao que era.
    /// </summary>
    /// <exception cref="UsuarioNaoEncontradoException">A conta não existe.</exception>
    /// <exception cref="CpfJaCadastradoException">Outra conta já usa o CPF.</exception>
    /// <exception cref="EntradaInvalidaException">Campo inválido; nada é gravado.</exception>
    public Task EditarAsync(Guid administradorId, Guid id, AlteracaoDoPerfil alteracao, CancellationToken ct) =>
        AuditarAsync<bool>(administradorId, id, "editar_usuario", async () =>
        {
            await ExigirContaAsync(id, ct);
            var atual = await perfis.ObterAsync(id, ct);
            var novo = MeuPerfilCasosDeUso.Aplicar(atual, alteracao);
            var campos = CamposAlterados(atual, novo);
            if (campos.Count == 0)
            {
                return (true, null);
            }

            string? indiceAnterior = null;
            var trocouCpf = novo.Cpf != atual.Cpf;
            if (trocouCpf)
            {
                // O CPF é o acesso da conta: apagá-lo deixaria a pessoa sem entrar.
                if (novo.Cpf is null && await contas.TemCpfAsync(id, ct))
                {
                    throw new EntradaInvalidaException("Cpf", "O CPF de acesso não pode ser apagado.", new FormatException());
                }

                if (novo.Cpf is not null)
                {
                    var (resultado, anterior) = await contas.TrocarCpfAsync(id, novo.Cpf, ct);
                    if (resultado == ResultadoDoAcessoPorCpf.CpfJaCadastrado)
                    {
                        throw new CpfJaCadastradoException();
                    }

                    indiceAnterior = anterior;
                }
            }

            try
            {
                await perfis.SalvarAsync(id, novo, ct);
            }
            catch
            {
                if (trocouCpf && novo.Cpf is not null)
                {
                    await contas.RestaurarCpfAsync(id, indiceAnterior);
                }

                throw;
            }

            return (true, string.Join(',', campos));
        });

    /// <summary>
    /// Define a nova senha sem conhecer a antiga e encerra, na mesma transação, todas as sessões e dispositivos da conta. A senha
    /// só é guardada como hash e nunca vai para a auditoria nem para o log.
    /// </summary>
    /// <returns>Quantas sessões foram encerradas.</returns>
    public Task<int> RedefinirSenhaAsync(Guid administradorId, Guid id, string? nova, CancellationToken ct) =>
        AuditarAsync<int>(administradorId, id, "redefinir_senha", async () =>
        {
            var conta = await identidade.Users.AsNoTracking().Where(u => u.Id == id).Select(u => new { u.CpfIndice }).SingleOrDefaultAsync(ct)
                ?? throw new UsuarioNaoEncontradoException();
            var cpf = (await perfis.ObterAsync(id, ct)).Cpf ?? string.Empty;
            if (!ContasPorCpf.SenhaAceitavel(nova, cpf) || contas.SenhaEhOCpf(nova!, conta.CpfIndice))
            {
                throw new EntradaInvalidaException("NovaSenha", "Senha recusada.", new FormatException());
            }

            var hash = HashDeSenha.Gerar(nova!);
            var stamp = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(20));
            identidade.ChangeTracker.Clear();
            await using var transacao = await identidade.Database.BeginTransactionAsync(CancellationToken.None);
            // O novo security stamp invalida qualquer cookie emitido antes; a revogação encerra as sessões persistidas.
            await identidade.Users.Where(u => u.Id == id).ExecuteUpdateAsync(
                s => s.SetProperty(u => u.PasswordHash, hash).SetProperty(u => u.SecurityStamp, stamp).SetProperty(u => u.TrocarSenha, false)
                    .SetProperty(u => u.AccessFailedCount, 0).SetProperty(u => u.LockoutEnd, (DateTimeOffset?)null),
                CancellationToken.None);
            var encerradas = await sessoes.RevogarTodasAsync(identidade, id, relogio.GetUtcNow(), CancellationToken.None);
            await transacao.CommitAsync(CancellationToken.None);
            return (encerradas, null);
        });

    public Task<ChavePixDoPerfil> AdicionarChavePixAsync(Guid administradorId, Guid id, string? tipo, string? valor, CancellationToken ct) =>
        AuditarAsync<ChavePixDoPerfil>(administradorId, id, "adicionar_chave_pix", async () =>
        {
            await ExigirContaAsync(id, ct);
            if (!Enum.TryParse<TipoDeChavePix>(tipo, ignoreCase: true, out var tipoDaChave) || !Enum.IsDefined(tipoDaChave) || int.TryParse(tipo, out _))
            {
                throw new EntradaInvalidaException("Tipo", "Tipo de chave PIX desconhecido.", new FormatException());
            }

            var normalizado = DadosPessoais.NormalizarChavePix(tipoDaChave, valor)
                ?? throw new EntradaInvalidaException("Valor", "Chave PIX inválida para o tipo informado.", new FormatException());
            var chave = new ChavePixDoPerfil(Guid.CreateVersion7(), tipoDaChave, normalizado);
            return await perfis.AdicionarChaveAsync(id, chave, MeuPerfilCasosDeUso.MaximoDeChavesPix, ct) is { } recusa
                ? throw new ChavePixRecusadaException(recusa)
                : (chave, "chave_pix");
        });

    public Task RemoverChavePixAsync(Guid administradorId, Guid id, Guid chaveId, CancellationToken ct) =>
        AuditarAsync<bool>(administradorId, id, "remover_chave_pix", async () =>
        {
            await ExigirContaAsync(id, ct);
            await perfis.RemoverChaveAsync(id, chaveId, ct);
            return (true, "chave_pix");
        });

    public async Task<Foto?> ObterFotoAsync(Guid id, CancellationToken ct)
    {
        await ExigirContaAsync(id, ct);
        return await perfis.ObterFotoAsync(id, ct);
    }

    /// <summary>Aceita PNG, JPEG ou WebP de até 1 MB; com <see langword="null"/>, remove a foto.</summary>
    public Task DefinirFotoAsync(Guid administradorId, Guid id, byte[]? conteudo, CancellationToken ct) =>
        AuditarAsync<bool>(administradorId, id, conteudo is null ? "remover_foto" : "definir_foto", async () =>
        {
            await ExigirContaAsync(id, ct);
            if (conteudo is null)
            {
                await perfis.SalvarFotoAsync(id, null, ct);
                return (true, "foto");
            }

            var tipo = conteudo.Length is > 0 and <= MeuPerfilCasosDeUso.TamanhoMaximoDaFoto ? MeuPerfilCasosDeUso.TipoDaImagem(conteudo) : null;
            if (tipo is null)
            {
                throw new EntradaInvalidaException("Foto", "A foto deve ser PNG, JPEG ou WebP, com até 1 MB.", new FormatException());
            }

            await perfis.SalvarFotoAsync(id, new Foto(conteudo, tipo), ct);
            return (true, "foto");
        });

    /// <summary>Registra uma operação que o chamador executou (por exemplo, a criação de um usuário ou um acesso negado).</summary>
    public async Task RegistrarAsync(Guid administradorId, Guid? usuarioId, string operacao, string? campos, string resultado)
    {
        try
        {
            banco.ChangeTracker.Clear();
            banco.AuditoriaAdministrativa.Add(new AuditoriaAdministrativaRegistro
            {
                AdministradorId = administradorId, UsuarioId = usuarioId, Operacao = operacao, Campos = campos, Resultado = resultado, OcorridoEm = relogio.GetUtcNow(),
            });
            await banco.SaveChangesAsync(CancellationToken.None);
        }
        finally
        {
            banco.ChangeTracker.Clear();
        }
    }

    private async Task ExigirContaAsync(Guid id, CancellationToken ct)
    {
        if (!await identidade.Users.AsNoTracking().AnyAsync(u => u.Id == id, ct))
        {
            throw new UsuarioNaoEncontradoException();
        }
    }

    private static List<string> CamposAlterados(DadosDoPerfil antes, DadosDoPerfil depois)
    {
        var campos = new List<string>();
        void Comparar(string nome, object? a, object? b)
        {
            if (!Equals(a, b))
            {
                campos.Add(nome);
            }
        }

        Comparar("nome", antes.Nome, depois.Nome);
        Comparar("apelido", antes.Apelido, depois.Apelido);
        Comparar("cpf", antes.Cpf, depois.Cpf);
        Comparar("telefone", antes.Telefone, depois.Telefone);
        Comparar("email_de_contato", antes.EmailDeContato, depois.EmailDeContato);
        Comparar("mostrar_telefone", antes.MostrarTelefone, depois.MostrarTelefone);
        return campos;
    }

    /// <summary>Executa e audita com o resultado: um pedido recusado ou em conflito também fica registrado.</summary>
    private async Task<T> AuditarAsync<T>(Guid administradorId, Guid usuarioId, string operacao, Func<Task<(T Valor, string? Campos)>> acao)
    {
        try
        {
            var (valor, campos) = await acao();
            await RegistrarAsync(administradorId, usuarioId, operacao, string.IsNullOrEmpty(campos) ? null : campos, ResultadoAuditado.Sucesso);
            return valor;
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            await RegistrarAsync(administradorId, usuarioId, operacao, null, falha switch
            {
                EntradaInvalidaException or ChavePixRecusadaException => ResultadoAuditado.Recusado,
                CpfJaCadastradoException => ResultadoAuditado.Conflito,
                UsuarioNaoEncontradoException => ResultadoAuditado.NaoEncontrado,
                _ => ResultadoAuditado.Falha,
            });
            throw;
        }
    }

    /// <summary>Colunas devolvidas pela consulta da lista.</summary>
    internal sealed class LinhaDaLista
    {
        public Guid Id { get; set; }

        public string? Nome { get; set; }

        public string Papel { get; set; } = "";
    }
}
