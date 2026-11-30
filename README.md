# Waca

PWA *mobile-first* para gestão de fundos coletivos ("vaquinhas"): um organizador convida participantes com cotas, analisa declarações de pagamento e acompanha o arrecadado. Cada participante vê os dados agregados do grupo e apenas os próprios dados financeiros.

> **Estado em 30/11/2026:** backend em .NET 10 com domínio financeiro, persistência PostgreSQL e **login HTTP sem senha** (código por e-mail) integrados à `main`. O **logout** está no [PR #15](https://github.com/GuiFurlaneti/Waca/pull/15), ainda não integrado. **Não há frontend implementado**: a experiência existe só como protótipo HTML. A API **não inicia em produção** porque nenhum provedor de e-mail foi aprovado.
> Detalhes e evidências em [`docs/01-estado-atual.md`](docs/01-estado-atual.md).

## O que existe

| Situação | Itens |
|---|---|
| **Implementado e testado** (`main`) | `ValorMonetario`, `Participacao`/`Pagamento` (em memória), agregado `Vaquinha`, casos de uso criar/listar vaquinhas, PostgreSQL para vaquinhas, identidade, códigos de acesso HMAC, login HTTP, sessões persistidas, CSRF, limite por IP |
| **Implementado, aguardando validação** | Logout da sessão atual e de todas as sessões (PR #15, CI 611/611) |
| **Prototipado** | Todas as telas do organizador e do participante (`docs/ux/`) |
| **Decidido, não implementado** | API de vaquinhas, convites (DEC-019), privacidade no servidor (DEC-018), participações e pagamentos persistidos |
| **Pendente de decisão** | Encerramento (DEC-017), contribuição do organizador (D-06), meta (F-11), provedor de e-mail, hospedagem |

## Tecnologia

.NET 10 · ASP.NET Core (Minimal API) · ASP.NET Core Identity 10.0.15 · EF Core 10.0.15 · Npgsql 10.0.4 · PostgreSQL 16 · xUnit v3 · Testcontainers 4.17.0 · GitHub Actions.

```
Waca.Domain          regras de negócio puras
Waca.Application     casos de uso e portas
Waca.Infrastructure  PostgreSQL (2 DbContexts), Identity, desafios, sessões
Waca.Api             composição e endpoints de autenticação
*.Tests              xUnit; banco real via Testcontainers
docs/                documentação de handoff
docs/ux/             pacote UX final (protótipo, marca, 49 cenários)
```

## Começo rápido

```bash
dotnet restore Waca.slnx
dotnet build Waca.slnx --configuration Release --no-restore
dotnet test Waca.slnx --configuration Release --no-build   # testes de banco exigem Docker local
```

Sem Docker, os testes de PostgreSQL **falham** com `DockerUnavailableException`. Isso indica ambiente indisponível, não aprovação. A suíte completa roda na CI. Para executar a API localmente (Development, banco local, código em arquivo `.eml`), veja [`docs/06-ambiente-e-testes.md`](docs/06-ambiente-e-testes.md).

## Documentação

| Documento | Conteúdo |
|---|---|
| [01 — Estado atual](docs/01-estado-atual.md) | O que está na `main`, o que está em PR, commits, CI, limitações, documentos históricos |
| [02 — Produto e decisões](docs/02-produto-e-decisoes.md) | Objetivo, papéis, jornada, regras financeiras e de privacidade, DEC-018, DEC-019, D-07, D-08, D-14 e pendências |
| [03 — Arquitetura](docs/03-arquitetura.md) | Camadas, dependências, modelos (inclusive o legado), casos de uso, ciclo da requisição |
| [04 — Banco de dados](docs/04-banco-de-dados.md) | Dois DbContexts, schemas, tabelas, restrições, migrations, ambiente local |
| [05 — Autenticação e segurança](docs/05-autenticacao-e-seguranca.md) | Endpoints, código por e-mail, HMAC, cotas, sessão, CSRF, limite por IP, Development x produção, riscos |
| [06 — Ambiente e testes](docs/06-ambiente-e-testes.md) | Pré-requisitos, comandos, configuração sem segredos, teste manual com `.eml`, falhas comuns, CI |
| [07 — Frontend e UX](docs/07-frontend-e-ux.md) | Pacote UX final, protótipo R05.1-FINAL, telas, 49 cenários, contrato para o frontend, artefatos ausentes |
| [08 — Roadmap](docs/08-roadmap.md) | Ponto de continuação e etapas, com dependências, critérios de aceite e riscos |
| [09 — Transferência e riscos](docs/09-transferencia-e-riscos.md) | Processo de trabalho, fontes de verdade, riscos de transferência, lista de verificação |

## Regras de colaboração

- Toda mudança entra por PR para `main`, com o check **Build and test** aprovado (ruleset `protecao-main`).
- Merge por *merge commit*; sem *force push*, sem apagar branches, sem auto-merge.
- Nenhum segredo no repositório. Nenhuma migration aplicada automaticamente.
- Não reabra DEC-018 nem DEC-019 e não resolva pendências de produto sem decisão formal do proprietário.
