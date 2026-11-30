# 03 — Arquitetura

> Tudo aqui foi conferido no código da `main` em `7b76178` (30/11/2026), que já inclui o logout (PR #15).

## Projetos e dependências

Solução: `Waca.slnx` (8 projetos, .NET 10, `net10.0`).

```mermaid
flowchart BT
  Domain[Waca.Domain<br/>sem dependências]
  Application[Waca.Application] --> Domain
  Infrastructure[Waca.Infrastructure<br/>EF Core, Npgsql, Identity, Data Protection] --> Application
  Infrastructure --> Domain
  Api[Waca.Api<br/>ASP.NET Core Minimal API] --> Application
  Api --> Infrastructure

  DomainTests[Waca.Domain.Tests] --> Domain
  ApplicationTests[Waca.Application.Tests] --> Application
  InfraTests[Waca.Infrastructure.Tests<br/>Testcontainers] --> Infrastructure
  ApiTests[Waca.Api.Tests<br/>WebApplicationFactory] --> Api
  ApiTests --> InfraTests
```

| Projeto | Responsabilidade | Pacotes relevantes |
|---|---|---|
| `Waca.Domain` | Regras de negócio puras, sem I/O | nenhum |
| `Waca.Application` | Casos de uso, portas (`IRepositorioVaquinhas`, `IAtorAtual`, `IGeradorDeIdentificadores`) | nenhum |
| `Waca.Infrastructure` | PostgreSQL (dois `DbContext`), Identity, desafios de acesso, sessões persistidas | EF Core 10.0.15, Npgsql 10.0.4, Identity.EntityFrameworkCore 10.0.15, DataProtection.EntityFrameworkCore 10.0.15, EF Design 10.0.15 (só design-time) |
| `Waca.Api` | Composição, pipeline HTTP, endpoints de autenticação | SDK Web (sem pacotes extras) |
| `*.Tests` | xUnit v3 (`xunit.v3.mtp-off` 4.0.3), `Microsoft.NET.Test.Sdk` 18.12.0 | Testcontainers.PostgreSql 4.17.0; Mvc.Testing 10.0.15 (Api.Tests) |

Regras verificadas por testes de arquitetura:

- `Waca.Domain` não referencia outros projetos Waca (`DependenciasDoDominioTests`) nem Identity ou Data Protection (`ArquiteturaDaIdentidadeTests`). O `.csproj` do Domain não declara nenhum pacote.
- `Waca.Infrastructure` depende só de Application e Domain e usa só a `Vaquinha` nova; o modelo EF das vaquinhas tem apenas a tabela aprovada (`InfrastructureArquiteturaTests`).
- `Waca.Application` depende só de Domain, usa somente o agregado novo `Waca.Domain.Vaquinhas.Vaquinha` e não usa Identity nem Infrastructure (`DependenciasDaApplicationTests`).
- `Waca.Infrastructure` não depende da API nem de assemblies de autenticação HTTP, não emite sessões nem tem endpoints, e não altera o contrato `IAtorAtual` (`InfrastructureArquiteturaTests`, `ArquiteturaDaIdentidadeTests`, `ArquiteturaDosDesafiosTests`).

## Modelos do domínio

| Tipo | Namespace | Situação |
|---|---|---|
| `ValorMonetario` | `Waca.Domain.ObjetosDeValor` | Em uso. `readonly record struct`, BRL, centavos exatos, não negativo |
| `Participacao`, `Pagamento`, `StatusPagamento`, `AlteracaoCota`, `EstadoPagamento`, `EstadoAlteracaoCota` | `Waca.Domain.Participacoes` | Implementados e testados; **ainda não usados** pela Application, pela Infrastructure nem pela API |
| `Vaquinha` (nova) | `Waca.Domain.Vaquinhas` | Em uso pela Application e pela persistência. `Id`, `Nome`, `OrganizadorId`, `CriadaEm`; sem setters |
| `Vaquinha`, `Membro`, `Aporte`, `Gasto`, `TipoVaquinha` | `Waca.Domain.Entidades` | **Legado** do esqueleto inicial (`int` ids, setters públicos, `DateTime.Now`, `Meta`, `Gasto`). Não são usados pela Application, pela Infrastructure nem pela API. Contradizem D-07 e D-08. A remoção precisa de missão própria (PR #8) |

> Atenção à ambiguidade: existem duas classes `Vaquinha`. Use sempre `Waca.Domain.Vaquinhas.Vaquinha`.

## Casos de uso existentes

| Caso de uso | Entrada | Saída | Erros | Exposto em HTTP? |
|---|---|---|---|---|
| `CriarVaquinha.ExecutarAsync(CriarVaquinhaComando{Nome}, ct)` | Nome; o ator vem de `IAtorAtual` | `VaquinhaResumo(Id, Nome, CriadaEm)` | `AtorNaoIdentificadoException`, `EntradaInvalidaException`, `FalhaNoRepositorioException` | **Não** (MVP-05) |
| `ListarMinhasVaquinhas.ExecutarAsync(ct)` | Só o ator | `IReadOnlyList<VaquinhaResumo>` | `AtorNaoIdentificadoException`, `FalhaNoRepositorioException` | **Não** (MVP-05) |

Detalhes: ids Guid v7 (`GeradorDeIdentificadoresV7`) e relógio `TimeProvider`. A listagem aplica um filtro defensivo que descarta itens de outro organizador. Paginação e idempotência são pendências (PR #9).

## Infraestrutura

| Componente | Função |
|---|---|
| `WacaDbContext` + `RepositorioVaquinhas` + `VaquinhaMapeamento` | Persistência de vaquinhas no schema `public`. O registro interno `VaquinhaRegistro` é convertido de forma explícita, sem atributos de ORM no domínio |
| `WacaIdentidadeDbContext` | `IdentityUserContext<UsuarioWaca, Guid>` + `IDataProtectionKeyContext`, schema `identidade` |
| `UsuarioWaca`, `EstadoConta`, `OpcoesDaIdentidade` | Conta (o `Id` é o `PessoaId`); Identity schema v2 fixado |
| `Desafios/*` (`EmissorDeDesafios`, `VerificadorDeDesafios`, `ChaveiroDeDesafios`, `LimpezaDeDesafios`, `IEntregaDeCodigoDeAcesso`) | Códigos temporários por e-mail (ver doc 05) |
| `Sessoes/*` (`SessoesPersistidas`, `OpcoesDeSessao`) | Sessões em `identidade.sessoes` |

**Importante:** a API registra **apenas** o `WacaIdentidadeDbContext`. O `WacaDbContext` (vaquinhas) e os casos de uso da Application ainda **não** estão registrados na injeção de dependências da API.

## API

`Waca.Api/Program.cs` chama `AdicionarAutenticacaoWaca()` e `UsarAutenticacaoWaca()` (em `Waca.Api/Autenticacao/ConfiguracaoDaAutenticacao.cs`).

| Arquivo | Papel |
|---|---|
| `ConfiguracaoDaAutenticacao.cs` | Opções, validação de inicialização, DI, cookie, Data Protection, rate limiter, proxy, pipeline |
| `EndpointsDeAutenticacao.cs` | Endpoints `/api/autenticacao/*` |
| `ConfirmacaoDeAcesso.cs` | Transação única: consumo do código + conta + sessão |
| `ValidadorDeSessao.cs` | `CookieAuthenticationEvents`: valida a sessão no banco a cada requisição |
| `SessaoValidada.cs` | `ISessaoValidada` (feature do `HttpContext`) e `AtorAtualHttp : IAtorAtual` |
| `ProtecaoContraCsrf.cs` | Middleware antiforgery global para POST, PUT, PATCH e DELETE |
| `ClaimsDaSessao.cs` | Claims `sid` e `amr` |
| `EntregaEmArquivoParaDesenvolvimento.cs` | Grava o código em arquivo `.eml` (somente Development) |
| `EncerramentoDeSessoes.cs` | Logout individual (`/sair`) e global (`/sair-todos`), com revogação persistida (PR #15) |

### Ciclo de uma requisição autenticada

```mermaid
sequenceDiagram
  autonumber
  participant C as Cliente
  participant P as Pipeline ASP.NET Core
  participant V as ValidadorDeSessao
  participant DB as PostgreSQL (identidade)
  participant E as Endpoint

  C->>P: HTTPS + cookie __Host-waca-sessao (+ X-XSRF-TOKEN se POST)
  P->>P: ForwardedHeaders (só com proxy configurado), HSTS (fora de Dev), HttpsRedirection
  P->>P: Routing, RateLimiter (política "autenticacao" por IP)
  P->>V: Authentication: cookie descriptografado (Data Protection)
  V->>V: SecurityStampValidator (a cada 30 min)
  V->>DB: SELECT sessão + conta (sid, pessoa)
  DB-->>V: estado da sessão e da conta
  alt sessão revogada, expirada, conta inativa ou stamp divergente
    V-->>P: RejectPrincipal + SignOut (cookie apagado)
  else válida
    V-->>P: publica ISessaoValidada
  end
  P->>P: CSRF (POST/PUT/PATCH/DELETE): 400 se o token for inválido
  P->>P: Authorization (FallbackPolicy exige autenticação): 401
  P->>E: endpoint lê ISessaoValidada / IAtorAtual
  E-->>C: resposta
```

A ordem real do pipeline em `UsarAutenticacaoWaca` é: `UseForwardedHeaders` (condicional), `UseHsts` (fora de Development), `UseHttpsRedirection`, `UseRouting`, `UseRateLimiter`, `UseAuthentication`, `UsarProtecaoContraCsrf`, `UseAuthorization` e `MapearAutenticacao`.

Consequência: uma requisição POST com cookie revogado e token CSRF antigo recebe **400** (CSRF), não 401, porque o CSRF roda antes da autorização.

## Identidade nas camadas

```mermaid
flowchart LR
  Cookie[Cookie __Host-waca-sessao] --> Validador[ValidadorDeSessao]
  Validador -->|consulta| Sessoes[(identidade.sessoes + AspNetUsers)]
  Validador --> Feature[ISessaoValidada<br/>PessoaId, SessaoId, Email]
  Feature --> Ator[AtorAtualHttp : IAtorAtual]
  Ator --> UseCases[Casos de uso da Application]
```

`IAtorAtual.PessoaId` (`Guid?`) é a única fonte de identidade da Application. Nada que o cliente envie a substitui.
