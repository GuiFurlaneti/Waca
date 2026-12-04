using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

/// <summary>Mapeamento da tabela <c>alteracoes_cota</c>. Só inserções: o histórico não é atualizado. Sem chave estrangeira.</summary>
internal sealed class AlteracaoCotaRegistroConfiguracao : IEntityTypeConfiguration<AlteracaoCotaRegistro>
{
    public void Configure(EntityTypeBuilder<AlteracaoCotaRegistro> builder)
    {
        builder.ToTable("alteracoes_cota", tabela =>
        {
            tabela.HasCheckConstraint("ck_alteracoes_cota_valores", "valor_anterior > 0 AND novo_valor > 0 AND valor_anterior <> novo_valor");
        });

        builder.HasKey(a => a.Id).HasName("pk_alteracoes_cota");

        builder.Property(a => a.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(a => a.ParticipacaoId).HasColumnName("participacao_id").HasColumnType("uuid").IsRequired();
        builder.Property(a => a.ValorAnterior).HasColumnName("valor_anterior").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(a => a.NovoValor).HasColumnName("novo_valor").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(a => a.AlteradoPor).HasColumnName("alterado_por").HasColumnType("uuid").IsRequired();
        builder.Property(a => a.AlteradoEm).HasColumnName("alterado_em").HasColumnType("timestamp with time zone").IsRequired();

        builder.HasIndex(a => a.ParticipacaoId).HasDatabaseName("ix_alteracoes_cota_participacao_id");
    }
}
