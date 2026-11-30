<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/brand/R03/02-LOGO-VETORIAL/horizontal/waca-horizontal-branca.svg">
    <img src="docs/brand/R03/02-LOGO-VETORIAL/horizontal/waca-horizontal-preta.svg" alt="Waca" width="220">
  </picture>
</p>

<h1 align="center">Waca — Gestão de Fundos Coletivos</h1>

<p align="center">
  Projeto autoral · Backend C#/.NET<br>
  <strong>Em desenvolvimento</strong>: frontend conceitual, backend parcialmente implementado.
</p>

<p align="center">
  <a href="https://github.com/GuiFurlaneti/Waca/actions/workflows/dotnet-ci.yml"><img src="https://github.com/GuiFurlaneti/Waca/actions/workflows/dotnet-ci.yml/badge.svg?branch=main" alt="CI: build e testes"></a>
</p>

<p align="center">
  <a href="docs/brand/apresentacao/waca-capa.webp"><img src="docs/brand/apresentacao/waca-capa.webp" alt="Conceito visual do Waca: três celulares com as telas de convite de participante, resumo da vaquinha e contribuição pessoal" width="760"></a>
  <br>
  <sub>Capa conceitual. Interface estática com dados fictícios; o frontend ainda não foi implementado.</sub>
</p>

## Sobre o projeto

O Waca é um aplicativo, pensado primeiro para o celular, para organizar **fundos coletivos**, as conhecidas *vaquinhas*, como a viagem de uma turma ou um presente coletivo.

Hoje quem organiza costuma acompanhar tudo em conversas espalhadas e planilhas improvisadas: quem entrou, quanto cada um combinou pagar, quem já pagou e se aquele comprovante já foi conferido. O Waca quer concentrar isso num só lugar, com regras claras.

**Como ele foi idealizado:**
- **O organizador** cria a vaquinha, convida cada pessoa individualmente com uma cota definida, analisa as declarações de pagamento e acompanha o arrecadado.
- **O participante** entra por um convite individual, confirma o acesso com um código temporário, aceita a cota e declara os próprios pagamentos.
- **Privacidade por padrão:** cada participante vê os totais do grupo e os nomes de quem participa, mas só os **próprios** valores. Os dados financeiros de cada pessoa ficam visíveis apenas para ela e para o organizador.
- **Arrecadado é só o que foi confirmado:** um pagamento declarado fica *em análise* até o organizador confirmar.

> **Essa é a experiência planejada, não a que está funcionando hoje.** O backend já tem as regras financeiras, a persistência e a autenticação; a API das vaquinhas e o frontend ainda não existem. A seção seguinte mostra o estado real de cada parte.

## Funcionalidades: escopo do produto e estado real

A lista abaixo é o **escopo do produto**, não uma lista de recursos prontos. Cada item foi classificado a partir do código da `main` e da documentação em [`docs/`](docs/01-estado-atual.md).

| Estado | Significado |
|---|---|
| **Implementado e testado** | Código na `main` com testes automatizados aprovados na CI |
| **Implementado parcialmente** | Parte das regras existe e é testada (no domínio ou nos casos de uso), mas ainda não está persistida nem disponível por HTTP |
| **Prototipado** | Existe só no protótipo HTML ou nas imagens conceituais. Não é prova de implementação |
| **Decidido, não implementado** | Regra de produto aprovada, ainda sem código |
| **Pendente de decisão** | Questão em aberto, que depende do proprietário |

### Organizador

