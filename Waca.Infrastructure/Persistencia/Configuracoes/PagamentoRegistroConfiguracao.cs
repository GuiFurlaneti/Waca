using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

/// <summary>
/// Mapeamento da tabela <c>pagamentos</c>. As regras financeiras (Confirmado + Em análise ≤ Cota) são do domínio e
/// aplicadas sob bloqueio da participação; o banco só recusa estados incoerentes. Sem chave estrangeira.
/// </summary>
internal sealed class PagamentoRegistroConfiguracao : IEntityTypeConfiguration<PagamentoRegistro>
{
    public void Configure(EntityTypeBuilder<PagamentoRegistro> builder)
    {
        builder.ToTable("pagamentos", tabela =>
        {
            tabela.HasCheckConstraint("ck_pagamentos_valor_positivo", "valor > 0");
            tabela.HasCheckConstraint("ck_pagamentos_status", "status IN ('AguardandoConfirmacao', 'Confirmado', 'Rejeitado')");
            tabela.HasCheckConstraint(
                "ck_pagamentos_decisao",
                "(status = 'AguardandoConfirmacao' AND decidido_por IS NULL AND decidido_em IS NULL AND justificativa IS NULL) " +
                "OR (status = 'Confirmado' AND decidido_por IS NOT NULL AND decidido_em IS NOT NULL AND justificativa IS NULL) " +
                "OR (status = 'Rejeitado' AND decidido_por IS NOT NULL AND decidido_em IS NOT NULL AND justificativa IS NOT NULL AND btrim(justificativa) <> '')");
        });

        builder.HasKey(p => p.Id).HasName("pk_pagamentos");

        builder.Property(p => p.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(p => p.ParticipacaoId).HasColumnName("participacao_id").HasColumnType("uuid").IsRequired();
        builder.Property(p => p.Valor).HasColumnName("valor").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(p => p.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(p => p.DeclaradoPor).HasColumnName("declarado_por").HasColumnType("uuid").IsRequired();
        builder.Property(p => p.DeclaradoEm).HasColumnName("declarado_em").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(p => p.DecididoPor).HasColumnName("decidido_por").HasColumnType("uuid");
        builder.Property(p => p.DecididoEm).HasColumnName("decidido_em").HasColumnType("timestamp with time zone");
        builder.Property(p => p.Justificativa).HasColumnName("justificativa").HasColumnType("character varying(500)").HasMaxLength(500);

        builder.Property(p => p.Titulo).HasColumnName("titulo").HasMaxLength(80);
        builder.Property(p => p.Data).HasColumnName("data_da_despesa");
        builder.Property(p => p.Categoria).HasColumnName("categoria").HasMaxLength(20);
        builder.Property(p => p.Chave).HasColumnName("chave").HasMaxLength(64);
        builder.Property(p => p.SubstituiId).HasColumnName("substitui_id");
        builder.Property(p => p.ExcluidoEm).HasColumnName("excluido_em").HasColumnType("timestamp with time zone");
        builder.Property(p => p.ExcluidoPor).HasColumnName("excluido_por");
        builder.Property(p => p.EfetivadoPelaRegra).HasColumnName("efetivado_pela_regra").HasDefaultValue(false);

        builder.HasIndex(p => new { p.DeclaradoPor, p.Chave }).HasDatabaseName("ux_pagamentos_chave").IsUnique();
        builder.HasIndex(p => p.ParticipacaoId).HasDatabaseName("ix_pagamentos_participacao_id");
    }
}
