using Microsoft.EntityFrameworkCore;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

/// <summary>Mapeamento da auditoria administrativa. Sem chave estrangeira: as contas ficam no outro contexto.</summary>
internal static class AuditoriaConfiguracoes
{
    public static void Aplicar(ModelBuilder modelo) =>
        modelo.Entity<AuditoriaAdministrativaRegistro>(b =>
        {
            b.ToTable("auditoria_administrativa");
            b.HasKey(a => a.Id).HasName("pk_auditoria_administrativa");
            b.Property(a => a.Id).HasColumnName("id").UseIdentityByDefaultColumn();
            b.Property(a => a.AdministradorId).HasColumnName("administrador_id").HasColumnType("uuid");
            b.Property(a => a.UsuarioId).HasColumnName("usuario_id").HasColumnType("uuid");
            b.Property(a => a.Operacao).HasColumnName("operacao").HasMaxLength(40).IsRequired();
            b.Property(a => a.Campos).HasColumnName("campos").HasMaxLength(200);
            b.Property(a => a.Resultado).HasColumnName("resultado").HasMaxLength(20).IsRequired();
            b.Property(a => a.OcorridoEm).HasColumnName("ocorrido_em").HasColumnType("timestamp with time zone");
            b.HasIndex(a => new { a.UsuarioId, a.OcorridoEm }).HasDatabaseName("ix_auditoria_administrativa_usuario");
            b.HasIndex(a => a.OcorridoEm).HasDatabaseName("ix_auditoria_administrativa_data");
        });
}
