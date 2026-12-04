using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

/// <summary>
/// Mapeamento da tabela <c>idempotencia_vaquinhas</c>. A chave primária (organizador, chave) garante, no banco, que
/// uma chave só cria uma vaquinha por organizador, mesmo com pedidos simultâneos. Sem chave estrangeira, como em
/// <c>vaquinhas</c>.
/// </summary>
internal sealed class IdempotenciaVaquinhaRegistroConfiguracao : IEntityTypeConfiguration<IdempotenciaVaquinhaRegistro>
{
    public const string NomeDaChavePrimaria = "pk_idempotencia_vaquinhas";

    public void Configure(EntityTypeBuilder<IdempotenciaVaquinhaRegistro> builder)
    {
        builder.ToTable("idempotencia_vaquinhas");

        builder.HasKey(i => new { i.OrganizadorId, i.Chave }).HasName(NomeDaChavePrimaria);

        builder.Property(i => i.OrganizadorId)
            .HasColumnName("organizador_id")
            .HasColumnType("uuid");

        builder.Property(i => i.Chave)
            .HasColumnName("chave")
            .HasColumnType("character varying(64)")
            .HasMaxLength(64);

        builder.Property(i => i.VaquinhaId)
            .HasColumnName("vaquinha_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(i => i.CriadaEm)
            .HasColumnName("criada_em")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
    }
}
