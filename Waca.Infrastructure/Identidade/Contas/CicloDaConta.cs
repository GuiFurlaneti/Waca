using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Waca.Application.Perfis;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Perfis;
using Waca.Infrastructure.Email;
using Waca.Infrastructure.Identidade.Sessoes;

namespace Waca.Infrastructure.Identidade.Contas;

/// <summary>Dados do formulário de cadastro, ainda sem validação. <see cref="ToString"/> não expõe nada.</summary>
public sealed record NovoCadastro(string? Nome, string? Email, string? Senha, string? ConfirmacaoDaSenha, string? Cpf, string? Telefone, string? TipoDaChavePix, string? ChavePix)
{
    public override string ToString() => nameof(NovoCadastro);
}

/// <summary>Campo recusado e motivo (código estável para o site), ou nulo quando o pedido foi aceito.</summary>
public sealed record Recusa(string Campo, string Motivo);

public enum ResultadoDoToken
{
    Feito,
    Invalido,
    Expirado,
    SenhaIncorreta,
}

/// <summary>Situação de um link, sem consumi-lo (para a tela mostrar o estado certo antes da ação).</summary>
public enum SituacaoDoLink
{
    Valido,
    Expirado,
    Invalido,
}

/// <summary>Limites por conta dos e-mails de conta. Os limites por IP ficam na API.</summary>
public sealed class OpcoesDoCicloDaConta
{
    public const string Secao = "Waca:Contas";