| Funcionalidade | Estado | Onde está hoje |
|---|---|---|
| Criar e consultar as próprias vaquinhas | **Implementado parcialmente** | Casos de uso e PostgreSQL implementados e testados; **sem endpoint HTTP** (próxima etapa, MVP-05) |
| Convidar participantes individualmente (nome, e-mail e cota) | **Decidido, não implementado** | Regra DEC-019; fluxo **prototipado** |
| Definir e alterar cotas | **Implementado parcialmente** | Regras no domínio, em memória: cota positiva, histórico de alterações, o mesmo valor não gera alteração (no-op) |
| Analisar declarações de pagamento | **Prototipado** | Fila de análise só no protótipo; a regra de "em análise" existe no domínio |
| Confirmar ou recusar contribuições | **Implementado parcialmente** | Domínio, em memória: confirmação e recusa com motivo obrigatório; sem persistência nem HTTP |
| Acompanhar arrecadado e total combinado do grupo | **Decidido, não implementado** | Por participação, as contas já existem no domínio; o agregado da vaquinha (D-07: soma das cotas ativas, sem meta independente) ainda não |
| Despesas do grupo | **Fora do primeiro MVP** | Decisão D-08 |
| Consultar histórico financeiro | **Implementado parcialmente** | Histórico de cota e de pagamentos no domínio, em memória; histórico administrativo só no protótipo. Correção de valores confirmados é **pendente de decisão** (F-07) |

### Participante

| Funcionalidade | Estado | Onde está hoje |
|---|---|---|
| Receber convite individual | **Decidido, não implementado** | DEC-019; **prototipado** |
| Verificar o acesso por código temporário | **Implementado parcialmente** | O mecanismo de códigos (HMAC, validade e tentativas limitadas) está implementado e testado no login; aplicado a convites, ainda não |
| Consultar a própria participação | **Prototipado** | As regras (cota, confirmado, em análise, disponível) existem no domínio |
| Ver os valores agregados do grupo | **Decidido, não implementado** | DEC-018; **prototipado** |
| Declarar pagamentos | **Implementado parcialmente** | Domínio, em memória: a declaração nasce em análise e respeita Confirmado + Em análise ≤ Cota |
| Acompanhar a situação das próprias contribuições | **Implementado parcialmente** | Domínio, em memória; sem persistência nem HTTP |
| Enviar comprovante | **Pendente de decisão** | Comprovante opcional decidido; o armazenamento ainda não (F-09) |

### Segurança e privacidade

| Funcionalidade | Estado | Onde está hoje |
|---|---|---|
| Acesso por código temporário, sem senha | **Implementado e testado** | `POST /api/autenticacao/codigo` e `/confirmar`. O código só é entregue em ambiente de desenvolvimento: **o provedor de e-mail é pendente de decisão** |
| Sessões autenticadas | **Implementado e testado** | Cookie `HttpOnly`, sessão persistida e validada no banco a cada requisição, `GET /eu` |
| Encerramento de sessão e revogação | **Implementado e testado** | `POST /sair` (sessão atual) e `POST /sair-todos` (todas as sessões da conta) |
| Separação das informações financeiras por participante | **Decidido, não implementado** | DEC-018, a ser aplicada nas respostas da API; **prototipado** nas telas. A listagem de vaquinhas já isola cada organizador |
| Proteções contra acessos indevidos | **Implementado e testado** | CSRF em todo POST, limite de requisições por IP, identidade obtida só da sessão validada |

## Interface planejada

Fluxo do organizador e do participante, na ordem da jornada planejada. Clique para ampliar.

<table>
  <tr>
    <td align="center" width="50%">
      <a href="docs/brand/apresentacao/waca-02-resumo-vaquinha.webp"><img src="docs/brand/apresentacao/waca-02-resumo-vaquinha-mini.webp" alt="Tela conceitual: resumo da vaquinha do organizador, com R$ 210 confirmados de R$ 430 combinados e três participantes" width="180"></a>
      <br><sub><strong>Resumo da vaquinha</strong><br>Visão do organizador: confirmado, combinado e participantes</sub>
    </td>
    <td align="center" width="50%">
      <a href="docs/brand/apresentacao/waca-03-convite.webp"><img src="docs/brand/apresentacao/waca-03-convite-mini.webp" alt="Tela conceitual: convite individual com nome, e-mail e cota proposta, ainda pendente" width="180"></a>
      <br><sub><strong>Convite individual</strong><br>Pendente até o aceite; ainda não entra no combinado</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <a href="docs/brand/apresentacao/waca-04-pagamentos.webp"><img src="docs/brand/apresentacao/waca-04-pagamentos-mini.webp" alt="Tela conceitual: pagamento declarado em análise, com opções de confirmar ou recusar" width="180"></a>
      <br><sub><strong>Pagamentos em análise</strong><br>O organizador confirma ou recusa; só o confirmado conta</sub>
    </td>
    <td align="center" width="50%">
      <a href="docs/brand/apresentacao/waca-05-minha-contribuicao.webp"><img src="docs/brand/apresentacao/waca-05-minha-contribuicao-mini.webp" alt="Tela conceitual: contribuição do participante, com cota, valores confirmados, em análise e disponíveis" width="180"></a>
      <br><sub><strong>Minha contribuição</strong><br>Visão do participante: só os próprios valores</sub>
    </td>
  </tr>
