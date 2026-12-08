using Microsoft.EntityFrameworkCore;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

/// <summary>Mapeamento das notificações. Sem chave estrangeira: a conta fica no outro contexto.</summary>
internal static class NotificacaoConfiguracoes
{
    public static void Aplicar(ModelBuilder modelo)
    {
        modelo.Entity<NotificacaoRegistro>(b =>
        {
            b.ToTable("notificacoes");
            b.HasKey(n => n.Id).HasName("pk_notificacoes");
            b.Property(n => n.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
            b.Property(n => n.PessoaId).HasColumnName("pessoa_id").HasColumnType("uuid");
            b.Property(n => n.Chave).HasColumnName("chave").HasMaxLength(100).IsRequired();
            b.Property(n => n.Modo).HasColumnName("modo").HasMaxLength(10).IsRequired();
            b.Property(n => n.Categoria).HasColumnName("categoria").HasMaxLength(12).IsRequired();
            b.Property(n => n.Titulo).HasColumnName("titulo").HasMaxLength(80).IsRequired();
            b.Property(n => n.Descricao).HasColumnName("descricao").HasColumnType("text").IsRequired();
            b.Property(n => n.Destino).HasColumnName("destino").HasMaxLength(80).IsRequired();
            b.Property(n => n.CriadaEm).HasColumnName("criada_em");
            b.Property(n => n.LidaEm).HasColumnName("lida_em");
            b.Property(n => n.Descartada).HasColumnName("descartada");
            b.HasIndex(n => new { n.PessoaId, n.Chave }).IsUnique().HasDatabaseName("ux_notificacoes_pessoa_chave");
            b.HasIndex(n => new { n.PessoaId, n.CriadaEm }).HasDatabaseName("ix_notificacoes_pessoa_data");
        });
        modelo.Entity<PreferenciaDeNotificacaoRegistro>(b =>
        {
            b.ToTable("notificacoes_preferencias");
            b.HasKey(p => p.PessoaId).HasName("pk_notificacoes_preferencias");
            b.Property(p => p.PessoaId).HasColumnName("pessoa_id").HasColumnType("uuid").ValueGeneratedNever();
            b.Property(p => p.Desligadas).HasColumnName("desligadas").HasMaxLength(100).IsRequired();
        });
    }
}