    /// <summary>Intervalo mínimo entre dois e-mails da mesma finalidade para a mesma conta.</summary>
    public TimeSpan IntervaloEntreEnvios { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Máximo de e-mails da mesma finalidade por conta em uma hora.</summary>
    public int EnviosPorHora { get; init; } = 5;

    /// <summary>Senhas erradas aceitas em um link de confirmação antes de invalidá-lo.</summary>
    public int TentativasPorLink { get; init; } = 5;
}

/// <summary>
/// Ciclo de vida da conta pública: cadastro, confirmação do e-mail, reenvio, recuperação e redefinição da senha e
/// associação de e-mail a contas antigas (CPF). Toda mudança na identidade, nos tokens, nas sessões e na fila de
/// e-mails acontece em uma única transação.
/// </summary>
/// <remarks>
/// <para>
/// Respostas públicas uniformes: cadastro, reenvio e recuperação devolvem o mesmo resultado exista ou não a conta.
/// Diferenças só aparecem para quem tem o token (que só chega ao dono do e-mail).
/// </para>
/// <para>
/// Pré-cadastro malicioso: confirmar exige, além do link, a senha escolhida no cadastro. Quem recebe um link que não
/// pediu não consegue confirmar a conta de outra pessoa, e quem cadastrou o e-mail alheio nunca recebe o link.
/// Um novo cadastro com o mesmo e-mail ainda pendente substitui a senha e invalida os links anteriores.
/// </para>
/// </remarks>
public sealed class CicloDaConta(
    WacaIdentidadeDbContext contexto,
    ContasPorCpf contas,
    SessoesPersistidas sessoes,
    FilaDeEmails fila,
    OpcoesDeEmail opcoesDeEmail,
    OpcoesDoCicloDaConta opcoes,
    IRepositorioPerfis perfis,
    IDataProtectionProvider protecao,
    TimeProvider relogio,
    ILogger<CicloDaConta> log)
{
    private const string Proposito = "Waca.Contas.Pendentes.v1";
    private readonly IDataProtector _protetor = protecao.CreateProtector(Proposito);

    // ----------------------------------------------------------------- cadastro

    /// <summary>
    /// Valida e registra um cadastro. Devolve a recusa de um campo, ou nulo quando o pedido foi aceito — inclusive se o
    /// e-mail já tem conta (nada muda nela e nenhum e-mail é enviado).
    /// </summary>
    public async Task<Recusa?> CadastrarAsync(NovoCadastro pedido, CancellationToken ct)
    {
        if (DadosPessoais.NormalizarNome(pedido.Nome) is not { } nome)
        {
            return new("nome", "invalido");
        }

        if (DadosPessoais.NormalizarEmail(pedido.Email) is not { } email)
        {
            return new("email", "invalido");
        }

        string? cpf = null;
        if (!string.IsNullOrWhiteSpace(pedido.Cpf) && (cpf = DadosPessoais.NormalizarCpf(pedido.Cpf)) is null)
        {
            return new("cpf", "invalido");
        }

        string? telefone = null;
        if (!string.IsNullOrWhiteSpace(pedido.Telefone) && (telefone = DadosPessoais.NormalizarTelefone(pedido.Telefone)) is null)
        {
            return new("telefone", "invalido");
        }

        string? tipoPix = null;
        string? pix = null;
        if (!string.IsNullOrWhiteSpace(pedido.ChavePix))
        {
            if (!Enum.TryParse<TipoDeChavePix>(pedido.TipoDaChavePix, ignoreCase: true, out var tipo) || !Enum.IsDefined(tipo) || int.TryParse(pedido.TipoDaChavePix, out _)
                || (pix = DadosPessoais.NormalizarChavePix(tipo, pedido.ChavePix)) is null)
            {
                return new("chavePix", "invalida");
            }

            tipoPix = tipo.ToString();
        }

        if (PoliticaDeSenha.Recusa(pedido.Senha, cpf, email) is { } requisito)
        {
            return new("senha", requisito);
        }

        if (!string.Equals(pedido.Senha, pedido.ConfirmacaoDaSenha, StringComparison.Ordinal))
        {
            return new("confirmacaoDaSenha", "diferente");
        }

        // O hash é calculado em todos os casos, para o tempo não depender da existência da conta.
        var hash = HashDeSenha.Gerar(pedido.Senha!);
        var dados = new DadosPendentes(Nomes.Capitalizar(nome), cpf, telefone, tipoPix, pix, null);
        var normalizado = email.ToUpperInvariant();

        try
        {
            await EmTransacaoAsync(normalizado, async agora =>
            {
                var conta = await contexto.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalizado, ct);
                if (conta is null)
                {
                    conta = UsuarioWaca.DoCadastroPublico(Guid.CreateVersion7(agora), email, normalizado, agora);
                    contexto.Users.Add(conta);
                    log.LogInformation("Cadastro público: conta {ContaId} criada, aguardando confirmação.", conta.Id);
                }
                else if (!Pendente(conta))
                {
                    log.LogInformation("Cadastro público recusado em silêncio: o e-mail já pertence a uma conta.");
                    return false;
                }
                else if (!await PodeEnviarAsync(conta.Id, FinalidadeDoToken.ConfirmacaoDeEmail, agora, ct))
                {
                    return false;
                }
                else
                {
                    log.LogInformation("Cadastro público repetido para a conta pendente {ContaId}: senha e links substituídos.", conta.Id);
                }

                conta.PasswordHash = hash;
                conta.SecurityStamp = NovoStamp();
                conta.AccessFailedCount = 0;
                conta.LockoutEnd = null;
                await EmitirAsync(conta, FinalidadeDoToken.ConfirmacaoDeEmail, normalizado, email, dados, agora, ct);
                return true;
            }, ct);
        }
        catch (DbUpdateException e) when (EhUnico(e))
        {
            // Outro cadastro com o mesmo e-mail venceu a corrida: a resposta pública é a mesma.
            log.LogInformation("Cadastro público concorrente para o mesmo e-mail; mantida a primeira conta.");
        }

        return null;
    }

