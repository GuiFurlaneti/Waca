using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

/// <summary>Mapeamento de <c>perfis</c>. Sem chave estrangeira: a conta fica no outro contexto.</summary>
internal sealed class PerfilRegistroConfiguracao : IEntityTypeConfiguration<PerfilRegistro>
{
    public void Configure(EntityTypeBuilder<PerfilRegistro> builder)
    {
        builder.ToTable("perfis", t =>
        {
            t.HasCheckConstraint("ck_perfis_foto", "(foto IS NULL) = (foto_tipo IS NULL)");
            t.HasCheckConstraint("ck_perfis_tema", "tema IN ('claro', 'escuro', 'automatico')");
            t.HasCheckConstraint("ck_perfis_primeiro_acesso", "primeiro_acesso IN ('em_andamento', 'concluido', 'ignorado')");
            t.HasCheckConstraint("ck_perfis_foto_tamanho", "foto IS NULL OR octet_length(foto) <= 1048576");
        });
        builder.HasKey(p => p.PessoaId).HasName("pk_perfis");
        builder.Property(p => p.PessoaId).HasColumnName("pessoa_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(p => p.Nome).HasColumnName("nome").HasColumnType("character varying(120)").HasMaxLength(120);
        builder.Property(p => p.Apelido).HasColumnName("apelido").HasColumnType("character varying(120)").HasMaxLength(120);
        builder.Property(p => p.Telefone).HasColumnName("telefone").HasColumnType("character varying(20)").HasMaxLength(20);
        builder.Property(p => p.MostrarTelefone).HasColumnName("mostrar_telefone").HasDefaultValue(false);
        builder.Property(p => p.CpfCifrado).HasColumnName("cpf_cifrado").HasColumnType("text");
        builder.Property(p => p.EmailDeContato).HasColumnName("email_contato").HasColumnType("character varying(254)").HasMaxLength(254);
        builder.Property(p => p.Tema).HasColumnName("tema").HasColumnType("character varying(10)").HasMaxLength(10);
        builder.Property(p => p.PrimeiroAcesso).HasColumnName("primeiro_acesso").HasColumnType("character varying(12)").HasMaxLength(12);
        builder.Property(p => p.Foto).HasColumnName("foto").HasColumnType("bytea");
        builder.Property(p => p.FotoTipo).HasColumnName("foto_tipo").HasColumnType("character varying(20)").HasMaxLength(20);
    }
}

internal sealed class ChavePixRegistroConfiguracao : IEntityTypeConfiguration<ChavePixRegistro>
{
    public void Configure(EntityTypeBuilder<ChavePixRegistro> builder)
    {
        builder.ToTable("chaves_pix");
        builder.HasKey(c => c.Id).HasName("pk_chaves_pix");
        builder.Property(c => c.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(c => c.PessoaId).HasColumnName("pessoa_id").HasColumnType("uuid").IsRequired();
        builder.Property(c => c.Tipo).HasColumnName("tipo").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(c => c.ValorCifrado).HasColumnName("valor_cifrado").HasColumnType("text").IsRequired();
        builder.HasIndex(c => c.PessoaId).HasDatabaseName("ix_chaves_pix_pessoa_id");
    }
}
