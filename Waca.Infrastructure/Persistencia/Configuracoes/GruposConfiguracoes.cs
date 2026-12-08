using Microsoft.EntityFrameworkCore;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Configuracoes;

internal static class GruposConfiguracoes
{
    private const string Instante = "timestamp with time zone";
    private const string Dinheiro = "numeric(18,2)";

    public static void Aplicar(ModelBuilder modelo)
    {
        modelo.Entity<AdministradorDeGrupoRegistro>(b =>
        {
            b.ToTable("administradores_de_grupo");
            b.HasKey(x => new { x.GrupoId, x.PessoaId }).HasName("pk_administradores_de_grupo");
            b.Property(x => x.GrupoId).HasColumnName("grupo_id");
            b.Property(x => x.PessoaId).HasColumnName("pessoa_id");
            b.Property(x => x.ConcedidoPor).HasColumnName("concedido_por");
            b.Property(x => x.ConcedidoEm).HasColumnName("concedido_em").HasColumnType(Instante);
            b.HasIndex(x => x.PessoaId).HasDatabaseName("ix_administradores_de_grupo_pessoa_id");
        });

        modelo.Entity<UltimoAcessoRegistro>(b =>
        {
            b.ToTable("ultimos_acessos");
            b.HasKey(x => x.PessoaId).HasName("pk_ultimos_acessos");
            b.Property(x => x.PessoaId).HasColumnName("pessoa_id").ValueGeneratedNever();
            b.Property(x => x.Em).HasColumnName("em").HasColumnType(Instante);
        });

        modelo.Entity<SaidaRegistro>(b =>
        {
            b.ToTable("saidas");
            b.HasKey(x => x.Id).HasName("pk_saidas");
            b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(8).IsRequired();
            b.Property(x => x.GrupoId).HasColumnName("grupo_id");
            b.Property(x => x.PessoaId).HasColumnName("pessoa_id");
            b.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(80).IsRequired();
            b.Property(x => x.AutorId).HasColumnName("autor_id");
            b.Property(x => x.AutorNome).HasColumnName("autor_nome").HasMaxLength(80).IsRequired();
            b.Property(x => x.Voluntaria).HasColumnName("voluntaria");
            b.Property(x => x.Observacao).HasColumnName("observacao").HasMaxLength(500);
            b.Property(x => x.Em).HasColumnName("em").HasColumnType(Instante);
            b.HasIndex(x => new { x.GrupoId, x.Em }).HasDatabaseName("ix_saidas_grupo_id_em");
        });

        modelo.Entity<PendenciaRegistro>(b =>
        {
            b.ToTable("pendencias", t => t.HasCheckConstraint("ck_pendencias_decisao", "(decisao IS NULL) = (decidida_em IS NULL) AND valor > 0"));
            b.HasKey(x => x.Id).HasName("pk_pendencias");
            b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(x => x.SaidaId).HasColumnName("saida_id");
            b.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(8).IsRequired();
            b.Property(x => x.GrupoId).HasColumnName("grupo_id");
            b.Property(x => x.PessoaId).HasColumnName("pessoa_id");
            b.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(80).IsRequired();
            b.Property(x => x.Valor).HasColumnName("valor").HasColumnType(Dinheiro);
            b.Property(x => x.CriadaEm).HasColumnName("criada_em").HasColumnType(Instante);
            b.Property(x => x.Decisao).HasColumnName("decisao").HasMaxLength(16);
            b.Property(x => x.DecididaEm).HasColumnName("decidida_em").HasColumnType(Instante);
            b.Property(x => x.DecididaPor).HasColumnName("decidida_por");
            b.Property(x => x.DecididaPorNome).HasColumnName("decidida_por_nome").HasMaxLength(80);
            b.Property(x => x.Observacao).HasColumnName("observacao").HasMaxLength(500);
            b.HasIndex(x => x.GrupoId).HasDatabaseName("ix_pendencias_grupo_id");
        });

        modelo.Entity<ParteDaPendenciaRegistro>(b =>
        {
            b.ToTable("pendencias_partes");
            b.HasKey(x => new { x.PendenciaId, x.PessoaId }).HasName("pk_pendencias_partes");
            b.Property(x => x.PendenciaId).HasColumnName("pendencia_id");
            b.Property(x => x.PessoaId).HasColumnName("pessoa_id");
            b.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(80).IsRequired();
            b.Property(x => x.Valor).HasColumnName("valor").HasColumnType(Dinheiro);
        });

        modelo.Entity<EdicaoDeGrupoRegistro>(b =>
        {
            b.ToTable("edicoes_de_grupo");
            b.HasKey(x => x.Id).HasName("pk_edicoes_de_grupo");
            b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(8).IsRequired();
            b.Property(x => x.GrupoId).HasColumnName("grupo_id");
            b.Property(x => x.AutorId).HasColumnName("autor_id");
            b.Property(x => x.AutorNome).HasColumnName("autor_nome").HasMaxLength(80).IsRequired();
            b.Property(x => x.Em).HasColumnName("em").HasColumnType(Instante);
            b.Property(x => x.Detalhe).HasColumnName("detalhe").HasMaxLength(500).IsRequired();
            b.HasIndex(x => new { x.GrupoId, x.Em }).HasDatabaseName("ix_edicoes_de_grupo_grupo_id_em");
        });

        modelo.Entity<ExclusaoDeGrupoRegistro>(b =>
        {
            b.ToTable("exclusoes_de_grupo");
            b.HasKey(x => x.GrupoId).HasName("pk_exclusoes_de_grupo");
            b.Property(x => x.GrupoId).HasColumnName("grupo_id").ValueGeneratedNever();
            b.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(8).IsRequired();
            b.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(120).IsRequired();
            b.Property(x => x.AutorId).HasColumnName("autor_id");
            b.Property(x => x.AutorNome).HasColumnName("autor_nome").HasMaxLength(80).IsRequired();
            b.Property(x => x.Em).HasColumnName("em").HasColumnType(Instante);
        });

        modelo.Entity<DetalhesDoRatsRegistro>(b =>
        {
            b.ToTable("detalhes_rats");
            b.HasKey(x => x.RatsId).HasName("pk_detalhes_rats");
            b.Property(x => x.RatsId).HasColumnName("rats_id").ValueGeneratedNever();
            b.Property(x => x.Imagem).HasColumnName("imagem");
            b.Property(x => x.ImagemTipo).HasColumnName("imagem_tipo").HasMaxLength(32);
        });

        modelo.Entity<LinkDeConviteRegistro>(b =>
        {
            b.ToTable("links_convite");
            b.HasKey(x => x.Id).HasName("pk_links_convite");
            b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(8).IsRequired();
            b.Property(x => x.GrupoId).HasColumnName("grupo_id");
            b.Property(x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(64).IsRequired();
            b.Property(x => x.TokenCifrado).HasColumnName("token_cifrado").IsRequired();
            b.Property(x => x.Cota).HasColumnName("cota").HasColumnType(Dinheiro);
            b.Property(x => x.CriadoPor).HasColumnName("criado_por");
            b.Property(x => x.CriadoEm).HasColumnName("criado_em").HasColumnType(Instante);
            b.Property(x => x.ExpiraEm).HasColumnName("expira_em").HasColumnType(Instante);
            b.Property(x => x.RevogadoEm).HasColumnName("revogado_em").HasColumnType(Instante);
            b.Property(x => x.Usos).HasColumnName("usos");
            b.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("ux_links_convite_token_hash");
            b.HasIndex(x => x.GrupoId).HasDatabaseName("ix_links_convite_grupo_id");
        });
    }
}
