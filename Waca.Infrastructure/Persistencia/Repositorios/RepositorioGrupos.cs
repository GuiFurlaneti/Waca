using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using Waca.Application.Grupos;
using Waca.Application.Pagamentos;
using Waca.Application.Rats;
using Waca.Domain.Participacoes;
using Waca.Domain.Rats;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Repositorios;

/// <summary>Listas paginadas no banco, saídas e pendências. Nenhum registro financeiro é apagado.</summary>
public sealed class RepositorioGrupos(WacaDbContext contexto) : IRepositorioGrupos
{
    // Total combinado de uma Waquinha (o grupo é "g"): cotas ativas, o que quem saiu já pagou e as pendências em aberto.
    // A lista e o topo da tela usam esta mesma conta.
    internal const string CombinadoDaWaquinha = """
        ((SELECT coalesce(sum(p.cota), 0) FROM participacoes p WHERE p.vaquinha_id = g.id AND p.saiu_em IS NULL)
        + (SELECT coalesce(sum(x.valor), 0) FROM pagamentos x JOIN participacoes p ON p.id = x.participacao_id
           WHERE p.vaquinha_id = g.id AND p.saiu_em IS NOT NULL AND x.status = 'Confirmado' AND x.excluido_em IS NULL)
        + (SELECT coalesce(sum(y.valor), 0) FROM pendencias y WHERE y.grupo_id = g.id AND y.decisao IS NULL))
        """;

    // Waquinhas e Rats ativos da pessoa (Acertos têm tela e consulta próprias), filtrados, ordenados e paginados pelo PostgreSQL.
    // A data da última atualização é calculada só sobre os grupos dela.
    private const string Lista = """
        WITH waquinhas AS (
            SELECT v.id, v.nome, v.organizador_id = @pessoa OR EXISTS (SELECT 1 FROM administradores_de_grupo ad WHERE ad.grupo_id = v.id AND ad.pessoa_id = @pessoa) AS sou_criador, v.criada_em
            FROM vaquinhas v
            WHERE (v.organizador_id = @pessoa
               OR EXISTS (SELECT 1 FROM participacoes p WHERE p.vaquinha_id = v.id AND p.pessoa_id = @pessoa AND p.saiu_em IS NULL))
              AND NOT EXISTS (SELECT 1 FROM exclusoes_de_grupo x WHERE x.grupo_id = v.id)
        ), grupos AS (
            SELECT 'waquinha' AS tipo, w.id, w.nome, w.sou_criador,
                GREATEST(
                    w.criada_em,
                    (SELECT max(GREATEST(p.ativada_em, p.saiu_em)) FROM participacoes p WHERE p.vaquinha_id = w.id),
                    (SELECT max(GREATEST(g.declarado_em, g.decidido_em, g.excluido_em)) FROM pagamentos g JOIN participacoes p ON p.id = g.participacao_id WHERE p.vaquinha_id = w.id),
                    (SELECT max(a.alterado_em) FROM alteracoes_cota a JOIN participacoes p ON p.id = a.participacao_id WHERE p.vaquinha_id = w.id),
                    (SELECT max(GREATEST(x.criada_em, x.decidida_em)) FROM pendencias x WHERE x.grupo_id = w.id),
                    (SELECT max(ed.em) FROM edicoes_de_grupo ed WHERE ed.grupo_id = w.id)
                ) AS atualizado_em
            FROM waquinhas w
            UNION ALL
            SELECT 'rats', r.id, r.nome, r.criado_por = @pessoa OR EXISTS (SELECT 1 FROM administradores_de_grupo ad WHERE ad.grupo_id = r.id AND ad.pessoa_id = @pessoa),
                GREATEST(
                    r.criado_em,
                    (SELECT max(GREATEST(m.entrou_em, m.saiu_em)) FROM rats_membros m WHERE m.rats_id = r.id),
                    (SELECT max(o.criada_em) FROM rats_operacoes o WHERE o.rats_id = r.id),
                    (SELECT max(ed.em) FROM edicoes_de_grupo ed WHERE ed.grupo_id = r.id)
                )
            FROM rats r
            JOIN rats_membros eu ON eu.rats_id = r.id AND eu.pessoa_id = @pessoa AND eu.saiu_em IS NULL
            WHERE NOT EXISTS (SELECT 1 FROM exclusoes_de_grupo x WHERE x.grupo_id = r.id)
        ), filtrados AS (
            SELECT * FROM grupos WHERE (@busca IS NULL OR nome ILIKE @busca ESCAPE '\') AND (@tipo IS NULL OR tipo = @tipo)
        )
        """;