</table>

> As imagens representam o conceito visual aprovado do Waca. São interfaces estáticas com dados fictícios; o frontend funcional ainda não foi implementado.

O comportamento completo das telas está no protótipo HTML R05.1-FINAL e nos 49 cenários de aceite, em [`docs/ux/`](docs/07-frontend-e-ux.md).

## O backend em C#/.NET

É a parte real do projeto: um backend em camadas, com regras de negócio testadas, banco PostgreSQL e autenticação sem senha.

**Tecnologias:** C# e .NET 10 · ASP.NET Core (Minimal API) · ASP.NET Core Identity · Entity Framework Core · PostgreSQL · xUnit · Testcontainers · GitHub Actions.

**O que já está implementado e testado:**

- **Modelagem de domínio:** valores monetários em reais com centavos exatos ([`ValorMonetario`](Waca.Domain/ObjetosDeValor/ValorMonetario.cs)); participação com cota, pagamentos e histórico, sob a regra Confirmado + Em análise ≤ Cota ([`Participacao`](Waca.Domain/Participacoes/Participacao.cs)); agregado [`Vaquinha`](Waca.Domain/Vaquinhas/Vaquinha.cs) com um único organizador.
- **Casos de uso:** [`CriarVaquinha`](Waca.Application/Vaquinhas/CriarVaquinha.cs) e [`ListarMinhasVaquinhas`](Waca.Application/Vaquinhas/ListarMinhasVaquinhas.cs), que recebem a identidade do ator autenticado por uma porta (`IAtorAtual`), nunca pelos dados da requisição.
- **Persistência e migrations:** dois `DbContext` com históricos de migration separados, um para o negócio ([`RepositorioVaquinhas`](Waca.Infrastructure/Persistencia/Repositorios/RepositorioVaquinhas.cs)) e outro para identidade e sessões.
- **Autenticação HTTP sem senha:** código temporário protegido por HMAC, com validade e tentativas limitadas, e confirmação, conta e sessão gravadas na mesma transação ([`EndpointsDeAutenticacao`](Waca.Api/Autenticacao/EndpointsDeAutenticacao.cs)).
- **Sessões persistidas:** validadas no banco a cada requisição ([`ValidadorDeSessao`](Waca.Api/Autenticacao/ValidadorDeSessao.cs)), com logout individual e global e revogação persistida ([`EncerramentoDeSessoes`](Waca.Api/Autenticacao/EncerramentoDeSessoes.cs)).
- **Proteções:** CSRF em toda requisição que altera estado ([`ProtecaoContraCsrf`](Waca.Api/Autenticacao/ProtecaoContraCsrf.cs)), limite de requisições por IP e cookies `__Host-` com `SameSite=Strict`.
- **Testes:** unidade, arquitetura (as dependências entre camadas são verificadas por teste) e integração com PostgreSQL real via Testcontainers e `WebApplicationFactory`. **611 testes aprovados na CI** da `main` em `7b76178` ([execução 46436207510](https://github.com/GuiFurlaneti/Waca/actions/runs/46436207510)), com build Release sem avisos.

## Arquitetura

```mermaid
flowchart BT
  Domain["Waca.Domain<br/>regras de negócio"]
  Application["Waca.Application<br/>casos de uso e portas"] --> Domain
  Infrastructure["Waca.Infrastructure<br/>EF Core, PostgreSQL, Identity, sessões"] --> Application
  Infrastructure --> Domain
  Api["Waca.Api<br/>ASP.NET Core: autenticação e sessões"] --> Application
  Api --> Infrastructure
```

As setas indicam dependência. O domínio não depende de nada.

| Camada | Responsabilidade |
|---|---|
| `Waca.Domain` | Regras de negócio puras, sem banco e sem HTTP: dinheiro, participações, pagamentos e vaquinhas |
| `Waca.Application` | Casos de uso e as portas que eles precisam (repositório, ator atual, gerador de identificadores) |
| `Waca.Infrastructure` | Implementação das portas: PostgreSQL com EF Core, Identity, códigos de acesso e sessões |
| `Waca.Api` | Composição e pipeline HTTP. Hoje expõe **somente** os 6 endpoints de autenticação e sessões, em `/api/autenticacao`: `GET /antiforgery`, `POST /codigo`, `POST /confirmar`, `GET /eu`, `POST /sair` e `POST /sair-todos` |

Camadas, modelos e o ciclo completo de uma requisição autenticada estão em [`docs/03-arquitetura.md`](docs/03-arquitetura.md).

## Estado atual e roadmap

**O que existe** (`main` em `7b76178`, CI 611/611):
- regras financeiras de participações e pagamentos no domínio (em memória, ainda sem persistência) e agregado `Vaquinha`;
- casos de uso de criar e listar vaquinhas, com persistência PostgreSQL;
- autenticação HTTP sem senha, sessões persistidas, logout e revogação, CSRF e limite por IP.

**Próxima etapa (ainda não iniciada):**
- **MVP-05**, a API autenticada de vaquinhas: ligar os casos de uso existentes a endpoints HTTP, com isolamento por organizador.

**Planejado** (cada etapa depende da anterior e de decisões registradas):
1. **MVP-06:** primeiro frontend React, a partir do protótipo e da marca vetorial.
2. **Convites** individuais (DEC-019).
3. **Participações e cotas** persistidas.
4. **Declaração e confirmação de pagamentos** persistidas, com a privacidade da DEC-018 aplicada no servidor.
5. **Histórico e correções**, que dependem de decisões ainda abertas (DEC-017, F-07, D-06).
6. **Preparação para produção:** provedor de e-mail, hospedagem e demais requisitos. Até lá, a API **não inicia** fora do ambiente de desenvolvimento, de propósito.

**Pendente de decisão:** encerramento de participação (DEC-017), contribuição do organizador (D-06), provedor de e-mail, hospedagem e homologação da paleta e da capa conceitual.

Fora do primeiro MVP: despesas, saldo e recorrência (D-08). Não há meta financeira independente: o total combinado é a soma das cotas ativas (D-07). Cada vaquinha tem exatamente um organizador (D-14).

Etapas, dependências e critérios de aceite estão em [`docs/08-roadmap.md`](docs/08-roadmap.md).

## Começo rápido

```bash
dotnet restore Waca.slnx
dotnet build Waca.slnx --configuration Release --no-restore
dotnet test Waca.slnx --configuration Release --no-build   # testes de banco exigem Docker local
```

Sem Docker, rodam 399 testes, e os 212 que dependem de PostgreSQL **falham** com `DockerUnavailableException`. Isso significa ambiente indisponível, não aprovação. A suíte completa (611) roda na CI. Para executar a API localmente (Development, banco local, código entregue em arquivo `.eml`), veja [`docs/06-ambiente-e-testes.md`](docs/06-ambiente-e-testes.md).

## Documentação

Para quem vai continuar o desenvolvimento, o ponto de partida é [`docs/10-CONTINUE-DAQUI.md`](docs/10-CONTINUE-DAQUI.md): commit de referência, última CI, o que existe, o que falta, o que não pode mudar e a próxima missão.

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
| [Imagens de apresentação](docs/brand/apresentacao/LEIA-ME.md) | Versões otimizadas usadas neste README: origem, correções e hashes |

## Regras de colaboração

- Toda mudança entra por PR para a `main`, com o check **Build and test** aprovado (ruleset `protecao-main`).
- Merge por *merge commit*. Sem *force push*, sem apagar branches e sem auto-merge.
- Nenhum segredo no repositório. Nenhuma migration aplicada automaticamente.
- Não reabra DEC-018, DEC-019, D-07, D-08 nem D-14, e não resolva pendências de produto sem decisão formal do proprietário.
