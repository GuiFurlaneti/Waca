using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

internal sealed class DetalhesDaVaquinhaRegistroConfiguracao : IEntityTypeConfiguration<DetalhesDaVaquinhaRegistro>
{
    public void Configure(EntityTypeBuilder<DetalhesDaVaquinhaRegistro> builder)
    {
        builder.ToTable("detalhes_vaquinha", t =>
        {
            t.HasCheckConstraint("ck_detalhes_vaquinha_imagem", "(imagem IS NULL) = (imagem_tipo IS NULL)");
            t.HasCheckConstraint("ck_detalhes_vaquinha_imagem_tamanho", "imagem IS NULL OR octet_length(imagem) <= 1048576");
        });
        builder.HasKey(d => d.VaquinhaId).HasName("pk_detalhes_vaquinha");
        builder.Property(d => d.VaquinhaId).HasColumnName("vaquinha_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(d => d.Descricao).HasColumnName("descricao").HasColumnType("character varying(500)").HasMaxLength(500);
        builder.Property(d => d.Imagem).HasColumnName("imagem").HasColumnType("bytea");
        builder.Property(d => d.ImagemTipo).HasColumnName("imagem_tipo").HasColumnType("character varying(20)").HasMaxLength(20);
    }
}
