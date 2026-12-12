using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Waca.Application.Comum;
using Waca.Application.Perfis;
using Waca.Domain.Perfis;
using Waca.Domain.ObjetosDeValor;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Identidade.Sessoes;

namespace Waca.Api.Autenticacao;

/// <summary><c>Aparelho</c>: celular ou aplicativo instalado, informado pelo próprio site.</summary>
/// <summary>
/// <c>Identificador</c>: e-mail, CPF ou o login do administrador inicial. <c>Cpf</c> é o nome antigo do mesmo campo,
/// mantido para clientes que ainda o enviam.
/// </summary>
public sealed record PedidoDeEntrada(string? Cpf, string? Senha, bool ManterConectado = false, bool Aparelho = false, string? Identificador = null)
{
    public override string ToString() => nameof(PedidoDeEntrada);
}

public sealed record PedidoDeTrocaDeSenha(string? SenhaAtual, string? NovaSenha)
{
    public override string ToString() => nameof(PedidoDeTrocaDeSenha);
}

/// <summary>Só estes três campos: papel, autor e instantes são definidos pelo servidor.</summary>
public sealed record PedidoDeNovoUsuario(string? Nome, string? Cpf, string? Senha)
{
    public override string ToString() => nameof(PedidoDeNovoUsuario);
}

/// <summary>Entrada por CPF e senha e cadastro de contas pelo administrador. Não há cadastro público.</summary>
public static class EndpointsDeAcesso
{
    public const string RotaDeUsuarios = "/api/admin/usuarios";

    private static readonly object Recusa = new { erro = "credenciais_invalidas" };

    public static async Task<IResult> EntrarAsync(
        PedidoDeEntrada? pedido,
        HttpContext contexto,
        ContasPorCpf contas,
        SignInManager<UsuarioWaca> entrada,
        SessoesPersistidas sessoes,
        OpcoesDeSessao opcoesDeSessao,
        WacaIdentidadeDbContext banco,
        TimeProvider relogio,
        CancellationToken ct)
    {
        // O campo recebe o e-mail ou o CPF; a única outra opção é o nome de usuário do administrador inicial.
        var identificador = (pedido?.Identificador ?? pedido?.Cpf)?.Trim();
        var administradorInicial = string.Equals(identificador, UsuarioWaca.LoginDoAdministrador, StringComparison.OrdinalIgnoreCase);
        var porEmail = !administradorInicial && identificador?.Contains('@') == true;
        var email = porEmail ? DadosPessoais.NormalizarEmail(identificador) : null;
        var cpf = administradorInicial || porEmail ? null : DadosPessoais.NormalizarCpf(identificador);
        if (porEmail && email is null)
        {
            return Results.BadRequest(new { erro = "email_invalido" });
        }

        if (!administradorInicial && !porEmail && cpf is null)
        {
            return Results.BadRequest(new { erro = "cpf_invalido" });
        }

        if (pedido!.Senha is not { Length: > 0 and <= ContasPorCpf.TamanhoMaximoDaSenha } senha)
        {
            return Results.BadRequest(Recusa);
        }

        var conta = email is not null ? await contas.AutenticarPorEmailAsync(email, senha, ct)
            : cpf is null ? await contas.AutenticarAdministradorInicialAsync(senha, ct)
            : await contas.AutenticarAsync(cpf, senha, ct);
        if (conta is null)
        {
            return Results.BadRequest(Recusa);
        }

        // Só quem acertou a senha fica sabendo que falta confirmar o e-mail; a sessão não é criada.
        if (!conta.PermiteAcesso())
        {
            return Results.BadRequest(new { erro = "email_nao_confirmado" });
        }

        var politica = !pedido.ManterConectado ? PoliticaDeSessao.Padrao
            : pedido.Aparelho ? PoliticaDeSessao.Aparelho : PoliticaDeSessao.Computador;
        var duracao = opcoesDeSessao.Duracao(politica);
        var agora = relogio.GetUtcNow();
        var sessao = await sessoes.CriarAsync(banco, conta.Id, agora, ct, politica);
        var principal = await entrada.CreateUserPrincipalAsync(conta);
        var identidade = (ClaimsIdentity)principal.Identity!;
        identidade.AddClaim(new Claim(ClaimsDaSessao.Sessao, sessao.Id.ToString()));
        identidade.AddClaim(new Claim(ClaimsDaSessao.Metodo, ClaimsDaSessao.CpfESenha));
        await contexto.SignInAsync(IdentityConstants.ApplicationScheme, principal, new AuthenticationProperties
        {
            IsPersistent = duracao.Persistente,
            IssuedUtc = agora,
            ExpiresUtc = agora + duracao.Inatividade,
        });
        contexto.User = principal;
        ProtecaoContraCsrf.EmitirTokens(contexto);
        return Results.NoContent();
    }

