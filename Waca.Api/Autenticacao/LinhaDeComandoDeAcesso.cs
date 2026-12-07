using System.Text;
using Waca.Application.Comum;
using Waca.Application.Perfis;
using Waca.Domain.Perfis;
using Waca.Domain.ObjetosDeValor;
using Waca.Infrastructure.Identidade;

namespace Waca.Api.Autenticacao;

/// <summary>
/// Operações de quem administra o servidor: criar o primeiro administrador e associar CPF e senha a contas antigas.
/// Os dados são digitados no terminal; nada vem de argumentos, para não ficar no histórico do shell.
/// </summary>
public static class LinhaDeComandoDeAcesso
{
    public const string Definir = "definir-acesso";
    public const string Listar = "listar-sem-cpf";
    public const string ProvisionarAdmin = "provisionar-admin";

    public static async Task<int> ExecutarAsync(string comando, IServiceProvider servicos)
    {
        await using var escopo = servicos.CreateAsyncScope();
        var contas = escopo.ServiceProvider.GetRequiredService<ContasPorCpf>();
        if (comando == ProvisionarAdmin)
        {
            var temporaria = PerguntarSenha("Senha temporária do usuário 'admin': ");
            if (temporaria != PerguntarSenha("Repita a senha: ")
                || await contas.CriarAdministradorInicialAsync(temporaria, CancellationToken.None) is not { } administrador)
            {
                Console.WriteLine("Nada foi criado: confira a repetição, o tamanho mínimo (4) e se a base não tem nenhuma conta.");
                return 1;
            }

            await escopo.ServiceProvider.GetRequiredService<IRepositorioPerfis>()
                .SalvarAsync(administrador, new DadosDoPerfil("Admin", null, null, null, Apelido: "Admin"), CancellationToken.None);
            Console.WriteLine("Administrador criado. A senha precisará ser trocada na primeira entrada.");
            return 0;
        }

        if (comando == Listar)
        {
            var semCpf = await contas.SemCpfAsync(CancellationToken.None);
            Console.WriteLine($"{semCpf.Count} conta(s) sem CPF:");
            foreach (var conta in semCpf)
            {
                Console.WriteLine("  " + conta);
            }

            return 0;
        }

        var email = Perguntar("E-mail de uma conta existente (vazio para criar uma conta nova): ");
        var nome = DadosPessoais.NormalizarNome(Perguntar("Nome completo: "));
        var cpf = DadosPessoais.NormalizarCpf(Perguntar("CPF: "));
        if (nome is null || cpf is null)
        {
            Console.WriteLine("Nome ou CPF inválido. Nada foi alterado.");
            return 1;
        }

        var senha = PerguntarSenha($"Senha (mínimo {ContasPorCpf.TamanhoMinimoDaSenha} caracteres): ");
        if (!ContasPorCpf.SenhaAceitavel(senha, cpf) || senha != PerguntarSenha("Repita a senha: "))
        {
            Console.WriteLine("Senha recusada ou diferente da repetição. Nada foi alterado.");
            return 1;
        }

        var admin = Perguntar("Tornar administrador? (s/N): ").Equals("s", StringComparison.OrdinalIgnoreCase);
        var (resultado, id) = email.Length == 0
            ? await contas.CriarAsync(cpf, senha, null, admin, CancellationToken.None)
            : await contas.DefinirAsync(email, cpf, senha, admin, CancellationToken.None);
        if (resultado != ResultadoDoAcessoPorCpf.Feito)
        {
            Console.WriteLine(resultado == ResultadoDoAcessoPorCpf.CpfJaCadastrado ? "Já existe uma conta com esse CPF." : "Conta não encontrada.");
            return 1;
        }

        var perfis = escopo.ServiceProvider.GetRequiredService<IRepositorioPerfis>();
        var atual = await perfis.ObterAsync(id, CancellationToken.None);
        await perfis.SalvarAsync(id, atual with { Nome = atual.Nome ?? Nomes.Capitalizar(nome), Apelido = atual.Apelido ?? atual.Nome ?? Nomes.Capitalizar(nome), Cpf = cpf }, CancellationToken.None);
        Console.WriteLine(admin ? "Acesso de administrador definido." : "Acesso definido.");
        return 0;
    }

    private static string Perguntar(string texto)
    {
        Console.Write(texto);
        return Console.ReadLine()?.Trim() ?? string.Empty;
    }

    private static string PerguntarSenha(string texto)
    {
        Console.Write(texto);
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? string.Empty;
        }

        var senha = new StringBuilder();
        for (var tecla = Console.ReadKey(true); tecla.Key != ConsoleKey.Enter; tecla = Console.ReadKey(true))
        {
            if (tecla.Key == ConsoleKey.Backspace)
            {
                if (senha.Length > 0)
                {
                    senha.Length--;
                }
            }
            else if (!char.IsControl(tecla.KeyChar))
            {
                senha.Append(tecla.KeyChar);
            }
        }

        Console.WriteLine();
        return senha.ToString();
    }
}
