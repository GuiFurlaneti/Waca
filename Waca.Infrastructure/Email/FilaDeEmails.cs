using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Identidade.Contas;

namespace Waca.Infrastructure.Email;

/// <summary>
/// Fila persistida (outbox) dos e-mails de conta, em <c>identidade.emails_pendentes</c>. Quem enfileira grava na
/// própria transação; o <see cref="ProcessadorDeEmails"/> envia depois. Assim a resposta HTTP não espera o provedor
/// (nem revela, pela demora, se havia conta) e nenhum e-mail se perde por reinício do servidor.
/// </summary>
public sealed class FilaDeEmails(IDataProtectionProvider protecao, OpcoesDeEmail opcoes, TimeProvider relogio, ILogger<FilaDeEmails> log)
{
    internal const string Proposito = "Waca.Email.Fila.v1";

    private readonly IDataProtector _protetor = protecao.CreateProtector(Proposito);

    /// <summary>Sinal para o processador acordar logo depois de um commit.</summary>
    public event Action? Enfileirado;

    /// <summary>
    /// Acrescenta um e-mail na transação aberta do chamador (não salva). Devolve falso, sem enfileirar, quando o teto
    /// diário foi atingido: a resposta pública continua a mesma.
    /// </summary>
    internal async Task<bool> EnfileirarAsync(
        WacaIdentidadeDbContext contexto,
        string modelo,
        Guid? pessoaId,
        ConteudoDaFila conteudo,
        DateTimeOffset enviarAte,
        CancellationToken ct)
    {
        if (!opcoes.TemProvedor)
        {
            return false;
        }

        var agora = relogio.GetUtcNow();
        var desde = agora.AddDays(-1);
        if (await contexto.EmailsPendentes.CountAsync(e => e.CriadoEm > desde, ct) >= opcoes.LimiteDiario)
        {
            log.LogWarning("Teto diário de e-mails atingido; o e-mail {Modelo} não foi enfileirado.", modelo);
            return false;
        }

        contexto.EmailsPendentes.Add(new EmailPendenteRegistro
        {
            Id = Guid.CreateVersion7(agora),
            Modelo = modelo,
            PessoaId = pessoaId,
            ConteudoProtegido = _protetor.Protect(JsonSerializer.Serialize(conteudo)),
            CriadoEm = agora,
            EnviarAte = enviarAte,
            ProximaTentativaEm = agora,
        });
        return true;
    }

    /// <summary>Chamado depois do commit.</summary>
    public void Avisar() => Enfileirado?.Invoke();

    internal ConteudoDaFila? Abrir(string protegido)
    {
        try
        {
            return JsonSerializer.Deserialize<ConteudoDaFila>(_protetor.Unprotect(protegido));
        }
        catch (Exception e) when (e is CryptographicException or JsonException)
        {
            return null;
        }
    }
}

/// <summary>O que o e-mail precisa para ser montado. Só existe cifrado no banco.</summary>
internal sealed record ConteudoDaFila(string Para, string? Nome, string? Link, int ValidadeEmMinutos)
{
    public override string ToString() => nameof(ConteudoDaFila);
}

