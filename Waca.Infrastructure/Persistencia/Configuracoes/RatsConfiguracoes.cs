using Microsoft.EntityFrameworkCore;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

/// <summary>
/// Mapeamento do Rats. A imutabilidade do livro-razão e a soma zero por operação também são impostas por gatilhos,
/// criados na migration.
/// </summary>
internal static class RatsConfiguracoes
{
    private const string Instante = "timestamp with time zone";
    private const string Dinheiro = "numeric(18,2)";

    public static void Aplicar(ModelBuilder modelo)
    {
        modelo.Entity<RatsRegistro>(b =>
        {
            b.ToTable("rats");
            b.HasKey(r => r.Id).HasName("pk_rats");
            b.Property(r => r.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(r => r.Nome).HasColumnName("nome").HasMaxLength(80).IsRequired();
            b.Property(r => r.Descricao).HasColumnName("descricao").HasMaxLength(500);
            b.Property(r => r.CriadoPor).HasColumnName("criado_por");
            b.Property(r => r.SomenteCriadorRegistra).HasColumnName("somente_criador_registra").HasDefaultValue(false);
            b.Property(r => r.CriadoEm).HasColumnName("criado_em").HasColumnType(Instante);
        });

        modelo.Entity<MembroDeRatsRegistro>(b =>
        {
            b.ToTable("rats_membros");
            b.HasKey(m => new { m.RatsId, m.PessoaId }).HasName("pk_rats_membros");
            b.Property(m => m.RatsId).HasColumnName("rats_id");
            b.Property(m => m.PessoaId).HasColumnName("pessoa_id");
            b.Property(m => m.EntrouEm).HasColumnName("entrou_em").HasColumnType(Instante);
            b.Property(m => m.SaiuEm).HasColumnName("saiu_em").HasColumnType(Instante);
            b.HasIndex(m => m.PessoaId).HasDatabaseName("ix_rats_membros_pessoa_id");
        });

        modelo.Entity<ConviteDeRatsRegistro>(b =>
        {
            b.ToTable("rats_convites", t => t.HasCheckConstraint("ck_rats_convites_resposta", "(respondido_em IS NULL) = (aceito IS NULL)"));
            b.HasKey(c => c.Id).HasName("pk_rats_convites");
            b.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(c => c.RatsId).HasColumnName("rats_id");
            b.Property(c => c.PessoaId).HasColumnName("pessoa_id");
            b.Property(c => c.ConvidadoPor).HasColumnName("convidado_por");
            b.Property(c => c.CriadoEm).HasColumnName("criado_em").HasColumnType(Instante);
            b.Property(c => c.RespondidoEm).HasColumnName("respondido_em").HasColumnType(Instante);
            b.Property(c => c.Aceito).HasColumnName("aceito");
            b.HasIndex(c => new { c.RatsId, c.PessoaId }).HasDatabaseName("ux_rats_convites_pendente").IsUnique().HasFilter("respondido_em IS NULL");
        });

        modelo.Entity<OperacaoDeRatsRegistro>(b =>
        {
            b.ToTable("rats_operacoes", t => t.HasCheckConstraint("ck_rats_operacoes_valor", "valor > 0"));
            b.HasKey(o => o.Id).HasName("pk_rats_operacoes");
            b.Property(o => o.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(o => o.RatsId).HasColumnName("rats_id");
            b.Property(o => o.Tipo).HasColumnName("tipo").HasConversion<string>().HasMaxLength(16);
            b.Property(o => o.AutorId).HasColumnName("autor_id");
            b.Property(o => o.CriadaEm).HasColumnName("criada_em").HasColumnType(Instante);
            b.Property(o => o.Descricao).HasColumnName("descricao").HasMaxLength(120);
            b.Property(o => o.Valor).HasColumnName("valor").HasColumnType(Dinheiro);
            b.Property(o => o.De).HasColumnName("de_id");
            b.Property(o => o.Para).HasColumnName("para_id");
            b.Property(o => o.Data).HasColumnName("data");
            b.Property(o => o.Observacao).HasColumnName("observacao").HasMaxLength(500);
            b.Property(o => o.Justificativa).HasColumnName("justificativa").HasMaxLength(500);
            b.Property(o => o.EstornaId).HasColumnName("estorna_id");
            b.Property(o => o.Chave).HasColumnName("chave").HasMaxLength(64);
            b.Property(o => o.Categoria).HasColumnName("categoria").HasMaxLength(20);
            b.HasIndex(o => o.RatsId).HasDatabaseName("ix_rats_operacoes_rats_id");
            b.HasIndex(o => o.EstornaId).HasDatabaseName("ux_rats_operacoes_estorna_id").IsUnique();
            b.HasIndex(o => new { o.RatsId, o.AutorId, o.Chave }).HasDatabaseName("ux_rats_operacoes_chave").IsUnique();
        });

        modelo.Entity<ParcelaDeRatsRegistro>(b =>
        {
            b.ToTable("rats_parcelas");
            b.HasKey(p => new { p.OperacaoId, p.PessoaId }).HasName("pk_rats_parcelas");
            b.Property(p => p.OperacaoId).HasColumnName("operacao_id");
            b.Property(p => p.PessoaId).HasColumnName("pessoa_id");
            b.Property(p => p.Valor).HasColumnName("valor").HasColumnType(Dinheiro);
        });

        modelo.Entity<LancamentoDeRatsRegistro>(b =>
        {
            b.ToTable("rats_lancamentos", t => t.HasCheckConstraint("ck_rats_lancamentos_saldo", "saldo_depois = saldo_anterior + variacao"));
            b.HasKey(l => new { l.OperacaoId, l.PessoaId }).HasName("pk_rats_lancamentos");
            b.Property(l => l.OperacaoId).HasColumnName("operacao_id");
            b.Property(l => l.PessoaId).HasColumnName("pessoa_id");
            b.Property(l => l.RatsId).HasColumnName("rats_id");
            b.Property(l => l.Variacao).HasColumnName("variacao").HasColumnType(Dinheiro);
            b.Property(l => l.SaldoAnterior).HasColumnName("saldo_anterior").HasColumnType(Dinheiro);
            b.Property(l => l.SaldoDepois).HasColumnName("saldo_depois").HasColumnType(Dinheiro);
            b.HasIndex(l => l.RatsId).HasDatabaseName("ix_rats_lancamentos_rats_id");
        });
    }
}
