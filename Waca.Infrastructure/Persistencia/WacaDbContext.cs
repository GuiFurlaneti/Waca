using Microsoft.EntityFrameworkCore;
using Waca.Infrastructure.Persistencia.Configuracoes;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia;

/// <summary>
/// Contexto do EF Core para o PostgreSQL do Waca.
/// </summary>
/// <remarks>
/// <para>
/// Deve ser usado com tempo de vida curto (um por requisição ou operação), nunca como singleton.
/// O EF Core abre a conexão só durante cada comando e a devolve ao pool em seguida.
/// </para>
/// <para>
/// A connection string não fica no código: quem registra o contexto deve fornecê-la por configuração
/// segura (variável de ambiente ou cofre de segredos). O esquema é criado apenas por migrations;
/// nada é aplicado automaticamente na inicialização.
/// </para>
/// </remarks>
public sealed class WacaDbContext(DbContextOptions<WacaDbContext> options) : DbContext(options)
{
    internal DbSet<VaquinhaRegistro> Vaquinhas => Set<VaquinhaRegistro>();

    internal DbSet<IdempotenciaVaquinhaRegistro> Idempotencias => Set<IdempotenciaVaquinhaRegistro>();

    internal DbSet<ConviteRegistro> Convites => Set<ConviteRegistro>();

    internal DbSet<ParticipacaoRegistro> Participacoes => Set<ParticipacaoRegistro>();

    internal DbSet<PagamentoRegistro> Pagamentos => Set<PagamentoRegistro>();

    internal DbSet<AlteracaoCotaRegistro> AlteracoesDeCota => Set<AlteracaoCotaRegistro>();

    internal DbSet<PerfilRegistro> Perfis => Set<PerfilRegistro>();

    internal DbSet<AuditoriaAdministrativaRegistro> AuditoriaAdministrativa => Set<AuditoriaAdministrativaRegistro>();

    internal DbSet<ChavePixRegistro> ChavesPix => Set<ChavePixRegistro>();

    internal DbSet<DetalhesDaVaquinhaRegistro> Detalhes => Set<DetalhesDaVaquinhaRegistro>();

    internal DbSet<RatsRegistro> Rats => Set<RatsRegistro>();
    internal DbSet<MembroDeRatsRegistro> MembrosDeRats => Set<MembroDeRatsRegistro>();
    internal DbSet<ConviteDeRatsRegistro> ConvitesDeRats => Set<ConviteDeRatsRegistro>();
    internal DbSet<OperacaoDeRatsRegistro> OperacoesDeRats => Set<OperacaoDeRatsRegistro>();
    internal DbSet<ParcelaDeRatsRegistro> ParcelasDeRats => Set<ParcelaDeRatsRegistro>();
    internal DbSet<LancamentoDeRatsRegistro> LancamentosDeRats => Set<LancamentoDeRatsRegistro>();

    internal DbSet<AcertoRegistro> Acertos => Set<AcertoRegistro>();
    internal DbSet<AlteracaoDeAcertoRegistro> AlteracoesDeAcertos => Set<AlteracaoDeAcertoRegistro>();
    internal DbSet<PagamentoDeAcertoRegistro> PagamentosDeAcertos => Set<PagamentoDeAcertoRegistro>();

    internal DbSet<AdministradorDeGrupoRegistro> Administradores => Set<AdministradorDeGrupoRegistro>();
    internal DbSet<UltimoAcessoRegistro> UltimosAcessos => Set<UltimoAcessoRegistro>();
    internal DbSet<SaidaRegistro> Saidas => Set<SaidaRegistro>();
    internal DbSet<PendenciaRegistro> Pendencias => Set<PendenciaRegistro>();
    internal DbSet<ParteDaPendenciaRegistro> PartesDePendencia => Set<ParteDaPendenciaRegistro>();
    internal DbSet<EdicaoDeGrupoRegistro> EdicoesDeGrupo => Set<EdicaoDeGrupoRegistro>();
    internal DbSet<DetalhesDoRatsRegistro> DetalhesDeRats => Set<DetalhesDoRatsRegistro>();
    internal DbSet<ExclusaoDeGrupoRegistro> ExclusoesDeGrupo => Set<ExclusaoDeGrupoRegistro>();
    internal DbSet<LinkDeConviteRegistro> LinksDeConvite => Set<LinkDeConviteRegistro>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new VaquinhaRegistroConfiguracao());
        modelBuilder.ApplyConfiguration(new IdempotenciaVaquinhaRegistroConfiguracao());
        modelBuilder.ApplyConfiguration(new ConviteRegistroConfiguracao());
        modelBuilder.ApplyConfiguration(new ParticipacaoRegistroConfiguracao());
        modelBuilder.ApplyConfiguration(new PagamentoRegistroConfiguracao());
        modelBuilder.ApplyConfiguration(new AlteracaoCotaRegistroConfiguracao());
        modelBuilder.ApplyConfiguration(new PerfilRegistroConfiguracao());
        modelBuilder.ApplyConfiguration(new ChavePixRegistroConfiguracao());
        modelBuilder.ApplyConfiguration(new DetalhesDaVaquinhaRegistroConfiguracao());
        RatsConfiguracoes.Aplicar(modelBuilder);
        GruposConfiguracoes.Aplicar(modelBuilder);
        AcertosConfiguracoes.Aplicar(modelBuilder);
        NotificacaoConfiguracoes.Aplicar(modelBuilder);
        AuditoriaConfiguracoes.Aplicar(modelBuilder);

        // Grupos excluídos somem de toda consulta feita pelo EF; as consultas em SQL filtram por conta própria.
        modelBuilder.Entity<VaquinhaRegistro>().HasQueryFilter(v => !ExclusoesDeGrupo.Any(e => e.GrupoId == v.Id));
        modelBuilder.Entity<RatsRegistro>().HasQueryFilter(r => !ExclusoesDeGrupo.Any(e => e.GrupoId == r.Id));
    }
}