    public async Task<Pagina<GrupoNaLista>> ListarAsync(Guid pessoaId, string? busca, OrdemDeGrupos ordem, Paginacao paginacao, CancellationToken ct, string? tipo = null)
    {
        // Só textos fixos entram na consulta; o que vem da pessoa vai por parâmetro.
        var (por, porNaPagina) = ordem switch
        {
            OrdemDeGrupos.Antigos => ("atualizado_em ASC, id ASC", "g.atualizado_em ASC, g.id ASC"),
            OrdemDeGrupos.NomeCrescente => ("lower(nome) ASC, id ASC", "lower(g.nome) ASC, g.id ASC"),
            OrdemDeGrupos.NomeDecrescente => ("lower(nome) DESC, id DESC", "lower(g.nome) DESC, g.id DESC"),
            _ => ("atualizado_em DESC, id DESC", "g.atualizado_em DESC, g.id DESC"),
        };
        NpgsqlParameter[] Parametros() =>
        [
            new("pessoa", pessoaId),
            new("busca", NpgsqlDbType.Text) { Value = string.IsNullOrWhiteSpace(busca) ? DBNull.Value : Busca.Padrao(busca) },
            new("tipo", NpgsqlDbType.Text) { Value = (object?)tipo ?? DBNull.Value },
            new("tamanho", paginacao.Tamanho),
            new("pular", paginacao.Pular),
        ];

        var total = (await contexto.Database.SqlQueryRaw<int>(Lista + " SELECT count(*)::int AS \"Value\" FROM filtrados", Parametros()).ToListAsync(ct))[0];

        var sql = Lista + $"""
            , pagina AS (SELECT * FROM filtrados ORDER BY {por} LIMIT @tamanho OFFSET @pular)
            SELECT g.tipo AS "Tipo", g.id AS "Id", g.nome AS "Nome", g.sou_criador AS "SouCriador",
                EXISTS (SELECT 1 FROM detalhes_vaquinha d WHERE d.vaquinha_id = g.id AND d.imagem_tipo IS NOT NULL) OR EXISTS (SELECT 1 FROM detalhes_rats dr WHERE dr.rats_id = g.id AND dr.imagem IS NOT NULL) AS "TemImagem",
                g.atualizado_em AS "AtualizadoEm",
                CASE WHEN g.tipo = 'rats'
                    THEN (SELECT count(*)::int FROM rats_membros m WHERE m.rats_id = g.id AND m.saiu_em IS NULL)
                    ELSE (SELECT count(*)::int + 1 FROM participacoes p JOIN vaquinhas v ON v.id = p.vaquinha_id
                          WHERE p.vaquinha_id = g.id AND p.saiu_em IS NULL AND p.pessoa_id <> v.organizador_id)
                END AS "Participantes",
                CASE WHEN g.tipo = 'waquinha' THEN
                    (SELECT coalesce(sum(x.valor), 0) FROM pagamentos x JOIN participacoes p ON p.id = x.participacao_id
                     WHERE p.vaquinha_id = g.id AND x.status = 'Confirmado' AND x.excluido_em IS NULL)
                END AS "Arrecadado",
                CASE WHEN g.tipo = 'waquinha' THEN {CombinadoDaWaquinha} END AS "Combinado",
                (SELECT p.cota - coalesce((SELECT sum(x.valor) FROM pagamentos x WHERE x.participacao_id = p.id AND x.status = 'Confirmado' AND x.excluido_em IS NULL), 0)
                 FROM participacoes p WHERE g.tipo = 'waquinha' AND p.vaquinha_id = g.id AND p.pessoa_id = @pessoa AND p.saiu_em IS NULL) AS "APagar",
                CASE WHEN g.tipo = 'rats' THEN
                    (SELECT coalesce(sum(l.variacao), 0) FROM rats_lancamentos l WHERE l.rats_id = g.id AND l.pessoa_id = @pessoa)
                END AS "Saldo",
                CASE WHEN g.tipo = 'rats' THEN
                    (SELECT coalesce(sum(o.valor), 0) FROM rats_operacoes o WHERE o.rats_id = g.id AND o.tipo = 'Despesa'
                       AND NOT EXISTS (SELECT 1 FROM rats_operacoes e WHERE e.estorna_id = o.id))
                END AS "Despesas",
                CASE WHEN g.tipo = 'rats' OR g.sou_criador
                    THEN (SELECT count(*)::int FROM pendencias y WHERE y.grupo_id = g.id AND y.decisao IS NULL)
                    ELSE 0
                END AS "Pendencias"
            FROM pagina g
            ORDER BY {porNaPagina}
            """;
        var itens = await contexto.Database.SqlQueryRaw<GrupoNaLista>(sql, Parametros()).ToListAsync(ct);
        return new Pagina<GrupoNaLista>(itens, paginacao.Pagina, paginacao.Tamanho, total);
    }

