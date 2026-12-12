using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Waca.Infrastructure.Identidade.Desafios;

namespace Waca.Infrastructure.Identidade;

public enum ResultadoDaTrocaDeSenha
{
    Feita,
    SenhaAtualErrada,
    SenhaRecusada,
}

public enum ResultadoDoAcessoPorCpf
{
    Feito,
    CpfJaCadastrado,
    ContaNaoEncontrada,
}

/// <summary>
/// Contas que entram por CPF e senha. O CPF recebido já vem validado e com 11 dígitos; a tabela de contas guarda só o
/// índice (HMAC) usado para procurar e impedir duplicidade, e o perfil guarda o CPF cifrado.
/// </summary>
public sealed class ContasPorCpf(WacaIdentidadeDbContext contexto, ChaveiroDeDesafios chaveiro, TimeProvider relogio)
{
    public const int TamanhoMinimoDaSenha = PoliticaDeSenha.Minimo;
    public const int TamanhoMaximoDaSenha = PoliticaDeSenha.Maximo;
    public const int TamanhoMinimoDaSenhaTemporaria = 4;
    public const int FalhasAteBloquear = 5;
    public static readonly TimeSpan Bloqueio = TimeSpan.FromMinutes(15);

    private const string IndiceUnico = "IX_AspNetUsers_CpfIndice";

    // Verificado quando o CPF não existe, para o tempo de resposta não revelar quem tem conta.
    private static readonly string HashDeComparacao = HashDeSenha.Gerar(Guid.NewGuid().ToString("N"));

    /// <summary>Senha nova aceita pela <see cref="PoliticaDeSenha"/>. Não vale para conferir senhas já gravadas.</summary>
    public static bool SenhaAceitavel(string? senha, string cpf) => PoliticaDeSenha.Aceita(senha, cpf.Length == 0 ? null : cpf);

    /// <summary>A conta, se o CPF e a senha conferirem e ela puder entrar; nulo em qualquer outro caso.</summary>
    public Task<UsuarioWaca?> AutenticarAsync(string cpf, string senha, CancellationToken ct)
    {
        var indice = Indice(cpf);
        return ConferirAsync(contexto.Users.Where(u => u.CpfIndice == indice), senha, ct);
    }

    /// <summary>
    /// Entrada por e-mail e senha (contas do cadastro público ou que associaram um e-mail). Devolve a conta mesmo com
    /// e-mail ainda não confirmado: quem chama decide (a sessão nunca é criada sem confirmação).
    /// </summary>
    public Task<UsuarioWaca?> AutenticarPorEmailAsync(string email, string senha, CancellationToken ct)
    {
        var normalizado = email.Trim().ToUpperInvariant();
        return ConferirAsync(contexto.Users.Where(u => u.NormalizedEmail == normalizado), senha, ct);
    }

    public Task<UsuarioWaca?> AutenticarAdministradorInicialAsync(string senha, CancellationToken ct) =>
        ConferirAsync(
            contexto.Users.Where(u => u.NormalizedUserName == UsuarioWaca.LoginDoAdministrador.ToUpper() && u.Papel == UsuarioWaca.PapelDeAdministrador),
            senha,
            ct);

    /// <summary>
    /// Cria o administrador inicial com senha temporária, que precisa ser trocada na primeira entrada. Só funciona em
    /// base sem nenhuma conta.
    /// </summary>
    public async Task<Guid?> CriarAdministradorInicialAsync(string senhaTemporaria, CancellationToken ct)
    {
        if (senhaTemporaria.Length is < TamanhoMinimoDaSenhaTemporaria or > TamanhoMaximoDaSenha || await contexto.Users.AnyAsync(ct))
        {
            return null;
        }

        var agora = relogio.GetUtcNow().ToUniversalTime();
        var conta = UsuarioWaca.AdministradorInicial(Guid.CreateVersion7(agora));
        conta.PasswordHash = HashDeSenha.Gerar(senhaTemporaria);
        conta.SecurityStamp = Convert.ToHexString(RandomNumberGenerator.GetBytes(20));
        conta.TrocarSenha = true;
        conta.CriadaEm = agora;
        contexto.Users.Add(conta);
        return await SalvarAsync(ct) == ResultadoDoAcessoPorCpf.Feito ? conta.Id : null;
    }