    /// <summary>Reenvia a confirmação a uma conta pendente. Sempre aceito para quem pergunta.</summary>
    public async Task<bool> ReenviarConfirmacaoAsync(string? emailInformado, CancellationToken ct)
    {
        if (DadosPessoais.NormalizarEmail(emailInformado) is not { } email)
        {
            return false;
        }

        var normalizado = email.ToUpperInvariant();
        await EmTransacaoAsync(normalizado, async agora =>
        {
            var conta = await contexto.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalizado, ct);
            if (conta is null || !Pendente(conta) || !await PodeEnviarAsync(conta.Id, FinalidadeDoToken.ConfirmacaoDeEmail, agora, ct))
            {
                return false;
            }

            // Os dados opcionais do cadastro seguem para o novo link.
            var anterior = await contexto.TokensDeConta
                .Where(t => t.PessoaId == conta.Id && t.Finalidade == FinalidadeDoToken.ConfirmacaoDeEmail && t.ConsumidoEm == null)
                .OrderByDescending(t => t.CriadoEm)
                .Select(t => t.DadosProtegidos)
                .FirstOrDefaultAsync(ct);
            var dados = anterior is null ? null : Abrir(anterior);
            await EmitirAsync(conta, FinalidadeDoToken.ConfirmacaoDeEmail, normalizado, conta.Email!, dados, agora, ct);
            log.LogInformation("Confirmação reenviada para a conta {ContaId}.", conta.Id);
            return true;
        }, ct);
        return true;
    }

    // -------------------------------------------------------------- confirmação

    /// <summary>Situação do link, sem consumir nada.</summary>
    public async Task<SituacaoDoLink> SituacaoAsync(string? token, string finalidade, CancellationToken ct)
    {
        if (TokensDeConta.Hash(token) is not { } hash || !FinalidadeDoToken.Existe(finalidade))
        {
            return SituacaoDoLink.Invalido;
        }

        var registro = await contexto.TokensDeConta.AsNoTracking().SingleOrDefaultAsync(t => t.Hash == hash, ct);
        var finalidadeAceita = registro?.Finalidade == finalidade
            || (finalidade == FinalidadeDoToken.ConfirmacaoDeEmail && registro?.Finalidade == FinalidadeDoToken.AssociacaoDeEmail);
        if (registro is null || !finalidadeAceita || registro.ConsumidoEm is not null || registro.InvalidadoEm is not null)
        {
            return SituacaoDoLink.Invalido;
        }

        return relogio.GetUtcNow() >= registro.ExpiraEm ? SituacaoDoLink.Expirado : SituacaoDoLink.Valido;
    }

    /// <summary>
    /// Confirma o e-mail (cadastro ou associação) com o link e a senha da conta. Não cria sessão: a pessoa entra depois.
    /// </summary>
    public async Task<ResultadoDoToken> ConfirmarEmailAsync(string? token, string? senha, CancellationToken ct)
    {
        if (TokensDeConta.Hash(token) is not { } hash || senha is not { Length: > 0 and <= PoliticaDeSenha.Maximo })
        {
            return ResultadoDoToken.Invalido;
        }

        DadosPendentes? dados = null;
        Guid contaId = default;
        var resultado = ResultadoDoToken.Invalido;
        try
        {
            await EmTransacaoAsync(null, async agora =>
            {
                var registro = await TravarAsync(hash, ct);
                if (registro is null || registro.Finalidade is not (FinalidadeDoToken.ConfirmacaoDeEmail or FinalidadeDoToken.AssociacaoDeEmail))
                {
                    return false;
                }

                if (agora >= registro.ExpiraEm)
                {
                    resultado = ResultadoDoToken.Expirado;
                    return false;
                }

                var conta = await contexto.Users.SingleOrDefaultAsync(u => u.Id == registro.PessoaId, ct);
                var associacao = registro.Finalidade == FinalidadeDoToken.AssociacaoDeEmail;
                var coerente = conta is { Estado: EstadoConta.Ativa } && (associacao
                    ? !conta.TemEmailReal
                    : !conta.EmailConfirmed && conta.NormalizedEmail == registro.EmailNormalizado);
                if (!coerente)
                {
                    registro.InvalidadoEm = agora;
                    return true;
                }

                if (!HashDeSenha.Confere(senha, conta!.PasswordHash))
                {
                    registro.Tentativas++;
                    if (registro.Tentativas >= opcoes.TentativasPorLink)
                    {
                        registro.InvalidadoEm = agora;
                    }

                    log.LogInformation("Confirmação de e-mail recusada: senha incorreta ({Tentativas} de {Maximo}).", registro.Tentativas, opcoes.TentativasPorLink);
                    resultado = ResultadoDoToken.SenhaIncorreta;
                    return true;
                }

                registro.ConsumidoEm = agora;
                await InvalidarAbertosAsync(conta.Id, registro.Finalidade, agora, registro.Id, ct);
                dados = registro.DadosProtegidos is null ? null : Abrir(registro.DadosProtegidos);

                if (associacao)
                {
                    if (dados?.Email is not { } novo || novo.ToUpperInvariant() != registro.EmailNormalizado)
                    {
                        registro.ConsumidoEm = null;
                        registro.InvalidadoEm = agora;
                        return true;
                    }

                    conta.Email = novo;
                    conta.NormalizedEmail = registro.EmailNormalizado;
                }
                else if (dados?.Cpf is { } cpf)
                {
                    // O CPF só passa a valer para o acesso se ninguém mais o usa; senão, fica de fora (a pessoa pode
                    // informá-lo depois no perfil).
                    var indice = contas.Indice(cpf);
                    if (await contexto.Users.AnyAsync(u => u.CpfIndice == indice, ct))
                    {
                        dados = dados with { Cpf = null };
                        log.LogInformation("Confirmação da conta {ContaId}: CPF informado já está em uso e não foi associado.", conta.Id);
                    }
                    else
                    {
                        conta.CpfIndice = indice;
                    }
                }

                conta.EmailConfirmed = true;
                contaId = conta.Id;
                resultado = ResultadoDoToken.Feito;
                return true;
            }, ct);
        }
        catch (DbUpdateException e) when (EhUnico(e))
        {
            // E-mail ou CPF tomado por outra conta no mesmo instante: nada foi gravado.
            log.LogInformation("Confirmação de e-mail desfeita: e-mail ou CPF associado a outra conta durante a operação.");
            return ResultadoDoToken.Invalido;
        }

        if (resultado == ResultadoDoToken.Feito)
        {
            log.LogInformation("E-mail da conta {ContaId} confirmado.", contaId);
            if (dados is { Nome: not null })
            {
                await CriarPerfilAsync(contaId, dados, ct);
            }
        }
        else if (resultado == ResultadoDoToken.Expirado)
        {
            log.LogInformation("Confirmação de e-mail recusada: link expirado.");
        }

        return resultado;
    }

    // ------------------------------------------------------------- recuperação

    /// <summary>
    /// Pede a redefinição de senha. Só contas ativas com e-mail confirmado recebem o link, sempre no endereço já gravado
    /// na conta. Para quem pergunta, a resposta é sempre a mesma.
    /// </summary>
    public async Task<bool> SolicitarRedefinicaoAsync(string? emailInformado, CancellationToken ct)
    {
        if (DadosPessoais.NormalizarEmail(emailInformado) is not { } email)
        {
            return false;
        }

        var normalizado = email.ToUpperInvariant();
        await EmTransacaoAsync(normalizado, async agora =>
        {
            var conta = await contexto.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalizado, ct);
            if (conta is not { Estado: EstadoConta.Ativa, EmailConfirmed: true } || !conta.TemEmailReal)
            {
                log.LogInformation("Recuperação de senha solicitada sem conta elegível.");
                return false;
            }

            if (!await PodeEnviarAsync(conta.Id, FinalidadeDoToken.RedefinicaoDeSenha, agora, ct))
            {
                return false;
            }

            await EmitirAsync(conta, FinalidadeDoToken.RedefinicaoDeSenha, normalizado, conta.Email!, null, agora, ct);
            log.LogInformation("Recuperação de senha solicitada para a conta {ContaId}.", conta.Id);
            return true;
        }, ct);
        return true;
    }

    /// <summary>
    /// Redefine a senha com o link. Troca o hash e o security stamp, consome o link, invalida os outros, encerra todas as
    /// sessões e enfileira o aviso de senha alterada, tudo na mesma transação. Não autentica ninguém.
    /// </summary>
    /// <returns>Resultado e, quando a senha nova é recusada, o requisito que faltou.</returns>
    public async Task<(ResultadoDoToken Resultado, string? Requisito)> RedefinirSenhaAsync(string? token, string? novaSenha, CancellationToken ct)
    {
        if (TokensDeConta.Hash(token) is not { } hash)
        {
            return (ResultadoDoToken.Invalido, null);
        }

        var resultado = ResultadoDoToken.Invalido;
        string? requisito = null;
        Guid contaId = default;
        await EmTransacaoAsync(null, async agora =>
        {
            var registro = await TravarAsync(hash, ct);
            if (registro is not { Finalidade: FinalidadeDoToken.RedefinicaoDeSenha })
            {
                return false;
            }

            if (agora >= registro.ExpiraEm)
            {
                resultado = ResultadoDoToken.Expirado;
                return false;
            }

            var conta = await contexto.Users.SingleOrDefaultAsync(u => u.Id == registro.PessoaId, ct);
            if (conta is not { Estado: EstadoConta.Ativa, EmailConfirmed: true } || conta.NormalizedEmail != registro.EmailNormalizado)
            {
                registro.InvalidadoEm = agora;
                return true;
            }

            // A senha recusada não consome o link: a pessoa pode tentar outra.
            requisito = PoliticaDeSenha.Recusa(novaSenha, null, conta.Email)
                ?? (contas.SenhaEhOCpf(novaSenha!, conta.CpfIndice) ? PoliticaDeSenha.DadosPessoais : null)
                ?? (HashDeSenha.Confere(novaSenha!, conta.PasswordHash) ? "igual_a_atual" : null);
            if (requisito is not null)
            {
                return false;
            }

            conta.PasswordHash = HashDeSenha.Gerar(novaSenha!);
            conta.SecurityStamp = NovoStamp();
            conta.AccessFailedCount = 0;
            conta.LockoutEnd = null;
            conta.TrocarSenha = false;
            registro.ConsumidoEm = agora;
            await InvalidarAbertosAsync(conta.Id, FinalidadeDoToken.RedefinicaoDeSenha, agora, registro.Id, ct);
            await contexto.SaveChangesAsync(ct);
            var revogadas = await sessoes.RevogarTodasAsync(contexto, conta.Id, agora, ct);
            await fila.EnfileirarAsync(contexto, ModelosDeEmail.SenhaAlterada, conta.Id, new ConteudoDaFila(conta.Email!, null, null, 0), agora.AddDays(1), ct);
            log.LogInformation("Senha da conta {ContaId} redefinida por link; {Sessoes} sessões encerradas.", conta.Id, revogadas);
            contaId = conta.Id;
            resultado = ResultadoDoToken.Feito;
            return true;
        }, ct);

        if (resultado == ResultadoDoToken.Expirado)
        {
            log.LogInformation("Redefinição de senha recusada: link expirado.");
        }

        return (requisito is null ? resultado : ResultadoDoToken.Invalido, requisito);
    }

    /// <summary>Aviso de senha alterada para quem trocou a própria senha (só contas com e-mail confirmado).</summary>
    public async Task AvisarSenhaAlteradaAsync(Guid pessoaId, CancellationToken ct)
    {
        await EmTransacaoAsync(null, async agora =>
        {
            var conta = await contexto.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == pessoaId, ct);
            if (conta is not { EmailConfirmed: true } || !conta.TemEmailReal)
            {
                return false;
            }

            return await fila.EnfileirarAsync(contexto, ModelosDeEmail.SenhaAlterada, conta.Id, new ConteudoDaFila(conta.Email!, null, null, 0), agora.AddDays(1), ct);
        }, ct);
    }

    // ---------------------------------------------------------------- associação

    /// <summary>
    /// Conta antiga (sem e-mail) pede para associar um e-mail ao acesso. Exige a senha atual. O link vai para o novo
    /// endereço; nada muda na conta até a confirmação. Devolve <c>senha_incorreta</c>, <c>ja_tem_email</c>,
    /// <c>email_invalido</c> ou nulo (aceito — inclusive quando o endereço já é de outra conta, sem revelar isso).
    /// </summary>
    public async Task<string?> SolicitarAssociacaoAsync(Guid pessoaId, string? emailInformado, string? senhaAtual, CancellationToken ct)
    {
        if (DadosPessoais.NormalizarEmail(emailInformado) is not { } email)
        {
            return "email_invalido";
        }

        var conta = await contexto.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == pessoaId, ct);
        if (conta is null || senhaAtual is not { Length: > 0 and <= PoliticaDeSenha.Maximo } || !HashDeSenha.Confere(senhaAtual, conta.PasswordHash))
        {
            return "senha_incorreta";
        }

        if (conta.TemEmailReal)
        {
            return "ja_tem_email";
        }

        var normalizado = email.ToUpperInvariant();
        await EmTransacaoAsync(normalizado, async agora =>
        {
            if (await contexto.Users.AnyAsync(u => u.NormalizedEmail == normalizado, ct))
            {
                log.LogInformation("Associação de e-mail da conta {ContaId} ignorada: endereço já usado por outra conta.", pessoaId);
                return false;
            }

            if (!await PodeEnviarAsync(pessoaId, FinalidadeDoToken.AssociacaoDeEmail, agora, ct))
            {
                return false;
            }

            var nome = (await perfis.ObterAsync(pessoaId, ct)).Nome;
            var tracked = await contexto.Users.SingleAsync(u => u.Id == pessoaId, ct);
            await EmitirAsync(tracked, FinalidadeDoToken.AssociacaoDeEmail, normalizado, email, new DadosPendentes(nome, null, null, null, null, email), agora, ct);
            log.LogInformation("Associação de e-mail solicitada pela conta {ContaId}.", pessoaId);
            return true;
        }, ct);
        return null;
    }

    // ------------------------------------------------------------------ apoio

    /// <summary>Conta do cadastro público que ainda não confirmou o e-mail.</summary>
    private static bool Pendente(UsuarioWaca conta) =>
        !conta.EmailConfirmed && conta.TemEmailReal && conta.CriadaPor is null && conta.Estado == EstadoConta.Ativa && conta.CpfIndice is null;

    /// <summary>Intervalo mínimo e cota por hora, contados pelas próprias linhas de tokens.</summary>
    private async Task<bool> PodeEnviarAsync(Guid pessoaId, string finalidade, DateTimeOffset agora, CancellationToken ct)
    {
        var umaHora = agora.AddHours(-1);
        var recentes = await contexto.TokensDeConta
            .Where(t => t.PessoaId == pessoaId && t.Finalidade == finalidade && t.CriadoEm > umaHora)
            .Select(t => t.CriadoEm)
            .ToListAsync(ct);
        if (recentes.Count >= opcoes.EnviosPorHora || recentes.Any(c => agora - c < opcoes.IntervaloEntreEnvios))
        {
            log.LogInformation("Limite de envio atingido para a conta {ContaId} ({Finalidade}).", pessoaId, finalidade);
            return false;
        }

        return true;
    }

    /// <summary>Invalida os links abertos da finalidade, grava o novo (só o hash) e enfileira o e-mail.</summary>
    private async Task EmitirAsync(UsuarioWaca conta, string finalidade, string normalizado, string destino, DadosPendentes? dados, DateTimeOffset agora, CancellationToken ct)
    {
        await InvalidarAbertosAsync(conta.Id, finalidade, agora, null, ct);
        var validade = finalidade == FinalidadeDoToken.RedefinicaoDeSenha ? opcoesDeEmail.ValidadeDaRedefinicao : opcoesDeEmail.ValidadeDaConfirmacao;
        var (token, hash) = TokensDeConta.Gerar();
        var registro = new TokenDeContaRegistro
        {
            Id = Guid.CreateVersion7(agora),
            PessoaId = conta.Id,
            Finalidade = finalidade,
            Hash = hash,
            EmailNormalizado = normalizado,
            CriadoEm = agora,
            ExpiraEm = agora + validade,
            DadosProtegidos = dados is null ? null : _protetor.Protect(JsonSerializer.Serialize(dados)),
        };
        contexto.TokensDeConta.Add(registro);

        var (modelo, rota) = finalidade switch
        {
            FinalidadeDoToken.RedefinicaoDeSenha => (ModelosDeEmail.Redefinicao, "redefinir-senha"),
            FinalidadeDoToken.AssociacaoDeEmail => (ModelosDeEmail.Associacao, "confirmar-email"),
            _ => (ModelosDeEmail.Confirmacao, "confirmar-email"),
        };
        var conteudo = new ConteudoDaFila(destino, dados?.Nome, opcoesDeEmail.Link(rota, token), (int)validade.TotalMinutes);
        await fila.EnfileirarAsync(contexto, modelo, conta.Id, conteudo, registro.ExpiraEm, ct);
    }

    private Task InvalidarAbertosAsync(Guid pessoaId, string finalidade, DateTimeOffset agora, Guid? exceto, CancellationToken ct) =>
        contexto.TokensDeConta
            .Where(t => t.PessoaId == pessoaId && t.Finalidade == finalidade && t.ConsumidoEm == null && t.InvalidadoEm == null && t.Id != exceto)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.InvalidadoEm, agora), ct);

    /// <summary>Linha do token travada para esta transação; nula se não existe ou já foi usada/invalidada.</summary>
    private async Task<TokenDeContaRegistro?> TravarAsync(byte[] hash, CancellationToken ct) =>
        await contexto.TokensDeConta
            .FromSqlInterpolated($"SELECT * FROM identidade.tokens_de_conta WHERE hash = {hash} AND consumido_em IS NULL AND invalidado_em IS NULL FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    /// <summary>
    /// Executa <paramref name="acao"/> em uma transação, serializada por e-mail quando informado (advisory lock).
    /// Se a ação devolve verdadeiro, salva e confirma; senão, confirma só o que já foi gravado com ExecuteUpdate.
    /// </summary>
    private async Task EmTransacaoAsync(string? emailNormalizado, Func<DateTimeOffset, Task<bool>> acao, CancellationToken ct)
    {
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);
        try
        {
            if (emailNormalizado is not null)
            {
                var chave = "waca:conta:" + emailNormalizado;
                await contexto.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({chave}, 0))", ct);
            }

            var agora = relogio.GetUtcNow();
            if (await acao(agora))
            {
                await contexto.SaveChangesAsync(ct);
            }

            await transacao.CommitAsync(ct);
        }
        finally
        {
            contexto.ChangeTracker.Clear();
        }

        fila.Avisar();
    }

    /// <summary>Cria o perfil com os dados do cadastro, depois da confirmação. Falha aqui não desfaz a confirmação.</summary>
    private async Task CriarPerfilAsync(Guid contaId, DadosPendentes dados, CancellationToken ct)
    {
        try
        {
            await perfis.SalvarAsync(contaId, new DadosDoPerfil(dados.Nome, dados.Telefone, dados.Cpf, null, Apelido: dados.Nome), ct);
            if (dados.TipoPix is not null && dados.Pix is not null && Enum.TryParse<TipoDeChavePix>(dados.TipoPix, out var tipo))
            {
                await perfis.AdicionarChaveAsync(contaId, new ChavePixDoPerfil(Guid.CreateVersion7(relogio.GetUtcNow()), tipo, dados.Pix), MeuPerfilCasosDeUso.MaximoDeChavesPix, ct);
            }
        }
        catch (Exception falha) when (falha is DbUpdateException or InvalidOperationException or NpgsqlException)
        {
            log.LogError("Perfil da conta {ContaId} não foi criado após a confirmação ({TipoDaFalha}); a pessoa pode completá-lo depois.", contaId, falha.GetType().Name);
        }
    }

    private DadosPendentes? Abrir(string protegido)
    {
        try
        {
            return JsonSerializer.Deserialize<DadosPendentes>(_protetor.Unprotect(protegido));
        }
        catch (Exception e) when (e is CryptographicException or JsonException)
        {
            return null;
        }
    }

    private static string NovoStamp() => Convert.ToHexString(RandomNumberGenerator.GetBytes(20));

    private static bool EhUnico(DbUpdateException e) => e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    /// <summary>O que só passa a valer com a confirmação. Guardado cifrado no token.</summary>
    private sealed record DadosPendentes(string? Nome, string? Cpf, string? Telefone, string? TipoPix, string? Pix, string? Email)
    {
        public override string ToString() => nameof(DadosPendentes);
    }
}