    private const string SqlEmComum = """
        WITH vinculos AS (
            SELECT 'waquinha' AS tipo, v.id, v.nome, v.organizador_id AS criador, v.organizador_id AS pessoa FROM vaquinhas v
            UNION
            SELECT 'waquinha', v.id, v.nome, v.organizador_id, p.pessoa_id
            FROM vaquinhas v JOIN participacoes p ON p.vaquinha_id = v.id AND p.saiu_em IS NULL
            UNION
            SELECT 'rats', r.id, r.nome, r.criado_por, m.pessoa_id
            FROM rats r JOIN rats_membros m ON m.rats_id = r.id AND m.saiu_em IS NULL
        )
        SELECT a.tipo AS "Tipo", a.id AS "Id", a.nome AS "Nome", a.criador = @eu OR EXISTS (SELECT 1 FROM administradores_de_grupo ad WHERE ad.grupo_id = a.id AND ad.pessoa_id = @eu) AS "SouCriador"
        FROM vinculos a
        JOIN vinculos b ON b.id = a.id AND b.pessoa = @outra
        WHERE a.pessoa = @eu AND NOT EXISTS (SELECT 1 FROM exclusoes_de_grupo x WHERE x.grupo_id = a.id)
        ORDER BY lower(a.nome), a.id
        LIMIT 100
        """;

    public async Task<IReadOnlyList<Guid>> ListarAdministradoresAsync(string tipo, Guid grupoId, CancellationToken ct)
    {
        var nomeados = contexto.Administradores.AsNoTracking().Where(a => a.GrupoId == grupoId);
        nomeados = tipo == TipoDeGrupo.Rats
            ? nomeados.Where(a => contexto.MembrosDeRats.Any(m => m.RatsId == grupoId && m.PessoaId == a.PessoaId && m.SaiuEm == null))
            : nomeados.Where(a => contexto.Participacoes.Any(p => p.VaquinhaId == grupoId && p.PessoaId == a.PessoaId && p.SaiuEm == null));
        return await nomeados.Select(a => a.PessoaId).ToListAsync(ct);
    }

