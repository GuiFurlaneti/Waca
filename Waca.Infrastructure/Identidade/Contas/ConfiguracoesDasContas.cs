using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Waca.Infrastructure.Identidade.Contas;

/// <summary>Mapeamento de <c>identidade.tokens_de_conta</c>.</summary>
internal sealed class TokenDeContaConfiguracao : IEntityTypeConfiguration<TokenDeContaRegistro>
{
    internal const string Tabela = "tokens_de_conta";

    public void Configure(EntityTypeBuilder<TokenDeContaRegistro> builder)
    {
        builder.ToTable(Tabela, tabela =>
        {
            tabela.HasCheckConstraint(
                "ck_tokens_de_conta_finalidade",
                $"finalidade IN ('{FinalidadeDoToken.ConfirmacaoDeEmail}', '{FinalidadeDoToken.RedefinicaoDeSenha}', '{FinalidadeDoToken.AssociacaoDeEmail}')");
            tabela.HasCheckConstraint("ck_tokens_de_conta_hash", "octet_length(hash) = 32");
            tabela.HasCheckConstraint("ck_tokens_de_conta_validade", "expira_em > criado_em");
            tabela.HasCheckConstraint("ck_tokens_de_conta_tentativas", "tentativas >= 0");
            tabela.HasCheckConstraint("ck_tokens_de_conta_email", "email_normalizado <> ''");
        });

        builder.HasKey(t => t.Id).HasName("pk_tokens_de_conta");
        builder.Property(t => t.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(t => t.PessoaId).HasColumnName("pessoa_id").IsRequired();
        builder.Property(t => t.Finalidade).HasColumnName("finalidade").HasMaxLength(30).IsRequired();
        builder.Property(t => t.Hash).HasColumnName("hash").IsRequired();
        builder.Property(t => t.EmailNormalizado).HasColumnName("email_normalizado").HasMaxLength(256).IsRequired();
        builder.Property(t => t.CriadoEm).HasColumnName("criado_em").IsRequired();
        builder.Property(t => t.ExpiraEm).HasColumnName("expira_em").IsRequired();
        builder.Property(t => t.ConsumidoEm).HasColumnName("consumido_em");
        builder.Property(t => t.InvalidadoEm).HasColumnName("invalidado_em");
        builder.Property(t => t.Tentativas).HasColumnName("tentativas").HasDefaultValue(0);
        builder.Property(t => t.DadosProtegidos).HasColumnName("dados_protegidos");

        builder.HasOne<UsuarioWaca>()
            .WithMany()
            .HasForeignKey(t => t.PessoaId)
            .HasConstraintName("fk_tokens_de_conta_pessoa")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(t => t.Hash).IsUnique().HasDatabaseName("ux_tokens_de_conta_hash");
        builder.HasIndex(t => new { t.PessoaId, t.Finalidade, t.CriadoEm }).HasDatabaseName("ix_tokens_de_conta_pessoa_finalidade");
        builder.HasIndex(t => t.ExpiraEm).HasDatabaseName("ix_tokens_de_conta_expira_em");
    }
}

/// <summary>Mapeamento de <c>identidade.emails_pendentes</c>.</summary>
internal sealed class EmailPendenteConfiguracao : IEntityTypeConfiguration<EmailPendenteRegistro>
{
    internal const string Tabela = "emails_pendentes";

    public void Configure(EntityTypeBuilder<EmailPendenteRegistro> builder)
    {
        builder.ToTable(Tabela, tabela =>
        {
            tabela.HasCheckConstraint("ck_emails_pendentes_modelo", "modelo IN ('confirmacao', 'redefinicao', 'senha_alterada', 'associacao')");
            tabela.HasCheckConstraint("ck_emails_pendentes_prazo", "enviar_ate > criado_em");
            tabela.HasCheckConstraint("ck_emails_pendentes_tentativas", "tentativas >= 0");
        });

        builder.HasKey(e => e.Id).HasName("pk_emails_pendentes");
        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(e => e.Modelo).HasColumnName("modelo").HasMaxLength(20).IsRequired();
        builder.Property(e => e.PessoaId).HasColumnName("pessoa_id");
        builder.Property(e => e.ConteudoProtegido).HasColumnName("conteudo_protegido");
        builder.Property(e => e.CriadoEm).HasColumnName("criado_em").IsRequired();
        builder.Property(e => e.EnviarAte).HasColumnName("enviar_ate").IsRequired();
        builder.Property(e => e.ProximaTentativaEm).HasColumnName("proxima_tentativa_em").IsRequired();
        builder.Property(e => e.Tentativas).HasColumnName("tentativas").HasDefaultValue(0);
        builder.Property(e => e.EnviadoEm).HasColumnName("enviado_em");
        builder.Property(e => e.DescartadoEm).HasColumnName("descartado_em");
        builder.Property(e => e.UltimoErro).HasColumnName("ultimo_erro").HasMaxLength(40);
        builder.Property(e => e.IdNoProvedor).HasColumnName("id_no_provedor").HasMaxLength(100);

        // Sem chave estrangeira: a fila não impede excluir uma conta pendente; o conteúdo já é apagado ao enviar.
        builder.HasIndex(e => e.ProximaTentativaEm)
            .HasDatabaseName("ix_emails_pendentes_fila")
            .HasFilter("enviado_em IS NULL AND descartado_em IS NULL");
        builder.HasIndex(e => e.CriadoEm).HasDatabaseName("ix_emails_pendentes_criado_em");
    }
}
