using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

/// <summary>
/// Mapeamento da tabela <c>convites</c>. Sem chave estrangeira (como <c>vaquinhas</c>): a API só emite convites para
/// vaquinhas do organizador autenticado. A unicidade do convite pendente por e-mail é garantida pelo repositório
/// (bloqueio consultivo por vaquinha e e-mail), porque a expiração depende do instante da consulta.
/// </summary>
internal sealed class ConviteRegistroConfiguracao : IEntityTypeConfiguration<ConviteRegistro>
{
    public void Configure(EntityTypeBuilder<ConviteRegistro> builder)
    {
        builder.ToTable("convites", tabela =>
        {
            tabela.HasCheckConstraint("ck_convites_cota_positiva", "cota > 0");
            tabela.HasCheckConstraint("ck_convites_validade", "expira_em > criado_em");
            tabela.HasCheckConstraint("ck_convites_estado_final", "num_nonnulls(revogado_em, aceito_em, recusado_em) <= 1");
        });

        builder.HasKey(c => c.Id).HasName("pk_convites");

        builder.Property(c => c.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(c => c.VaquinhaId).HasColumnName("vaquinha_id").HasColumnType("uuid").IsRequired();
        builder.Property(c => c.Nome).HasColumnName("nome").HasColumnType("character varying(80)").HasMaxLength(80).IsRequired();
        builder.Property(c => c.Email).HasColumnName("email").HasColumnType("character varying(254)").HasMaxLength(254).IsRequired();
        builder.Property(c => c.Cota).HasColumnName("cota").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(c => c.CriadoEm).HasColumnName("criado_em").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(c => c.ExpiraEm).HasColumnName("expira_em").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(c => c.RevogadoEm).HasColumnName("revogado_em").HasColumnType("timestamp with time zone");
        builder.Property(c => c.AceitoEm).HasColumnName("aceito_em").HasColumnType("timestamp with time zone");
        builder.Property(c => c.RecusadoEm).HasColumnName("recusado_em").HasColumnType("timestamp with time zone");

        builder.HasIndex(c => new { c.VaquinhaId, c.Email }).HasDatabaseName("ix_convites_vaquinha_id_email");
    }
}