    /// <summary>Troca a própria senha. A troca do security stamp encerra todas as sessões abertas.</summary>
    public async Task<ResultadoDaTrocaDeSenha> TrocarSenhaAsync(Guid pessoaId, string atual, string nova, CancellationToken ct)
    {
        var conta = await contexto.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == pessoaId, ct);
        if (conta?.PasswordHash is null || !HashDeSenha.Confere(atual, conta.PasswordHash))
        {
            return ResultadoDaTrocaDeSenha.SenhaAtualErrada;
        }

        var digitos = new string([.. nova.Where(char.IsAsciiDigit)]);
        if (!SenhaAceitavel(nova, string.Empty) || nova == atual || (digitos.Length == 11 && Indice(digitos) == conta.CpfIndice))
        {
            return ResultadoDaTrocaDeSenha.SenhaRecusada;
        }

        var hash = HashDeSenha.Gerar(nova);
        var stamp = Convert.ToHexString(RandomNumberGenerator.GetBytes(20));
        await contexto.Users.Where(u => u.Id == pessoaId).ExecuteUpdateAsync(
            s => s.SetProperty(u => u.PasswordHash, hash).SetProperty(u => u.SecurityStamp, stamp).SetProperty(u => u.TrocarSenha, false), ct);
        return ResultadoDaTrocaDeSenha.Feita;
    }

    private async Task<UsuarioWaca?> ConferirAsync(IQueryable<UsuarioWaca> busca, string senha, CancellationToken ct)
    {
        var conta = await busca.AsNoTracking().SingleOrDefaultAsync(ct);
        var confere = HashDeSenha.Confere(senha, conta?.PasswordHash ?? HashDeComparacao);
        var agora = relogio.GetUtcNow();
        if (conta is null || conta.Estado != EstadoConta.Ativa || conta.LockoutEnd > agora)
        {
            return null;
        }

        var daConta = contexto.Users.Where(u => u.Id == conta.Id);
        if (!confere)
        {
            await daConta.ExecuteUpdateAsync(s => s.SetProperty(u => u.AccessFailedCount, u => u.AccessFailedCount + 1), ct);
            DateTimeOffset? ate = agora.ToUniversalTime() + Bloqueio;
            await daConta.Where(u => u.AccessFailedCount >= FalhasAteBloquear)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.LockoutEnd, ate).SetProperty(u => u.AccessFailedCount, 0), ct);
            return null;
        }

        if (conta.AccessFailedCount > 0)
        {
            await daConta.ExecuteUpdateAsync(s => s.SetProperty(u => u.AccessFailedCount, 0), ct);
        }

        return conta;
    }

    /// <summary>Cria uma conta ativa. Administrador só é criado pela linha de comando.</summary>
    public async Task<(ResultadoDoAcessoPorCpf Resultado, Guid Id)> CriarAsync(string cpf, string senha, Guid? criadaPor, bool administrador, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow().ToUniversalTime();
        var conta = UsuarioWaca.SemEmail(Guid.CreateVersion7(agora));
        Preencher(conta, cpf, senha);
        conta.Papel = administrador ? UsuarioWaca.PapelDeAdministrador : UsuarioWaca.PapelComum;
        conta.CriadaEm = agora;
        conta.CriadaPor = criadaPor;
        contexto.Users.Add(conta);
        return (await SalvarAsync(ct), conta.Id);
    }

    /// <summary>Associa CPF e senha a uma conta que já existe (regularização manual). Troca o security stamp.</summary>
    public async Task<(ResultadoDoAcessoPorCpf Resultado, Guid Id)> DefinirAsync(string email, string cpf, string senha, bool administrador, CancellationToken ct)
    {
        var normalizado = email.Trim().ToUpperInvariant();
        var conta = await contexto.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalizado, ct);
        if (conta is null)
        {
            return (ResultadoDoAcessoPorCpf.ContaNaoEncontrada, Guid.Empty);
        }

        Preencher(conta, cpf, senha);
        if (administrador)
        {
            conta.Papel = UsuarioWaca.PapelDeAdministrador;
        }

        return (await SalvarAsync(ct), conta.Id);
    }

    public Task<bool> EhAdministradorAsync(Guid pessoaId, CancellationToken ct) =>
        contexto.Users.AsNoTracking().AnyAsync(u => u.Id == pessoaId && u.Papel == UsuarioWaca.PapelDeAdministrador && u.Estado == EstadoConta.Ativa, ct);

    public Task<bool> TemCpfAsync(Guid pessoaId, CancellationToken ct) =>
        contexto.Users.AsNoTracking().AnyAsync(u => u.Id == pessoaId && u.CpfIndice != null, ct);

    public async Task<IReadOnlyList<string>> SemCpfAsync(CancellationToken ct) =>
        await contexto.Users.AsNoTracking().Where(u => u.CpfIndice == null).OrderBy(u => u.Email).Select(u => u.Email ?? u.UserName!).ToListAsync(ct);

    /// <summary>
    /// Troca o CPF de acesso (só o índice; o perfil guarda o CPF cifrado). Não mexe no identificador, na senha nem nas sessões.
    /// Devolve o índice anterior, para desfazer se a gravação do perfil falhar.
    /// </summary>
    public async Task<(ResultadoDoAcessoPorCpf Resultado, string? IndiceAnterior)> TrocarCpfAsync(Guid pessoaId, string cpf, CancellationToken ct)
    {
        var atual = await contexto.Users.AsNoTracking().Where(u => u.Id == pessoaId).Select(u => new { u.CpfIndice }).SingleOrDefaultAsync(ct);
        if (atual is null)
        {
            return (ResultadoDoAcessoPorCpf.ContaNaoEncontrada, null);
        }

        var indice = Indice(cpf);
        try
        {
            await contexto.Users.Where(u => u.Id == pessoaId).ExecuteUpdateAsync(s => s.SetProperty(u => u.CpfIndice, indice), ct);
            return (ResultadoDoAcessoPorCpf.Feito, atual.CpfIndice);
        }
        catch (Exception e) when (e is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } || e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return (ResultadoDoAcessoPorCpf.CpfJaCadastrado, null);
        }
    }

    /// <summary>Volta o índice do CPF ao valor que tinha antes de <see cref="TrocarCpfAsync"/>.</summary>
    public Task RestaurarCpfAsync(Guid pessoaId, string? indiceAnterior) =>
        contexto.Users.Where(u => u.Id == pessoaId).ExecuteUpdateAsync(s => s.SetProperty(u => u.CpfIndice, indiceAnterior), CancellationToken.None);

    /// <summary>Se a senha, só com os dígitos, é o CPF da conta cujo índice foi informado.</summary>
    public bool SenhaEhOCpf(string senha, string? indiceDoCpf)
    {
        var digitos = new string([.. senha.Where(char.IsAsciiDigit)]);
        return digitos.Length == 11 && indiceDoCpf is not null && Indice(digitos) == indiceDoCpf;
    }

    /// <summary>Desfaz uma criação cujo restante falhou.</summary>
    public Task RemoverRecemCriadaAsync(Guid id) => contexto.Users.Where(u => u.Id == id).ExecuteDeleteAsync(CancellationToken.None);

    private void Preencher(UsuarioWaca conta, string cpf, string senha)
    {
        conta.CpfIndice = Indice(cpf);
        conta.PasswordHash = HashDeSenha.Gerar(senha);
        conta.SecurityStamp = Convert.ToHexString(RandomNumberGenerator.GetBytes(20));
        conta.AccessFailedCount = 0;
        conta.LockoutEnd = null;
    }

    private async Task<ResultadoDoAcessoPorCpf> SalvarAsync(CancellationToken ct)
    {
        try
        {
            await contexto.SaveChangesAsync(ct);
            return ResultadoDoAcessoPorCpf.Feito;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: IndiceUnico })
        {
            return ResultadoDoAcessoPorCpf.CpfJaCadastrado;
        }
        finally
        {
            contexto.ChangeTracker.Clear();
        }
    }

    internal string Indice(string cpf) => Convert.ToHexString(HMACSHA256.HashData(chaveiro.Derivar("waca:cpf:v1"), Encoding.ASCII.GetBytes(cpf)));
}
