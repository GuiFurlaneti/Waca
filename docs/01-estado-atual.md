# 01 — Estado atual do projeto

> **Retrato datado em 30/11/2026.**
> **Main de referência:** [`7b76178`](https://github.com/GuiFurlaneti/Waca/commit/7b76178431cc27b5fb2ac8c6b3cf212fe2e2f3a5) (merge do PR #15, MVP-04C2).
> **Em revisão:** somente o [PR #16](https://github.com/GuiFurlaneti/Waca/pull/16), desta documentação.
>
> Antes de continuar, confira o estado real no GitHub: os SHAs e os PRs podem ter mudado depois desta data. O ponto de partida operacional é [`10-CONTINUE-DAQUI.md`](10-CONTINUE-DAQUI.md).

## Legenda usada em toda a documentação

| Etiqueta | Significado |
|---|---|
| **IMPLEMENTADO E TESTADO** | Código na `main` com testes automatizados aprovados na CI. |
| **IMPLEMENTADO MAS AINDA NÃO VALIDADO** | O código existe, mas falta alguma validação relevante (execução manual, ambiente real, auditoria). |
| **PROTOTIPADO** | Existe apenas no protótipo HTML (`docs/ux/`) ou em imagens conceituais (`docs/brand/`). **Não é prova de implementação.** |
| **DECIDIDO MAS NÃO IMPLEMENTADO** | Regra aprovada, registrada nas fontes citadas, sem código correspondente. |
| **PENDENTE DE DECISÃO** | Questão aberta de produto ou arquitetura. Quem implementa não deve resolvê-la sem aprovação. |

## Resumo em uma tabela

| Área | Situação | Onde |
|---|---|---|
| Domínio financeiro (`ValorMonetario`, `Participacao`, `Pagamento`, histórico de cota, reconstituição) | **IMPLEMENTADO E TESTADO** (somente em memória, sem persistência) | `Waca.Domain` |
| Agregado `Vaquinha` (novo) | **IMPLEMENTADO E TESTADO** | `Waca.Domain/Vaquinhas` |
| Casos de uso `CriarVaquinha` e `ListarMinhasVaquinhas` | **IMPLEMENTADO E TESTADO** (sem endpoint HTTP) | `Waca.Application` |
| Persistência PostgreSQL de vaquinhas | **IMPLEMENTADO E TESTADO** (não ligada à API) | `Waca.Infrastructure/Persistencia` |
| Identidade (`UsuarioWaca`, schema `identidade`) | **IMPLEMENTADO E TESTADO** | `Waca.Infrastructure/Identidade` |
| Códigos de acesso por e-mail (desafios HMAC) | **IMPLEMENTADO E TESTADO** | `Waca.Infrastructure/Identidade/Desafios` |
| Login HTTP sem senha, criação ou reutilização de conta, sessão por cookie, `/eu` | **IMPLEMENTADO E TESTADO** | `Waca.Api/Autenticacao` |
| Logout da sessão atual e de todos os dispositivos, com revogação persistida | **IMPLEMENTADO E TESTADO** (PR #15, integrado em 30/11/2026) | `Waca.Api/Autenticacao/EncerramentoDeSessoes.cs` |
| CSRF, limite por IP e validação da sessão no banco a cada requisição | **IMPLEMENTADO E TESTADO** | `Waca.Api/Autenticacao` |
| Execução manual da API com banco real (fluxo `.eml`) | **IMPLEMENTADO MAS AINDA NÃO VALIDADO**: coberto por testes automatizados, sem registro de execução manual | `Waca.Api` |
| Entrega real de e-mail | **PENDENTE DE DECISÃO** (provedor não escolhido). A API **recusa iniciar** fora de Development | `ConfiguracaoDaAutenticacao.ValidarInicializacao` |
| Endpoints HTTP de vaquinhas (MVP-05) | **DECIDIDO MAS NÃO IMPLEMENTADO**: é a próxima etapa | — |
| Convites (DEC-019), participações e pagamentos persistidos | **DECIDIDO MAS NÃO IMPLEMENTADO** (o domínio de participação existe só em memória) | — |
| Frontend React | **PROTOTIPADO** (HTML R05.1-FINAL e imagens conceituais R03). **Nenhum código React existe** | `docs/ux/`, `docs/brand/` |
| Marca vetorial (SVG) | Mestres **monocromáticos ativos** (preto e branco) do pacote R03, derivados da geometria R01 aprovada. Os antigos mestres R01 ficam registrados só como proveniência (não recuperados) | `docs/brand/` |
| Encerramento de participação (DEC-017) | **PENDENTE DE DECISÃO** | — |
| Despesas, saldo e recorrência | Fora do primeiro MVP (D-08) | — |
| Deploy / hospedagem | **PENDENTE DE DECISÃO**; nada foi publicado | — |

## Histórico integrado à `main`

Todos os PRs abaixo foram integrados por *merge commit* depois da CI aprovada. A descrição de cada PR no GitHub é a fonte detalhada das regras, testes e riscos daquela etapa.

| PR | Etapa | Merge | Conteúdo |
|---|---|---|---|
| [#1](https://github.com/GuiFurlaneti/Waca/pull/1) | Fundação | `bc0e4ba` | Dependências entre projetos; remoção de pacote OpenAPI vulnerável |
| [#2](https://github.com/GuiFurlaneti/Waca/pull/2) | Fundação | `4f354b6` | xUnit e testes de arquitetura do domínio |
| [#3](https://github.com/GuiFurlaneti/Waca/pull/3) | CI | `a436b22` | Workflow `.NET CI` (`Build and test`) |
| [#4](https://github.com/GuiFurlaneti/Waca/pull/4) | DOMAIN-02 | `9adeeda` | `ValorMonetario` (BRL, centavos exatos) |
| [#5](https://github.com/GuiFurlaneti/Waca/pull/5) | DOMAIN-03 | `08a7884` | `Participacao` e `Pagamento` (Confirmado + Pendente ≤ Cota) |
| [#6](https://github.com/GuiFurlaneti/Waca/pull/6) | DOMAIN-03-02 | `a095877` | Alteração de cota com histórico; no-op para o mesmo valor |
| [#7](https://github.com/GuiFurlaneti/Waca/pull/7) | DOMAIN-04 | `fe1e84e` | Reconstituição validada de `Participacao` |
| [#8](https://github.com/GuiFurlaneti/Waca/pull/8) | MVP-01 | `6b22563` | Agregado `Vaquinha` (D-07, D-08, D-14) |
| [#9](https://github.com/GuiFurlaneti/Waca/pull/9) | MVP-02 | `32af643` | Casos de uso `CriarVaquinha` e `ListarMinhasVaquinhas` |
| [#10](https://github.com/GuiFurlaneti/Waca/pull/10) | MVP-03 | `895ca53` | PostgreSQL para vaquinhas; Testcontainers com salvaguardas |
| [#11](https://github.com/GuiFurlaneti/Waca/pull/11) | MVP-04A | `9eccfce` | Modelo persistido de identidade |
| [#12](https://github.com/GuiFurlaneti/Waca/pull/12) | MVP-04B | `ca021d1` | Desafios de acesso (códigos temporários HMAC) |
| [#13](https://github.com/GuiFurlaneti/Waca/pull/13) | MVP-04B-SEC | `dfca5c6` | Relógio lido depois dos bloqueios PostgreSQL |
| [#14](https://github.com/GuiFurlaneti/Waca/pull/14) | MVP-04C1 | `5ad09e5` | Login HTTP sem senha e sessões persistidas |
| [#15](https://github.com/GuiFurlaneti/Waca/pull/15) | MVP-04C2 | `7b76178` | Logout individual e global, revogação persistida |

## Em revisão

| PR | Conteúdo | Situação em 30/11/2026 |
|---|---|---|
| [#16](https://github.com/GuiFurlaneti/Waca/pull/16) | Esta documentação de transferência (`README.md`, `docs/`) | Aberto, sem merge, aguardando auditoria |

## Resultados de CI

Workflow `.github/workflows/dotnet-ci.yml`, job **Build and test** (Ubuntu 24.04, .NET 10, PostgreSQL 16.13 via Testcontainers).

**Vigente:**

| Execução | Evento | Commit | Domain | Application | Infrastructure | Api | Total |
|---|---|---|---:|---:|---:|---:|---:|
| [46436207510](https://github.com/GuiFurlaneti/Waca/actions/runs/46436207510) | `push` na `main` | `7b76178` | 156 | 48 | 343 | 64 | **611/611** |

Sem testes ignorados. Build Release com 0 avisos e 0 erros.

**Histórico** (mantido como registro, não reflete a `main` atual):

| Execução | Evento | Commit | Total | Observação |
|---|---|---|---:|---|
| [45998134357](https://github.com/GuiFurlaneti/Waca/actions/runs/45998134357) | `push` na `main` | `5ad09e5` | 583/583 | `main` depois do PR #14 |
| [46420710741](https://github.com/GuiFurlaneti/Waca/actions/runs/46420710741) | `pull_request` (#15) | `0b64df6` | 611/611 | PR #15 antes do merge |

## Limitações de produção (estado atual)

1. **A API não inicia fora de Development.** `ValidarInicializacao` sempre falha porque nenhum provedor de e-mail foi aprovado. Isso é intencional e não deve ser contornado.
2. Não há provedor de e-mail, hospedagem, certificado de proteção das chaves do Data Protection nem proxy reverso configurados.
3. O limite por IP é contado em memória, por instância.
4. Nenhuma aplicação aplica migrations automaticamente.
5. A API expõe somente autenticação e sessões. Não há endpoints de vaquinhas, convites, participações ou pagamentos.
6. O domínio financeiro (`Participacao`) não tem persistência nem controle de concorrência entre requisições.

## Documentos históricos com contexto desatualizado

Os arquivos abaixo estão dentro de projetos de código e **não foram alterados** por esta documentação. Leia-os como registro da etapa em que foram escritos.

| Arquivo | Trecho desatualizado | Situação real |
|---|---|---|
| `Waca.Infrastructure/Identidade/LEIA-ME.md` | "Não há login, cadastro, cookies, sessões, endpoints nem envio de e-mail" e "nada configura Data Protection agora" | Desde o PR #14 há login HTTP, cookies, sessões e Data Protection configurado na API; desde o PR #15 há logout. O envio real de e-mail continua inexistente. |
| `Waca.Infrastructure/Identidade/Desafios/LEIA-ME.md` | "Não há login HTTP, cookies, sessões, criação de contas" | Esses itens existem na API desde o PR #14. Os parâmetros, o HMAC e as cotas descritos continuam corretos. |
| `Waca.Infrastructure.Tests/LEIA-ME.md` | Cita só as migrations de `Persistencia/Migrations` | Também há as migrations de identidade, em `Identidade/Migrations`. |
| Descrições dos PRs #1 a #15 | Contagens de testes e pendências da época | Use as contagens vigentes da tabela de CI acima. |
| `docs/ux/WACA-UX-HANDOFF-FINAL/` (24/11/2026) | "SVG-mestre inexistente" e "nenhuma API" | Pacote histórico preservado sem alterações. Há vetores da marca em `docs/brand/` e há API de autenticação. |
