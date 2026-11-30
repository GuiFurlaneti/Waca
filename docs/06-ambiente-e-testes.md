# 06 — Ambiente, execução e testes

## Pré-requisitos

| Software | Versão | Para quê |
|---|---|---|
| .NET SDK | **10.0.x** (a CI usa `10.0.x`; o desenvolvimento usou o SDK 10.0.300). Não há `global.json` | Build, testes, API |
| Docker | Engine **local** (socket Unix, *named pipe* do Windows ou TCP em loopback). Docker remoto é recusado pelos testes | Testes de PostgreSQL (Testcontainers) e banco local |
| Git | qualquer versão recente | — |
| `dotnet-ef` | **10.0.15**, instalado em pasta local (`--tool-path`) | Gerar ou aplicar migrations |

## Comandos básicos

```bash
dotnet restore Waca.slnx
dotnet build Waca.slnx --configuration Release --no-restore
dotnet test Waca.slnx --configuration Release --no-build
dotnet list Waca.slnx package --vulnerable --include-transitive
```

São os mesmos passos da CI (`.github/workflows/dotnet-ci.yml`).

## Testes

Contagem vigente (`main` em `7b76178`, CI [46436207510](https://github.com/GuiFurlaneti/Waca/actions/runs/46436207510), 30/11/2026):

| Projeto | Testes | Executáveis sem Docker | Dependem de PostgreSQL (Docker) |
|---|---:|---:|---:|
| `Waca.Domain.Tests` | 156 | 156 | 0 |
| `Waca.Application.Tests` | 48 | 48 | 0 |
| `Waca.Infrastructure.Tests` | 343 | 181 | 162 |
| `Waca.Api.Tests` | 64 | 14 | 50 |
| **Total** | **611** | **399** | **212** |

Os 212 testes de PostgreSQL foram aprovados **na CI**. Na máquina usada para esta documentação, que não tem Docker, eles não rodaram. As colunas "sem Docker" foram observadas nessa máquina.

Histórico: antes do MVP-04C2 (`main` em `5ad09e5`), a suíte tinha 583 testes (Infrastructure 338, Api 41), dos quais 394 eram executáveis sem Docker.

### Docker e Testcontainers

- Os testes de banco sobem `postgres:16.13` (fixado por digest), com **senha aleatória por execução** e porta dinâmica publicada só em `127.0.0.1`.
- Cada teste cria o próprio banco `waca_teste_<32 hex>` e o remove no fim. Não há conexão com nenhum outro servidor PostgreSQL e não há variável para apontar outro servidor. Detalhes em `Waca.Infrastructure.Tests/LEIA-ME.md`.
- Os testes HTTP (`Waca.Api.Tests`) usam a API real (`WebApplicationFactory<Program>`) com Identity, cookies, antiforgery, rate limiter e PostgreSQL. Só são substituídos o relógio (`RelogioDeTeste`), a entrega de código (`CaixaDeTeste`) e o destino dos logs.

### Como interpretar `DockerUnavailableException`

Sem Docker, **todos** os testes que dependem de PostgreSQL falham com `DockerUnavailableException`. Eles **não** são ignorados nem dados como aprovados.

- **Na sua máquina sem Docker:** essas falhas indicam ambiente indisponível, não defeito. Confira no relatório TRX (`--logger trx`) se **todas** as falhas são desse tipo e se a quantidade bate com a tabela acima. Qualquer outra falha é real.
- **Nunca** declare aprovado um teste de banco que não rodou. A prova da suíte completa é a CI.

### Concorrência nos testes

Os testes de concorrência não dependem de tempo fixo. Eles seguram bloqueios reais do PostgreSQL e esperam até que as conexões estejam bloqueadas, observando `pg_stat_activity` com limite de 30 s (helper `Waca.Api.Tests/Infraestrutura/BloqueiosDeTeste.cs`).

## Configuração (sem segredos versionados)

Nenhuma credencial está no repositório. A API lê a configuração padrão do ASP.NET Core: `appsettings*.json` e variáveis de ambiente com `__` no lugar de `:`.

| Chave | Obrigatória | Exemplo de valor (fictício) |
|---|---|---|
| `ConnectionStrings:Identidade` | sim | `Host=127.0.0.1;Port=5432;Database=waca_dev;Username=postgres;Password=<senha-local>` |
| `Waca:Desafios:Chave:VersaoAtual` | sim | `1` |
| `Waca:Desafios:Chave:Chaves:1` | sim | Base64 de 32 bytes aleatórios, gerado por você |
| `Waca:Desafios:Parametros:*` | não | Ver o doc 05 |
| `Waca:Sessao:Inatividade` / `TetoAbsoluto` | não | `08:00:00` / `7.00:00:00` |
| `Waca:LimitePorIp:PermissoesPorJanela` / `Janela` | não | `10` / `00:01:00` |
| `Waca:Proxy:ProxiesConfiaveis` / `RedesConfiaveis` | não | Só atrás de proxy reverso conhecido |
| `Waca:DataProtection:CaminhoDoCertificado` / `SenhaDoCertificado` | fora de Development | — |
| `Waca:Desenvolvimento:DiretorioDeEmails` | não | Padrão: `%LOCALAPPDATA%/Waca/emails-desenvolvimento` |

Gerar uma chave HMAC local:

```bash
openssl rand -base64 32
```

```powershell
$b = New-Object byte[] 32; [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
```

Prefira variáveis de ambiente da sessão do terminal. **Não** grave connection strings nem chaves em `appsettings*.json`. O projeto não tem `UserSecretsId`; configurá-lo é uma alteração de código que precisa ser aprovada.

## Teste manual do login com arquivos `.eml` (Development)

> **Não validado manualmente:** o fluxo é coberto pelos testes automatizados, mas não há registro de execução manual com banco real. Valide e corrija este roteiro na primeira execução.

1. Prepare o banco local e aplique as migrations de identidade (doc 04).
2. Confie no certificado HTTPS de desenvolvimento: `dotnet dev-certs https --trust`. O cookie `__Host-` exige HTTPS.
3. No terminal, defina as variáveis (exemplo em PowerShell):
   ```powershell
   $env:ConnectionStrings__Identidade = "Host=127.0.0.1;Port=5432;Database=waca_dev;Username=postgres;Password=<senha-local>"
   $env:Waca__Desafios__Chave__VersaoAtual = "1"
   $env:Waca__Desafios__Chave__Chaves__1 = "<chave Base64 gerada>"
   ```
4. Inicie a API em Development pelo perfil HTTPS: `dotnet run --project Waca.Api --launch-profile https`. Ela escuta em `https://localhost:7036`.
5. Com um cliente que guarde cookies (por exemplo `curl -c jar.txt -b jar.txt`, ou o `Waca.Api.http` do Visual Studio/VS Code):
   1. `GET /api/autenticacao/antiforgery` e copie o valor do cookie `XSRF-TOKEN`;
   2. `POST /api/autenticacao/codigo` com `X-XSRF-TOKEN: <valor>` e `{ "email": "voce@exemplo.com" }`, e guarde a `referencia`;
   3. abra o `.eml` mais recente em `%LOCALAPPDATA%/Waca/emails-desenvolvimento` (o nome do arquivo é a referência, sem hífens) e leia o código;
   4. `POST /api/autenticacao/confirmar` com `{ "referencia", "email", "codigo" }` e o mesmo cabeçalho;
   5. leia o **novo** `XSRF-TOKEN` (ele é renovado no login) e chame `GET /api/autenticacao/eu`.
6. Para sair: `POST /api/autenticacao/sair` (só esta sessão) ou `POST /api/autenticacao/sair-todos` (todas as sessões da conta), com o `X-XSRF-TOKEN` atual. A resposta é 204, o cookie de sessão é apagado e o `XSRF-TOKEN` é descartado. Um novo login começa de novo pelo passo 5.1.
7. O `Waca.Api.http` documenta só os passos 1 e 2.

O diretório de e-mails contém códigos válidos por 10 minutos: não compartilhe nem versione esse conteúdo.

## Falhas comuns

| Sintoma | Causa provável |
|---|---|
| `DockerUnavailableException` nos testes | Docker ausente ou parado; ver acima |
| A API não inicia: "Configuração insegura para o ambiente ..." | `ASPNETCORE_ENVIRONMENT` diferente de `Development`. **É intencional**: não há provedor de e-mail aprovado |
| "A connection string 'Identidade' é obrigatória" | Falta `ConnectionStrings__Identidade` |
| Erro de chave de desafio ("Nenhuma chave...", "Base64 válido", "trivial") | Chave ausente, inválida, curta, longa ou repetida entre versões |
| `relation "identidade.desafios_acesso" does not exist` | Migrations de identidade não aplicadas no banco local |
| `400 {"erro":"requisicao_invalida"}` em POST | Falta `X-XSRF-TOKEN`, o token pertence a outra identidade, ou é o token anônimo usado depois do login |
| `202` no `/codigo`, mas nenhum `.eml` novo | A cota de emissão foi atingida (60 s entre emissões, 3 em 15 min, 10 em 24 h); a resposta é sempre 202 de propósito |
| `429` | Limite por IP (10/min) |
| Cookie de sessão não volta | Acesso por HTTP em vez de HTTPS (`__Host-` exige `Secure`) |

## CI

- Workflow **`.NET CI`**, job **`Build and test`**, disparado em `pull_request` e `push` para `main`. Roda em `ubuntu-24.04`, que tem Docker, com timeout de 15 min.
- O ruleset **`protecao-main`** (id 28082927) está ativo para `main`: exige PR, exige o check obrigatório, bloqueia exclusão e bloqueia *non-fast-forward*.
- **Como auditar uma execução:** não confie só no ícone verde. Abra o log do passo *Test (Release)* e confira:
  - o evento e o commit (head);
  - `Restored` para os 8 projetos;
  - `0 Warning(s)` e `0 Error(s)` no build;
  - em cada projeto, `Total tests` igual a `Passed`, sem `Skipped`;
  - os nomes dos testes novos com `Passed`.
- Processo usado até aqui: um PR por etapa, auditoria independente, merge **por merge commit** (nunca *squash* ou *rebase*), sem *force push*, sem apagar branches e sem auto-merge.
