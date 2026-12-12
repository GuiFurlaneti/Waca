using Waca.Api.Acertos;
using Waca.Api.Autenticacao;
using Waca.Api.Contas;
using Waca.Api.Convites;
using Waca.Api.Grupos;
using Waca.Api.Notificacoes;
using Waca.Api.Painel;
using Waca.Api.Pagamentos;
using Waca.Api.Perfis;
using Waca.Api.Rats;
using Waca.Api.Vaquinhas;
using Waca.Api.Waquinhas;

var builder = WebApplication.CreateBuilder(args);

builder.AdicionarAutenticacaoWaca();
builder.AdicionarContasPublicasWaca();
builder.AdicionarVaquinhasWaca();
builder.AdicionarConvitesWaca();
builder.AdicionarPagamentosWaca();
builder.AdicionarPerfilWaca();
builder.AdicionarWaquinhasWaca();
builder.AdicionarRatsWaca();
builder.AdicionarGruposWaca();
builder.AdicionarAcertosWaca();
builder.AdicionarNotificacoesWaca();

var app = builder.Build();

if (args is [LinhaDeComandoDeAcesso.Definir or LinhaDeComandoDeAcesso.Listar or LinhaDeComandoDeAcesso.ProvisionarAdmin])
{
    Environment.ExitCode = await LinhaDeComandoDeAcesso.ExecutarAsync(args[0], app.Services);
    return;
}

app.UsarAutenticacaoWaca();
app.MapearContasPublicas();
app.RegistrarUltimoAcesso();
app.BloquearGruposExcluidos();
app.MapearVaquinhas();
app.MapearConvites();
app.MapearPagamentos();
app.MapearPerfil();
app.MapearWaquinhas();
app.MapearRats();
app.MapearPainel();
app.MapearGrupos();
app.MapearAcertos();
app.MapearNotificacoes();
app.MapearAdministracao();

app.Run();

/// <summary>Ponto de entrada da API (público para os testes HTTP com WebApplicationFactory).</summary>
public partial class Program;