    public async Task DefinirAdministradoresAsync(string tipo, Guid grupoId, IReadOnlyCollection<Guid> pessoas, Guid autorId, EdicaoRegistrada registro, CancellationToken ct)
    {
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);
        try
        {
            var chave = $"detalhes:{grupoId:N}";
            await contexto.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({chave}, 0))", ct);
            var atuais = await contexto.Administradores.AsNoTracking().Where(a => a.GrupoId == grupoId).Select(a => a.PessoaId).ToListAsync(ct);
            await contexto.Administradores.Where(a => a.GrupoId == grupoId && !pessoas.Contains(a.PessoaId)).ExecuteDeleteAsync(ct);
            var em = registro.Em.ToUniversalTime();
            contexto.Administradores.AddRange(pessoas.Except(atuais).Select(id => new AdministradorDeGrupoRegistro { GrupoId = grupoId, PessoaId = id, ConcedidoPor = autorId, ConcedidoEm = em }));
            contexto.EdicoesDeGrupo.Add(new EdicaoDeGrupoRegistro { Id = registro.Id, Tipo = tipo, GrupoId = grupoId, AutorId = autorId, AutorNome = registro.AutorNome, Em = em, Detalhe = registro.Detalhe });
            await contexto.SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
        }
        finally
        {
            contexto.ChangeTracker.Clear();
        }
    }

    public async Task<IReadOnlyList<GrupoEmComum>> EmComumAsync(Guid eu, Guid outra, CancellationToken ct) =>
        await contexto.Database.SqlQueryRaw<GrupoEmComum>(SqlEmComum, new NpgsqlParameter("eu", eu), new NpgsqlParameter("outra", outra)).ToListAsync(ct);

    public async Task<(string Nome, Guid CriadorId)?> ObterAsync(string tipo, Guid grupoId, CancellationToken ct)
    {
        if (tipo == TipoDeGrupo.Rats)
        {
            var r = await contexto.Rats.AsNoTracking().SingleOrDefaultAsync(x => x.Id == grupoId, ct);
            return r is null ? null : (r.Nome, r.CriadoPor);
        }

        var v = await contexto.Vaquinhas.AsNoTracking().Where(x => x.Id == grupoId).Select(x => new { x.Nome, x.OrganizadorId }).SingleOrDefaultAsync(ct);
        return v is null ? null : (v.Nome, v.OrganizadorId);
    }

    public async Task SairAsync(string tipo, Guid grupoId, Saida saida, Guid pessoaId, Guid autorId, CancellationToken ct)
    {
        var em = saida.Em.ToUniversalTime();
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);
        try
        {
            decimal divida;
            if (tipo == TipoDeGrupo.Rats)
            {
                await contexto.Database.ExecuteSqlAsync($"SELECT 1 FROM rats WHERE id = {grupoId} FOR UPDATE", ct);
                var saldo = await contexto.LancamentosDeRats.Where(l => l.RatsId == grupoId && l.PessoaId == pessoaId).SumAsync(l => l.Variacao, ct);
                if (saldo > 0)
                {
                    throw new GrupoRecusadoException("tem_a_receber");
                }

                var alterados = await contexto.MembrosDeRats.Where(m => m.RatsId == grupoId && m.PessoaId == pessoaId && m.SaiuEm == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.SaiuEm, em), ct);
                divida = alterados == 1 ? -saldo : throw new GrupoRecusadoException("nao_e_membro");
            }
            else
            {
                await contexto.Database.ExecuteSqlAsync($"SELECT 1 FROM participacoes WHERE vaquinha_id = {grupoId} AND pessoa_id = {pessoaId} AND saiu_em IS NULL FOR UPDATE", ct);
                var p = await contexto.Participacoes.AsNoTracking().SingleOrDefaultAsync(x => x.VaquinhaId == grupoId && x.PessoaId == pessoaId && x.SaiuEm == null, ct)
                    ?? throw new GrupoRecusadoException("nao_e_membro");
                var pago = await contexto.Pagamentos.Where(x => x.ParticipacaoId == p.Id && x.Status == StatusPagamento.Confirmado && x.ExcluidoEm == null).SumAsync(x => x.Valor, ct);
                await contexto.Participacoes.Where(x => x.Id == p.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.SaiuEm, em), ct);
                divida = p.Cota - pago;
            }

            contexto.Saidas.Add(new SaidaRegistro
            {
                Id = saida.Id, Tipo = tipo, GrupoId = grupoId, PessoaId = pessoaId, Nome = saida.Nome, AutorId = autorId, AutorNome = saida.AutorNome,
                Voluntaria = saida.Voluntaria, Observacao = saida.Observacao, Em = em,
            });
            if (divida > 0)
            {
                contexto.Pendencias.Add(new PendenciaRegistro
                {
                    Id = Guid.CreateVersion7(), SaidaId = saida.Id, Tipo = tipo, GrupoId = grupoId, PessoaId = pessoaId, Nome = saida.Nome, Valor = divida, CriadaEm = em,
                });
            }

            // Sair também encerra a função de administrador: voltar ao grupo não a devolve.
            await contexto.Administradores.Where(a => a.GrupoId == grupoId && a.PessoaId == pessoaId).ExecuteDeleteAsync(ct);

            // Quem sai não deixa portas abertas: os links e convites que criou deixam de valer. Numa remoção, todos os
            // links do grupo são revogados, porque a pessoa removida pode ter guardado o de outra.
            var removida = !saida.Voluntaria;
            await contexto.LinksDeConvite
                .Where(l => l.GrupoId == grupoId && l.RevogadoEm == null && (removida || l.CriadoPor == pessoaId))
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.RevogadoEm, em), ct);
            if (tipo == TipoDeGrupo.Rats)
            {
                await contexto.ConvitesDeRats
                    .Where(c => c.RatsId == grupoId && c.ConvidadoPor == pessoaId && c.RespondidoEm == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.RespondidoEm, em).SetProperty(c => c.Aceito, false), ct);
            }

            await contexto.SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
        }
        finally
        {
            contexto.ChangeTracker.Clear();
        }
    }

    public async Task<IReadOnlyList<Pendencia>> ListarPendenciasAsync(Guid grupoId, CancellationToken ct)
    {
        // As abertas primeiro, depois as resolvidas mais recentes.
        var linhas = await (
            from p in contexto.Pendencias.AsNoTracking()
            join s in contexto.Saidas.AsNoTracking() on p.SaidaId equals s.Id
            where p.GrupoId == grupoId
            orderby p.Decisao == null descending, p.CriadaEm descending
            select new { Pendencia = p, s.Voluntaria, ObservacaoDaSaida = s.Observacao }).Take(Paginacao.Maximo).ToListAsync(ct);
        var ids = linhas.Select(l => l.Pendencia.Id).ToList();
        var partes = (await contexto.PartesDePendencia.AsNoTracking().Where(x => ids.Contains(x.PendenciaId)).OrderBy(x => x.Nome).ToListAsync(ct))
            .ToLookup(x => x.PendenciaId);
        return [.. linhas.Select(l => new Pendencia(
            l.Pendencia.Id, l.Pendencia.Nome, l.Pendencia.Valor, l.Pendencia.CriadaEm, l.Voluntaria, l.ObservacaoDaSaida, l.Pendencia.Decisao,
            l.Pendencia.DecididaEm, l.Pendencia.DecididaPorNome, l.Pendencia.Observacao,
            [.. partes[l.Pendencia.Id].Select(x => new ParteDaPendencia(x.Nome, x.Valor))]))];
    }

    public async Task<IReadOnlyList<Saida>> ListarSaidasAsync(Guid grupoId, CancellationToken ct) =>
        [.. (await contexto.Saidas.AsNoTracking().Where(s => s.GrupoId == grupoId).OrderByDescending(s => s.Em).Take(Paginacao.Maximo).ToListAsync(ct))
            .Select(s => new Saida(s.Id, s.Nome, s.AutorNome, s.Voluntaria, s.Observacao, s.Em, s.PessoaId))];

    public async Task DecidirAsync(string tipo, Guid grupoId, Guid pendenciaId, string decisao, string? observacao, Guid autorId, string autorNome,
        IReadOnlyDictionary<Guid, string> nomes, DateTimeOffset agora, CancellationToken ct)
    {
        var em = agora.ToUniversalTime();
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);
        try
        {
            if (tipo == TipoDeGrupo.Rats)
            {
                await contexto.Database.ExecuteSqlAsync($"SELECT 1 FROM rats WHERE id = {grupoId} FOR UPDATE", ct);
            }

            await contexto.Database.ExecuteSqlAsync($"SELECT 1 FROM pendencias WHERE id = {pendenciaId} FOR UPDATE", ct);
            var pendencia = await contexto.Pendencias.SingleOrDefaultAsync(p => p.Id == pendenciaId && p.GrupoId == grupoId && p.Tipo == tipo, ct)
                ?? throw new GrupoRecusadoException("pendencia_nao_encontrada");
            if (pendencia.Decisao is not null)
            {
                throw new GrupoRecusadoException("pendencia_resolvida");
            }

            var partes = tipo == TipoDeGrupo.Rats
                ? await AjustarRatsAsync(pendencia, decisao, observacao, autorId, em, ct)
                : await AjustarWaquinhaAsync(pendencia, decisao, autorId, em, ct);

            contexto.PartesDePendencia.AddRange(partes.Select(p => new ParteDaPendenciaRegistro
            {
                PendenciaId = pendenciaId, PessoaId = p.PessoaId, Nome = nomes.GetValueOrDefault(p.PessoaId) ?? "Membro", Valor = p.Valor,
            }));
            pendencia.Decisao = decisao;
            pendencia.DecididaEm = em;
            pendencia.DecididaPor = autorId;
            pendencia.DecididaPorNome = autorNome;
            pendencia.Observacao = observacao;
            await contexto.SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
        }
        finally
        {
            contexto.ChangeTracker.Clear();
        }
    }

    /// <summary>Redistribuir aumenta a cota de cada ativo, com registro da alteração. Ignorar não muda cota nenhuma.</summary>
    private async Task<IReadOnlyList<Parcela>> AjustarWaquinhaAsync(PendenciaRegistro pendencia, string decisao, Guid autorId, DateTimeOffset em, CancellationToken ct)
    {
        if (decisao == Decisao.Ignorada)
        {
            return [];
        }

        await contexto.Database.ExecuteSqlAsync($"SELECT 1 FROM participacoes WHERE vaquinha_id = {pendencia.GrupoId} AND saiu_em IS NULL ORDER BY id FOR UPDATE", ct);
        var ativas = await contexto.Participacoes.AsNoTracking().Where(p => p.VaquinhaId == pendencia.GrupoId && p.SaiuEm == null)
            .OrderBy(p => p.AtivadaEm).ThenBy(p => p.Id).ToListAsync(ct);
        if (ativas.Count == 0)
        {
            throw new GrupoRecusadoException("sem_participantes");
        }

        IReadOnlyList<Parcela> parcelas = [.. CalculoDoRats.Dividir(pendencia.Valor, [.. ativas.Select(p => p.PessoaId)]).Where(p => p.Valor > 0)];
        foreach (var parcela in parcelas)
        {
            var p = ativas.Single(x => x.PessoaId == parcela.PessoaId);
            var nova = p.Cota + parcela.Valor;
            contexto.AlteracoesDeCota.Add(new AlteracaoCotaRegistro
            {
                Id = Guid.CreateVersion7(), ParticipacaoId = p.Id, ValorAnterior = p.Cota, NovoValor = nova, AlteradoPor = autorId, AlteradoEm = em,
            });
            await contexto.Participacoes.Where(x => x.Id == p.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Cota, nova), ct);
        }

        return parcelas;
    }

    /// <summary>
    /// Uma operação nova no livro-razão zera a dívida de quem saiu. Redistribuir debita os ativos em partes iguais;
    /// ignorar debita quem tem a receber, proporcionalmente. As operações antigas não mudam.
    /// </summary>
    private async Task<IReadOnlyList<Parcela>> AjustarRatsAsync(PendenciaRegistro pendencia, string decisao, string? observacao, Guid autorId, DateTimeOffset em, CancellationToken ct)
    {
        var rats = new RepositorioRats(contexto);
        var livro = await rats.ObterLivroAsync(pendencia.GrupoId, ct);
        var ativos = await rats.ListarMembrosAsync(pendencia.GrupoId, ct);
        IReadOnlyList<Parcela> parcelas;
        if (decisao == Decisao.Redistribuida)
        {
            parcelas = ativos.Count > 0 ? CalculoDoRats.Dividir(pendencia.Valor, ativos) : throw new GrupoRecusadoException("sem_participantes");
        }
        else
        {
            var credores = ativos.Select(id => (Id: id, Saldo: livro.SaldoDe(id))).Where(c => c.Saldo > 0).ToList();
            var soma = credores.Sum(c => c.Saldo);
            if (soma < pendencia.Valor)
            {
                throw new GrupoRecusadoException("sem_credores");
            }

            var centavos = credores.Select(c => decimal.Floor(pendencia.Valor * c.Saldo / soma * 100m)).ToList();
            var resto = (int)(pendencia.Valor * 100m - centavos.Sum());
            parcelas = [.. credores.Select((c, i) => new Parcela(c.Id, (centavos[i] + (i < resto ? 1 : 0)) / 100m))];
        }

        parcelas = [.. parcelas.Where(p => p.Valor > 0)];
        var descricao = $"Pendência de {pendencia.Nome}";
        var operacao = new Operacao(
            Guid.CreateVersion7(), pendencia.GrupoId, decisao == Decisao.Redistribuida ? TipoDeOperacao.Rateio : TipoDeOperacao.Perdao, autorId, em,
            descricao.Length > 120 ? descricao[..120] : descricao, pendencia.Valor, pendencia.PessoaId, null, null, null, observacao, null, null, parcelas);
        Variacao[] variacoes = [new(pendencia.PessoaId, pendencia.Valor), .. parcelas.Select(p => new Variacao(p.PessoaId, -p.Valor))];
        RepositorioRats.Anotar(contexto, pendencia.GrupoId, livro, [new NovaOperacao(operacao, variacoes)]);
        return parcelas;
    }

    // O histórico é derivado dos registros; a união é ordenada e paginada pelo banco.
    private const string Eventos = """
        WITH c AS (SELECT * FROM convites WHERE vaquinha_id = @grupo),
        p AS (
            SELECT p.id, p.pessoa_id, p.convite_id, p.ativada_em, COALESCE(f.apelido, c.nome, f.nome, 'Organizador') AS nome,
                COALESCE(c.cota, (SELECT a.valor_anterior FROM alteracoes_cota a WHERE a.participacao_id = p.id ORDER BY a.alterado_em, a.id LIMIT 1), p.cota) AS cota_inicial
            FROM participacoes p LEFT JOIN c ON c.id = p.convite_id LEFT JOIN perfis f ON f.pessoa_id = p.pessoa_id
            WHERE p.vaquinha_id = @grupo
        ),
        g AS (SELECT g.*, p.nome, p.pessoa_id FROM pagamentos g JOIN p ON p.id = g.participacao_id),
        eventos AS (
            SELECT 'conviteEmitido' AS tipo, criado_em AS quando, nome::text AS nome, cota AS valor, NULL::text AS motivo, NULL::numeric AS anterior, NULL::uuid AS pessoa FROM c
            UNION ALL SELECT 'conviteAceito', aceito_em, COALESCE((SELECT p.nome FROM p WHERE p.convite_id = c.id LIMIT 1), nome), cota, NULL, NULL, NULL FROM c WHERE aceito_em IS NOT NULL
            UNION ALL SELECT 'conviteRecusado', recusado_em, nome, cota, NULL, NULL, NULL FROM c WHERE recusado_em IS NOT NULL
            UNION ALL SELECT 'conviteRevogado', revogado_em, nome, cota, NULL, NULL, NULL FROM c WHERE revogado_em IS NOT NULL
            UNION ALL SELECT 'participacaoAtivada', ativada_em, nome, cota_inicial, NULL, NULL, pessoa_id FROM p
            UNION ALL SELECT 'cotaAlterada', a.alterado_em, p.nome, a.novo_valor, NULL, a.valor_anterior, p.pessoa_id FROM alteracoes_cota a JOIN p ON p.id = a.participacao_id
            UNION ALL SELECT 'pagamentoRegistrado', declarado_em, nome, valor, titulo, NULL, pessoa_id FROM g WHERE status = 'Confirmado' AND decidido_em = declarado_em
            UNION ALL SELECT 'pagamentoDeclarado', declarado_em, nome, valor, NULL, NULL, pessoa_id FROM g WHERE NOT (status = 'Confirmado' AND decidido_em IS NOT DISTINCT FROM declarado_em)
            UNION ALL SELECT 'pagamentoConfirmado', decidido_em, nome, valor, NULL, NULL, pessoa_id FROM g WHERE status = 'Confirmado' AND decidido_em <> declarado_em
            UNION ALL SELECT 'pagamentoRecusado', decidido_em, nome, valor, justificativa, NULL, pessoa_id FROM g WHERE status = 'Rejeitado'
            UNION ALL SELECT 'pagamentoExcluido', excluido_em, nome, valor, titulo, NULL, pessoa_id FROM g WHERE excluido_em IS NOT NULL
            UNION ALL SELECT CASE WHEN voluntaria THEN 'saidaVoluntaria' ELSE 'membroRemovido' END, em, nome, NULL,
                concat_ws(' · ', CASE WHEN NOT voluntaria THEN 'Removido por ' || autor_nome END, observacao), NULL, pessoa_id FROM saidas WHERE grupo_id = @grupo
            UNION ALL SELECT CASE WHEN decisao = 'ignorada' THEN 'pendenciaIgnorada' ELSE 'pendenciaRedistribuida' END, decidida_em, nome, valor,
                concat_ws(' · ', 'Decisão de ' || decidida_por_nome, observacao), NULL, NULL FROM pendencias WHERE grupo_id = @grupo AND decisao IS NOT NULL
        ),
        visiveis AS (
            SELECT * FROM eventos WHERE @pessoa IS NULL OR (pessoa = @pessoa AND tipo NOT LIKE 'convite%')
        )
        """;

    private sealed record LinhaDeEvento(string Tipo, DateTimeOffset Quando, string Participante, decimal? Valor, string? Motivo, decimal? ValorAnterior);

    public async Task<Pagina<EventoDoHistorico>> HistoricoDaWaquinhaAsync(Guid vaquinhaId, Guid? somentePessoa, Paginacao paginacao, CancellationToken ct)
    {
        NpgsqlParameter[] Parametros() =>
        [
            new("grupo", vaquinhaId),
            new("pessoa", NpgsqlDbType.Uuid) { Value = (object?)somentePessoa ?? DBNull.Value },
            new("tamanho", paginacao.Tamanho),
            new("pular", paginacao.Pular),
        ];
        var total = (await contexto.Database.SqlQueryRaw<int>(Eventos + " SELECT count(*)::int AS \"Value\" FROM visiveis", Parametros()).ToListAsync(ct))[0];
        var linhas = await contexto.Database.SqlQueryRaw<LinhaDeEvento>(
            Eventos + """
             SELECT tipo AS "Tipo", quando AS "Quando", nome AS "Participante", valor AS "Valor", NULLIF(motivo, '') AS "Motivo", anterior AS "ValorAnterior"
             FROM visiveis ORDER BY quando DESC, tipo COLLATE "C", nome LIMIT @tamanho OFFSET @pular
            """, Parametros()).ToListAsync(ct);
        return new Pagina<EventoDoHistorico>(
            [.. linhas.Select(l => new EventoDoHistorico(l.Tipo, l.Quando, l.Participante, l.Valor, l.Motivo, l.ValorAnterior))],
            paginacao.Pagina, paginacao.Tamanho, total);
    }

    public async Task<PaginaDeOperacoes> OperacoesDoRatsAsync(Guid ratsId, FiltroDeOperacoes filtro, Paginacao paginacao, CancellationToken ct)
    {
        var busca = filtro.Busca;
        var consulta = contexto.OperacoesDeRats.AsNoTracking().Where(o => o.RatsId == ratsId);
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var padrao = Busca.Padrao(busca);
            consulta = consulta.Where(o => EF.Functions.ILike(o.Descricao ?? "", padrao, "\\") || EF.Functions.ILike(o.Justificativa ?? "", padrao, "\\"));
        }

        if (filtro.Pessoa is { } pessoa)
        {
            consulta = consulta.Where(o => contexto.LancamentosDeRats.Any(l => l.OperacaoId == o.Id && l.PessoaId == pessoa)
                || contexto.ParcelasDeRats.Any(p => p.OperacaoId == o.Id && p.PessoaId == pessoa));
        }

        // Quem não tem dia informado conta pelo dia do registro, no horário de Brasília.
        if (filtro.De is { } de)
        {
            var inicio = InicioDoDia(de);
            consulta = consulta.Where(o => o.Data != null ? o.Data >= de : o.CriadaEm >= inicio);
        }

        if (filtro.Ate is { } ate && ate < DateOnly.MaxValue)
        {
            var fim = InicioDoDia(ate.AddDays(1));
            consulta = consulta.Where(o => o.Data != null ? o.Data <= ate : o.CriadaEm < fim);
        }

        var total = await consulta.CountAsync(ct);
        var linhas = await consulta.OrderByDescending(o => o.CriadaEm).ThenByDescending(o => o.Id).Skip(paginacao.Pular).Take(paginacao.Tamanho).ToListAsync(ct);
        var ids = linhas.Select(o => o.Id).ToList();
        var parcelas = (await contexto.ParcelasDeRats.AsNoTracking().Where(p => ids.Contains(p.OperacaoId)).ToListAsync(ct)).ToLookup(p => p.OperacaoId);
        var lancamentos = await contexto.LancamentosDeRats.AsNoTracking().Where(l => ids.Contains(l.OperacaoId)).ToListAsync(ct);
        var estornadas = await contexto.OperacoesDeRats.AsNoTracking()
            .Where(o => o.EstornaId != null && ids.Contains(o.EstornaId.Value))
            .Select(o => o.EstornaId!.Value)
            .ToListAsync(ct);

        return new PaginaDeOperacoes(
            new Pagina<Operacao>(
                [.. linhas.Select(o => new Operacao(o.Id, o.RatsId, o.Tipo, o.AutorId, o.CriadaEm, o.Descricao, o.Valor, o.De, o.Para, o.Data,
                    o.Observacao, o.Justificativa, o.EstornaId, o.Chave, [.. parcelas[o.Id].Select(p => new Parcela(p.PessoaId, p.Valor))], o.Categoria))],
                paginacao.Pagina, paginacao.Tamanho, total),
            [.. lancamentos.Select(l => new Lancamento(l.OperacaoId, l.PessoaId, l.Variacao, l.SaldoAnterior, l.SaldoDepois))],
            estornadas.ToHashSet());
    }

    private static DateTimeOffset InicioDoDia(DateOnly dia) => new DateTimeOffset(dia.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-3)).ToUniversalTime();
}
