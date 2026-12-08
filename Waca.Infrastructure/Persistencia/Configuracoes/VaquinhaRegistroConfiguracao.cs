using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

/// <summary>
/// Mapeamento da tabela <c>vaquinhas</c>.
/// </summary>
/// <remarks>
/// O identificador vem da Application (nunca gerado pelo banco). O nome é <c>text</c> sem limite,
/// enquanto não houver regra de tamanho aprovada. Não há unicidade de nome ou organizador
/// nem relacionamento com tabelas legadas.
/// </remarks>
internal sealed class VaquinhaRegistroConfiguracao : IEntityTypeConfiguration<VaquinhaRegistro>
{
    public void Configure(EntityTypeBuilder<VaquinhaRegistro> builder)
    {
        builder.ToTable("vaquinhas", t =>
        {
            t.HasCheckConstraint("ck_vaquinhas_valor_prospectado", "valor_prospectado IS NULL OR valor_prospectado > 0");
            t.HasCheckConstraint("ck_vaquinhas_cota_por_participante", "cota_por_participante IS NULL OR cota_por_participante > 0");
        });

        builder.HasKey(v => v.Id).HasName("pk_vaquinhas");

        builder.Property(v => v.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(v => v.Nome)
            .HasColumnName("nome")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(v => v.OrganizadorId)
            .HasColumnName("organizador_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(v => v.CriadaEm)
            .HasColumnName("criada_em")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasIndex(v => v.OrganizadorId).HasDatabaseName("ix_vaquinhas_organizador_id");

        builder.Property(v => v.SomenteCriadorRegistra).HasColumnName("somente_criador_registra").HasDefaultValue(false);
        builder.Property(v => v.ExibirFaltantes).HasColumnName("exibir_faltantes").HasDefaultValue(false);
        builder.Property(v => v.ValorProspectado).HasColumnName("valor_prospectado").HasColumnType("numeric(18,2)");
        builder.Property(v => v.CotaPorParticipante).HasColumnName("cota_por_participante").HasColumnType("numeric(18,2)");
        builder.Property(v => v.Categoria).HasColumnName("categoria").HasMaxLength(20);
    }
}