    public static async Task<IResult> TrocarSenhaAsync(PedidoDeTrocaDeSenha? pedido, HttpContext contexto, ContasPorCpf contas, CancellationToken ct)
    {
        if (contexto.Features.Get<ISessaoValidada>() is not { } sessao)
        {
            return Results.Unauthorized();
        }

        if (pedido is not { SenhaAtual: { Length: > 0 and <= ContasPorCpf.TamanhoMaximoDaSenha } atual, NovaSenha: { } nova })
        {
            return Results.BadRequest(new { erro = "senha_atual_incorreta" });
        }

        var resultado = await contas.TrocarSenhaAsync(sessao.PessoaId, atual, nova, ct);
        if (resultado != ResultadoDaTrocaDeSenha.Feita)
        {
            return Results.BadRequest(new { erro = resultado == ResultadoDaTrocaDeSenha.SenhaAtualErrada ? "senha_atual_incorreta" : "senha_recusada" });
        }

        await contexto.SignOutAsync(IdentityConstants.ApplicationScheme);
        ProtecaoContraCsrf.DescartarTokenDeRequisicao(contexto);
        // Aviso por e-mail só para contas com e-mail confirmado e provedor configurado; falhar aqui não desfaz a troca.
        try
        {
            await contexto.RequestServices.GetRequiredService<Waca.Infrastructure.Identidade.Contas.CicloDaConta>().AvisarSenhaAlteradaAsync(sessao.PessoaId, CancellationToken.None);
        }
        catch (Exception falha) when (falha is Microsoft.EntityFrameworkCore.DbUpdateException or Npgsql.NpgsqlException or InvalidOperationException)
        {
            contexto.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(EndpointsDeAcesso))
                .LogWarning("Aviso de senha alterada não enfileirado ({TipoDaFalha}).", falha.GetType().Name);
        }

        return Results.NoContent();
    }

    public static IEndpointRouteBuilder MapearAdministracao(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup(RotaDeUsuarios).RequireAuthorization();
        grupo.MapPost("", CriarUsuarioAsync);
        Waca.Api.Administracao.EndpointsDeUsuariosAdministrativos.Mapear(grupo);
        return rotas;
    }

    private static async Task<IResult> CriarUsuarioAsync(
        PedidoDeNovoUsuario? pedido,
        HttpContext contexto,
        ContasPorCpf contas,
        IRepositorioPerfis perfis,
        Waca.Infrastructure.Administracao.AdministracaoDeUsuarios administracao,
        ILoggerFactory logs,
        CancellationToken ct)
    {
        if (contexto.Features.Get<ISessaoValidada>() is not { } sessao)
        {
            return Results.Unauthorized();
        }

        // A permissão é lida do banco a cada pedido; nada do cliente conta.
        if (!await contas.EhAdministradorAsync(sessao.PessoaId, ct))
        {
            return Results.Json(new { erro = "sem_permissao_de_administrador" }, statusCode: StatusCodes.Status403Forbidden);
        }

        if (DadosPessoais.NormalizarNome(pedido?.Nome) is not { } nome)
        {
            return Invalido("nome");
        }

        if (DadosPessoais.NormalizarCpf(pedido!.Cpf) is not { } cpf)
        {
            return Invalido("cpf");
        }

        if (!ContasPorCpf.SenhaAceitavel(pedido.Senha, cpf))
        {
            return Invalido("senha");
        }

        var (resultado, id) = await contas.CriarAsync(cpf, pedido.Senha!, sessao.PessoaId, administrador: false, ct);
        if (resultado != ResultadoDoAcessoPorCpf.Feito)
        {
            await administracao.RegistrarAsync(sessao.PessoaId, null, "criar_usuario", "cpf", Waca.Infrastructure.Administracao.ResultadoAuditado.Conflito);
            return Results.Json(new { erro = "cpf_ja_cadastrado" }, statusCode: StatusCodes.Status409Conflict);
        }

        try
        {
            await perfis.SalvarAsync(id, new DadosDoPerfil(Nomes.Capitalizar(nome), null, cpf, null, Apelido: Nomes.Capitalizar(nome)), ct);
        }
        catch
        {
            await contas.RemoverRecemCriadaAsync(id);
            throw;
        }

        await administracao.RegistrarAsync(sessao.PessoaId, id, "criar_usuario", "nome,cpf", Waca.Infrastructure.Administracao.ResultadoAuditado.Sucesso);
        logs.CreateLogger(typeof(EndpointsDeAcesso)).LogInformation("Conta {ContaId} criada pelo administrador {AdministradorId}.", id, sessao.PessoaId);
        return Results.Json(new { id }, statusCode: StatusCodes.Status201Created);
    }

    private static IResult Invalido(string campo) => Results.BadRequest(new { erro = "usuario_invalido", campo });
}
