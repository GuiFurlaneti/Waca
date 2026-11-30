# 01 — Estado atual do projeto

> **Data de referência:** 30/11/2026.
> **Main de referência:** [`5ad09e5`](https://github.com/GuiFurlaneti/Waca/commit/5ad09e5d73648d0cb761166b97d33a45a5fb2bca) (merge do PR #14).
> **Em revisão:** [PR #15](https://github.com/GuiFurlaneti/Waca/pull/15), head [`0b64df6`](https://github.com/GuiFurlaneti/Waca/commit/0b64df6c699718c4e7e66a21ce4403a0ab461121), **aberto e não integrado** nesta data.
>
> Antes de continuar o trabalho, confira de novo o estado real no GitHub: os SHAs e o estado do PR #15 podem ter mudado depois desta data.

## Legenda usada em toda a documentação

| Etiqueta | Significado |
|---|---|
| **IMPLEMENTADO E TESTADO** | Código na `main` com testes automatizados aprovados na CI. |
| **IMPLEMENTADO MAS AINDA NÃO VALIDADO** | Código existe (na `main` ou em PR), mas falta alguma validação relevante: merge, auditoria, execução manual ou teste em ambiente real. |
| **PROTOTIPADO** | Existe apenas no protótipo HTML de UX (`docs/ux/`), com dados fictícios. **Não é prova de implementação.** |
| **DECIDIDO MAS NÃO IMPLEMENTADO** | Regra aprovada, registrada nas fontes citadas, sem código correspondente. |
| **PENDENTE DE DECISÃO** | Questão aberta de produto ou arquitetura. Não deve ser resolvida por quem implementa sem aprovação. |

## Resumo em uma tabela

| Área | Situação | Onde |
|---|---|---|
| Domínio financeiro (`ValorMonetario`, `Participacao`, `Pagamento`, histórico de cota, reconstituição) | **IMPLEMENTADO E TESTADO** (somente em memória, sem persistência) | `Waca.Domain` |
| Agregado `Vaquinha` (novo) | **IMPLEMENTADO E TESTADO** | `Waca.Domain/Vaquinhas` |
| Casos de uso `CriarVaquinha` e `ListarMinhasVaquinhas` | **IMPLEMENTADO E TESTADO** (sem endpoint HTTP) | `Waca.Application` |
| Persistência PostgreSQL de vaquinhas | **IMPLEMENTADO E TESTADO** (não ligada à API) | `Waca.Infrastructure/Persistencia` |
| Identidade (`UsuarioWaca`, schema `identidade`) | **IMPLEMENTADO E TESTADO** | `Waca.Infrastructure/Identidade` |
| Códigos de acesso por e-mail (desafios HMAC) | **IMPLEMENTADO E TESTADO** | `Waca.Infrastructure/Identidade/Desafios` |
| Login HTTP sem senha, sessões persistidas, CSRF, limite por IP | **IMPLEMENTADO E TESTADO** | `Waca.Api/Autenticacao` |
| Logout da sessão atual e de todas as sessões | **IMPLEMENTADO MAS AINDA NÃO VALIDADO**: aprovado na CI do PR #15 (611/611), aguardando auditoria e merge | PR #15 |
| Execução manual da API com banco real (fluxo `.eml`) | **IMPLEMENTADO MAS AINDA NÃO VALIDADO**: coberto por testes automatizados; não há registro de execução manual | `Waca.Api` |
| Entrega real de e-mail | **PENDENTE DE DECISÃO** (provedor não escolhido); a API **recusa iniciar** fora de Development | `ConfiguracaoDaAutenticacao.ValidarInicializacao` |
| Endpoints HTTP de vaquinhas (MVP-05) | **DECIDIDO MAS NÃO IMPLEMENTADO** (próxima etapa planejada) | — |
| Convites (DEC-019), participações persistidas, pagamentos persistidos | **DECIDIDO MAS NÃO IMPLEMENTADO** (domínio de participação existe só em memória) | — |
| Frontend React | **PROTOTIPADO** em HTML; **nenhum código React existe** | `docs/ux/` |
| Encerramento de participação (DEC-017) | **PENDENTE DE DECISÃO** | — |
| Despesas, saldo e recorrência | Fora do MVP (D-08) | — |
| Deploy / hospedagem | **PENDENTE DE DECISÃO**; nada foi publicado | — |

## Histórico integrado à `main`

Todos os PRs abaixo foram integrados por *merge commit* depois de CI aprovada. A descrição de cada PR no GitHub é a fonte detalhada das regras, testes e riscos daquela etapa.

| PR | Etapa | Merge | Conteúdo |
|---|---|---|---|
| [#1](https://github.com/GuiFurlaneti/Waca/pull/1) | Fundação | `bc0e4ba` | Dependências entre projetos; remoção de pacote OpenAPI vulnerável |
| [#2](https://github.com/GuiFurlaneti/Waca/pull/2) | Fundação | `4f354b6` | xUnit e testes de arquitetura do domínio |
| [#3](https://github.com/GuiFurlaneti/Waca/pull/3) | CI | `a436b22` | Workflow `.NET CI` (`Build and test`) |
| [#4](https://github.com/GuiFurlaneti/Waca/pull/4) | DOMAIN-02 | `9adeeda` | `ValorMonetario` (BRL, centavos exatos) |
| [#5](https://github.com/GuiFurlaneti/Waca/pull/5) | DOMAIN-03 | `08a7884` | `Participacao` e `Pagamento` (Confirmado + Pendente ≤ Cota) |
| [#6](https://github.com/GuiFurlaneti/Waca/pull/6) | DOMAIN-03-02 | `a095877` | Alteração de cota com histórico; no-op para mesmo valor |
| [#7](https://github.com/GuiFurlaneti/Waca/pull/7) | DOMAIN-04 | `fe1e84e` | Reconstituição validada de `Participacao` |
| [#8](https://github.com/GuiFurlaneti/Waca/pull/8) | MVP-01 | `6b22563` | Agregado `Vaquinha` (D-07, D-08, D-14) |
| [#9](https://github.com/GuiFurlaneti/Waca/pull/9) | MVP-02 | `32af643` | Casos de uso `CriarVaquinha` e `ListarMinhasVaquinhas` |
| [#10](https://github.com/GuiFurlaneti/Waca/pull/10) | MVP-03 | `895ca53` | PostgreSQL para vaquinhas; Testcontainers com salvaguardas |
| [#11](https://github.com/GuiFurlaneti/Waca/pull/11) | MVP-04A | `9eccfce` | Modelo persistido de identidade |
| [#12](https://github.com/GuiFurlaneti/Waca/pull/12) | MVP-04B | `ca021d1` | Desafios de acesso (códigos temporários HMAC) |
| [#13](https://github.com/GuiFurlaneti/Waca/pull/13) | MVP-04B-SEC | `dfca5c6` | Relógio lido depois dos bloqueios PostgreSQL |
| [#14](https://github.com/GuiFurlaneti/Waca/pull/14) | MVP-04C1 | `5ad09e5` | Login HTTP sem senha e sessões persistidas |

## Em revisão

| PR | Etapa | Head | Situação em 30/11/2026 |
|---|---|---|---|
| [#15](https://github.com/GuiFurlaneti/Waca/pull/15) | MVP-04C2 | `0b64df6` | Aberto, sem conflitos, CI aprovada (611/611). **Merge não autorizado até a auditoria independente.** |

## Resultados de CI

Workflow `.github/workflows/dotnet-ci.yml`, job **Build and test** (Ubuntu 24.04, .NET 10, PostgreSQL 16.13 via Testcontainers).

| Execução | Evento | Commit | Domain | Application | Infrastructure | Api | Total |
|---|---|---|---:|---:|---:|---:|---:|
| [45998134357](https://github.com/GuiFurlaneti/Waca/actions/runs/45998134357) | `push` na `main` | `5ad09e5` | 156 | 48 | 338 | 41 | **583/583** |
| [46420710741](https://github.com/GuiFurlaneti/Waca/actions/runs/46420710741) | `pull_request` (#15) | `0b64df6` | 156 | 48 | 343 | 64 | **611/611** |

Nenhum teste ignorado nas duas execuções. O build Release teve 0 avisos e 0 erros.

## Limitações de produção (estado atual)

1. **A API não inicia fora de Development.** `ValidarInicializacao` sempre falha porque nenhum provedor de e-mail foi aprovado. Isso é intencional: não contorne.
2. Não há provedor de e-mail, hospedagem, certificado de proteção das chaves do Data Protection nem proxy reverso configurados.
3. O limite por IP é contado em memória, por instância.
4. As migrations não são aplicadas automaticamente por nenhuma aplicação.
5. A API expõe somente autenticação. Não há endpoints de vaquinhas, convites, participações ou pagamentos.
6. O domínio financeiro (`Participacao`) não tem persistência nem controle de concorrência entre requisições.

## Documentos históricos com contexto desatualizado

Os arquivos abaixo estão dentro de projetos de código e **não foram alterados** por esta documentação. Leia-os como registro da etapa em que foram escritos:

| Arquivo | Trecho desatualizado | Situação real |
|---|---|---|
| `Waca.Infrastructure/Identidade/LEIA-ME.md` | "Não há login, cadastro, cookies, sessões, endpoints nem envio de e-mail" e "nada configura Data Protection agora" | Desde o PR #14 há login HTTP, cookies, sessões e Data Protection configurado na API. O envio real de e-mail continua inexistente. |
| `Waca.Infrastructure/Identidade/Desafios/LEIA-ME.md` | "Não há login HTTP, cookies, sessões, criação de contas" | Desde o PR #14 esses itens existem na API. Os parâmetros, o HMAC e as cotas descritos continuam corretos. |
| `Waca.Infrastructure.Tests/LEIA-ME.md` | Cita só as migrations de `Persistencia/Migrations` | Também existem as migrations de identidade, em `Identidade/Migrations`. |
| Descrições dos PRs #1 a #13 | Contagens de testes e pendências da época | Use as contagens da tabela de CI acima. |
