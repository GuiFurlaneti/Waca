# Waca

PWA *mobile-first* para gestão de fundos coletivos ("vaquinhas"). O organizador convida participantes com cotas, analisa as declarações de pagamento e acompanha o arrecadado. Cada participante vê os dados agregados do grupo e só os próprios dados financeiros.

> ## 👉 Comece por [`docs/10-CONTINUE-DAQUI.md`](docs/10-CONTINUE-DAQUI.md)
> Lá estão o commit de referência, a última CI, o que existe, o que falta, como executar, o que não pode mudar e a próxima missão (MVP-05).

**Estado em 30/11/2026** (`main` em `7b76178`, CI 611/611):
- O backend em .NET 10 tem domínio financeiro, persistência PostgreSQL e **autenticação HTTP sem senha completa**: código por e-mail, sessão por cookie, `/eu`, logout individual e logout de todos os dispositivos.
- Endpoints HTTP existentes (6), todos em `/api/autenticacao`: `GET /antiforgery`, `POST /codigo`, `POST /confirmar`, `GET /eu`, `POST /sair` e `POST /sair-todos`.
- **Não há API de vaquinhas** e **nenhum frontend React foi implementado**: a experiência existe só como protótipo HTML e imagens conceituais.
- A marca está disponível em SVG monocromático (`docs/brand/`). As decisões DEC-018, DEC-019 e D-07 (sem meta independente) continuam vigentes.
- A API **não inicia em produção**, porque nenhum provedor de e-mail foi aprovado.

Detalhes em [`docs/01-estado-atual.md`](docs/01-estado-atual.md).

## O que existe

| Situação | Itens |
|---|---|
| **Implementado e testado** (`main`) | `ValorMonetario`, `Participacao`/`Pagamento` (em memória), agregado `Vaquinha`, casos de uso de criar e listar vaquinhas, PostgreSQL para vaquinhas, identidade, códigos de acesso HMAC, login HTTP, sessões persistidas, logout e revogação, CSRF, limite por IP |
| **Prototipado** | Telas do organizador e do participante (`docs/ux/`), imagens conceituais (`docs/brand/`) |
| **Decidido, não implementado** | API de vaquinhas (MVP-05), convites (DEC-019), privacidade no servidor (DEC-018), participações e pagamentos persistidos |
| **Pendente de decisão** | Encerramento (DEC-017), contribuição do organizador (D-06), provedor de e-mail, hospedagem, homologação da paleta e da capa conceitual |

## Tecnologia

.NET 10 · ASP.NET Core (Minimal API) · ASP.NET Core Identity 10.0.15 · EF Core 10.0.15 · Npgsql 10.0.4 · PostgreSQL 16 · xUnit v3 · Testcontainers 4.17.0 · GitHub Actions.

```
Waca.Domain          regras de negócio puras
Waca.Application     casos de uso e portas
Waca.Infrastructure  PostgreSQL (2 DbContexts), Identity, desafios, sessões
Waca.Api             composição e endpoints de autenticação
*.Tests              xUnit; banco real via Testcontainers
docs/                documentação de transferência
docs/ux/             pacote UX histórico (protótipo R05.1-FINAL, 49 cenários)
docs/brand/          marca vetorial R03 (SVG) e imagens conceituais
```

## Começo rápido

```bash
dotnet restore Waca.slnx
dotnet build Waca.slnx --configuration Release --no-restore
dotnet test Waca.slnx --configuration Release --no-build   # testes de banco exigem Docker local
```

Sem Docker, rodam 399 testes, e os 212 que dependem de PostgreSQL **falham** com `DockerUnavailableException`. Isso significa ambiente indisponível, não aprovação. A suíte completa (611) roda na CI. Para executar a API localmente (Development, banco local, código entregue em arquivo `.eml`), veja [`docs/06-ambiente-e-testes.md`](docs/06-ambiente-e-testes.md).

## Documentação

| Documento | Conteúdo |
|---|---|
| [10 — Continue daqui](docs/10-CONTINUE-DAQUI.md) | **Ponto de partida operacional** |
| [01 — Estado atual](docs/01-estado-atual.md) | O que está na `main`, histórico de PRs, CI, limitações, documentos históricos |
| [02 — Produto e decisões](docs/02-produto-e-decisoes.md) | Objetivo, papéis, jornada, regras financeiras e de privacidade, decisões aprovadas e pendentes |
| [03 — Arquitetura](docs/03-arquitetura.md) | Camadas, dependências, modelos (inclusive o legado), casos de uso, ciclo da requisição |
| [04 — Banco de dados](docs/04-banco-de-dados.md) | Dois DbContexts, schemas, tabelas, restrições, migrations, ambiente local |
| [05 — Autenticação e segurança](docs/05-autenticacao-e-seguranca.md) | Endpoints, código por e-mail, HMAC, cotas, sessão, logout, CSRF, limite por IP, riscos |
| [06 — Ambiente e testes](docs/06-ambiente-e-testes.md) | Pré-requisitos, comandos, configuração sem segredos, teste manual com `.eml`, CI |
| [07 — Frontend, UX e marca](docs/07-frontend-e-ux.md) | Protótipo, marca vetorial, 49 cenários, contrato para o frontend, artefatos ausentes |
| [08 — Roadmap](docs/08-roadmap.md) | Marcos concluídos, MVP-05 e etapas seguintes com critérios de aceite |
| [09 — Transferência e riscos](docs/09-transferencia-e-riscos.md) | Processo, fontes de verdade, riscos, lista de verificação |
| [Marca](docs/brand/LEIA-ME.md) | Mestres monocromáticos ativos, contraste, uso no frontend, matriz das imagens conceituais |

## Regras de colaboração

- Toda mudança entra por PR para a `main`, com o check **Build and test** aprovado (ruleset `protecao-main`).
- Merge por *merge commit*. Sem *force push*, sem apagar branches e sem auto-merge.
- Nenhum segredo no repositório. Nenhuma migration aplicada automaticamente.
- Não reabra DEC-018, DEC-019, D-07, D-08 nem D-14, e não resolva pendências de produto sem decisão formal do proprietário.
