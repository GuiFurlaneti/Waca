using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

/// <summary>
/// Mapeamento da tabela <c>participacoes</c>. No máximo uma participação por pessoa em cada vaquinha e uma por convite,
/// garantidas pelo banco. Sem chaves estrangeiras (como as demais tabelas deste contexto).
/// </summary>
internal sealed class ParticipacaoRegistroConfiguracao : IEntityTypeConfiguration<ParticipacaoRegistro>
{
    public const string IndiceDePessoaPorVaquinha = "ux_participacoes_vaquinha_id_pessoa_id";

    public void Configure(EntityTypeBuilder<ParticipacaoRegistro> builder)
    {
        builder.ToTable("participacoes", tabela => tabela.HasCheckConstraint("ck_participacoes_cota_positiva", "cota > 0"));

        builder.HasKey(p => p.Id).HasName("pk_participacoes");

        builder.Property(p => p.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(p => p.VaquinhaId).HasColumnName("vaquinha_id").HasColumnType("uuid").IsRequired();
        builder.Property(p => p.PessoaId).HasColumnName("pessoa_id").HasColumnType("uuid").IsRequired();
        builder.Property(p => p.ConviteId).HasColumnName("convite_id").HasColumnType("uuid").IsRequired();
        builder.Property(p => p.Cota).HasColumnName("cota").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(p => p.AtivadaEm).HasColumnName("ativada_em").HasColumnType("timestamp with time zone").IsRequired();

        builder.HasIndex(p => new { p.VaquinhaId, p.PessoaId }).IsUnique().HasFilter("saiu_em IS NULL").HasDatabaseName(IndiceDePessoaPorVaquinha);
        builder.Property(p => p.SaiuEm).HasColumnName("saiu_em").HasColumnType("timestamp with time zone");
        builder.HasIndex(p => p.ConviteId).IsUnique().HasDatabaseName("ux_participacoes_convite_id");
        builder.HasIndex(p => p.PessoaId).HasDatabaseName("ix_participacoes_pessoa_id");
    }
}
