using Microsoft.EntityFrameworkCore;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

/// <summary>Mapeamento dos Acertos, independente das tabelas de Waquinhas e Rats.</summary>
internal static class AcertosConfiguracoes
{
    private const string Instante = "timestamp with time zone";

    public static void Aplicar(ModelBuilder modelo)
    {
        modelo.Entity<AcertoRegistro>(b =>
        {
            b.ToTable("acertos", t =>
            {
                t.HasCheckConstraint("ck_acertos_valor", "valor > 0");
                t.HasCheckConstraint("ck_acertos_tipo", "tipo IN ('receber', 'pagar')");
                t.HasCheckConstraint("ck_acertos_parcela",
                    "(parcelamento_id IS NULL AND parcela IS NULL AND parcelas IS NULL) OR (parcelamento_id IS NOT NULL AND parcela >= 1 AND parcelas >= parcela)");
            });
            b.HasKey(a => a.Id).HasName("pk_acertos");
            b.Property(a => a.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(a => a.DonoId).HasColumnName("dono_id");
            b.Property(a => a.Tipo).HasColumnName("tipo").HasMaxLength(8).IsRequired();
            b.Property(a => a.Nome).HasColumnName("nome").HasMaxLength(80).IsRequired();
            b.Property(a => a.Descricao).HasColumnName("descricao").HasMaxLength(200).IsRequired();
            b.Property(a => a.Data).HasColumnName("data");
            b.Property(a => a.Categoria).HasColumnName("categoria").HasMaxLength(20).IsRequired();
            b.Property(a => a.Valor).HasColumnName("valor").HasColumnType("numeric(18,2)");
            b.Property(a => a.ChavePixCifrada).HasColumnName("chave_pix_cifrada");
            b.Property(a => a.ChaveDeCriacao).HasColumnName("chave_de_criacao").HasMaxLength(100);
            b.Property(a => a.CriadoEm).HasColumnName("criado_em").HasColumnType(Instante);
            b.Property(a => a.AtualizadoEm).HasColumnName("atualizado_em").HasColumnType(Instante);
            b.Property(a => a.BaixadoEm).HasColumnName("baixado_em").HasColumnType(Instante);
            b.Property(a => a.ExcluidoEm).HasColumnName("excluido_em").HasColumnType(Instante);
            b.Property(a => a.ParcelamentoId).HasColumnName("parcelamento_id");
            b.Property(a => a.Parcela).HasColumnName("parcela");
            b.Property(a => a.Parcelas).HasColumnName("parcelas");
            b.Property(a => a.Frequencia).HasColumnName("frequencia").HasMaxLength(13);
            b.Property(a => a.IntervaloDias).HasColumnName("intervalo_dias");
            b.HasIndex(a => a.ParcelamentoId).HasDatabaseName("ix_acertos_parcelamento_id");
            b.HasIndex(a => a.DonoId).HasDatabaseName("ix_acertos_dono_id");
            b.HasIndex(a => new { a.DonoId, a.ChaveDeCriacao }).HasDatabaseName("ux_acertos_chave_de_criacao").IsUnique().HasFilter("chave_de_criacao IS NOT NULL");
        });

        modelo.Entity<PagamentoDeAcertoRegistro>(b =>
        {
            b.ToTable("acertos_pagamentos", t => t.HasCheckConstraint("ck_acertos_pagamentos_valor", "valor > 0"));
            b.HasKey(p => p.Id).HasName("pk_acertos_pagamentos");
            b.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(p => p.AcertoId).HasColumnName("acerto_id");
            b.Property(p => p.Valor).HasColumnName("valor").HasColumnType("numeric(18,2)");
            b.Property(p => p.Data).HasColumnName("data");
            b.Property(p => p.Observacao).HasColumnName("observacao").HasMaxLength(200);
            b.Property(p => p.Chave).HasColumnName("chave").HasMaxLength(100);
            b.Property(p => p.RegistradoEm).HasColumnName("registrado_em").HasColumnType(Instante);
            b.Property(p => p.CanceladoEm).HasColumnName("cancelado_em").HasColumnType(Instante);
            b.Property(p => p.MotivoDoCancelamento).HasColumnName("motivo_cancelamento").HasMaxLength(30);
            b.HasIndex(p => p.AcertoId).HasDatabaseName("ix_acertos_pagamentos_acerto_id");
            b.HasIndex(p => new { p.AcertoId, p.Chave }).HasDatabaseName("ux_acertos_pagamentos_chave").IsUnique().HasFilter("chave IS NOT NULL");
        });

        modelo.Entity<AlteracaoDeAcertoRegistro>(b =>
        {
            b.ToTable("acertos_alteracoes");
            b.HasKey(a => a.Id).HasName("pk_acertos_alteracoes");
            b.Property(a => a.Id).HasColumnName("id").UseIdentityByDefaultColumn();
            b.Property(a => a.AcertoId).HasColumnName("acerto_id");
            b.Property(a => a.Campo).HasColumnName("campo").HasMaxLength(20).IsRequired();
            b.Property(a => a.Anterior).HasColumnName("anterior");
            b.Property(a => a.Novo).HasColumnName("novo");
            b.Property(a => a.AlteradoEm).HasColumnName("alterado_em").HasColumnType(Instante);
            b.HasIndex(a => a.AcertoId).HasDatabaseName("ix_acertos_alteracoes_acerto_id");
        });
    }
}