/// <summary>
/// Envia os e-mails da fila, um por vez, com <c>FOR UPDATE SKIP LOCKED</c> (mais de uma instância não pega a mesma
/// linha). Falha transitória: nova tentativa com espera crescente, até 5. Falha permanente ou prazo vencido: descarta.
/// A chave de idempotência é o id da linha, a mesma em todas as tentativas.
/// </summary>
public sealed class ProcessadorDeEmails(
    IDbContextFactory<WacaIdentidadeDbContext> fabrica,
    FilaDeEmails fila,
    IRemetenteDeEmail remetente,
    OpcoesDeEmail opcoes,
    TimeProvider relogio,
    ILogger<ProcessadorDeEmails> log)
{
    public const int MaximoDeTentativas = 5;
    public static readonly TimeSpan Retencao = TimeSpan.FromDays(7);

    /// <summary>Processa o que estiver vencido na fila. Devolve quantas linhas foram tratadas.</summary>
    public async Task<int> ProcessarAsync(CancellationToken ct, int maximo = 20)
    {
        var tratadas = 0;
        while (tratadas < maximo && await ProcessarUmAsync(ct))
        {
            tratadas++;
        }

        return tratadas;
    }

    private async Task<bool> ProcessarUmAsync(CancellationToken ct)
    {
        await using var contexto = await fabrica.CreateDbContextAsync(ct);
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);
        var agora = relogio.GetUtcNow();
        var linha = await contexto.EmailsPendentes
            .FromSqlInterpolated($"""
                SELECT * FROM identidade.emails_pendentes
                WHERE enviado_em IS NULL AND descartado_em IS NULL AND proxima_tentativa_em <= {agora}
                ORDER BY proxima_tentativa_em
                LIMIT 1
                FOR UPDATE SKIP LOCKED
                """)
            .SingleOrDefaultAsync(ct);
        if (linha is null)
        {
            return false;
        }

        var conteudo = linha.ConteudoProtegido is null ? null : fila.Abrir(linha.ConteudoProtegido);
        if (agora >= linha.EnviarAte || conteudo is null)
        {
            Descartar(linha, agora, conteudo is null ? "conteudo_ilegivel" : "prazo_vencido");
            await contexto.SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
            log.LogWarning("E-mail {EmailId} ({Modelo}) descartado: {Motivo}.", linha.Id, linha.Modelo, linha.UltimoErro);
            return true;
        }

        var mensagem = Montar(linha.Modelo, conteudo, linha.Id);
        var resultado = mensagem is null ? ResultadoDoEnvio.Permanente("modelo_desconhecido") : await remetente.EnviarAsync(mensagem, ct);
        linha.Tentativas++;
        switch (resultado.Situacao)
        {
            case SituacaoDoEnvio.Aceito:
                linha.EnviadoEm = agora;
                linha.IdNoProvedor = resultado.IdNoProvedor is { Length: <= 100 } id ? id : null;
                linha.ConteudoProtegido = null;
                linha.UltimoErro = null;
                log.LogInformation("E-mail {EmailId} ({Modelo}) aceito pelo provedor.", linha.Id, linha.Modelo);
                break;
            case SituacaoDoEnvio.Transitoria when linha.Tentativas < MaximoDeTentativas:
                linha.UltimoErro = resultado.Motivo;
                linha.ProximaTentativaEm = agora + TimeSpan.FromSeconds(30 * Math.Pow(2, linha.Tentativas - 1));
                log.LogWarning("E-mail {EmailId} ({Modelo}): falha transitória {Motivo}, nova tentativa agendada.", linha.Id, linha.Modelo, resultado.Motivo);
                break;
            default:
                Descartar(linha, agora, resultado.Motivo ?? "falha");
                log.LogError("E-mail {EmailId} ({Modelo}) não enviado: {Motivo}.", linha.Id, linha.Modelo, resultado.Motivo);
                break;
        }

        await contexto.SaveChangesAsync(CancellationToken.None);
        await transacao.CommitAsync(CancellationToken.None);
        return true;
    }

    /// <summary>
    /// Remove o que já não serve: linhas da fila e tokens vencidos há mais que a retenção. Contas não são apagadas.
    /// </summary>
    public async Task LimparAsync(CancellationToken ct)
    {
        await using var contexto = await fabrica.CreateDbContextAsync(ct);
        var limite = relogio.GetUtcNow() - Retencao;
        var emails = await contexto.EmailsPendentes.Where(e => e.CriadoEm < limite).ExecuteDeleteAsync(ct);
        var tokens = await contexto.TokensDeConta.Where(t => t.ExpiraEm < limite).ExecuteDeleteAsync(ct);
        if (emails + tokens > 0)
        {
            log.LogInformation("Limpeza: {Emails} e-mails e {Tokens} tokens antigos removidos.", emails, tokens);
        }
    }

    private MensagemDeEmail? Montar(string modelo, ConteudoDaFila c, Guid id)
    {
        var validade = TimeSpan.FromMinutes(c.ValidadeEmMinutos);
        ConteudoDeEmail? conteudo = modelo switch
        {
            ModelosDeEmail.Confirmacao when c.Link is not null => ModelosDeEmail.DeConfirmacao(c.Nome, c.Link, validade),
            ModelosDeEmail.Redefinicao when c.Link is not null => ModelosDeEmail.DeRedefinicao(c.Link, validade),
            ModelosDeEmail.Associacao when c.Link is not null => ModelosDeEmail.DeAssociacao(c.Nome, c.Link, validade),
            ModelosDeEmail.SenhaAlterada => ModelosDeEmail.DeSenhaAlterada(opcoes.Suporte),
            _ => null,
        };
        return conteudo is null ? null : new MensagemDeEmail(c.Para, conteudo.Assunto, conteudo.Html, conteudo.Texto, $"waca-{id:N}");
    }

    private static void Descartar(EmailPendenteRegistro linha, DateTimeOffset agora, string motivo)
    {
        linha.DescartadoEm = agora;
        linha.ConteudoProtegido = null;
        linha.UltimoErro = motivo.Length > 40 ? motivo[..40] : motivo;
    }
}
