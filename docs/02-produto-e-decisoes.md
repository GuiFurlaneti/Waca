# 02 — Produto, papéis, regras e decisões

> Este documento **não cria decisões**. Ele reúne o que está registrado nas fontes citadas em cada seção: código, descrições dos PRs no GitHub e o pacote de UX em `docs/ux/WACA-UX-HANDOFF-FINAL/`.

## Objetivo do Waca

PWA *mobile-first* de gestão de fundos coletivos ("vaquinhas"). Uma pessoa organiza uma vaquinha e convida participantes nominalmente, cada um com uma cota. Depois analisa as declarações de pagamento e acompanha o valor arrecadado. Cada participante vê dados agregados do grupo e apenas os próprios dados financeiros.

Fonte: `docs/ux/WACA-UX-HANDOFF-FINAL/documentos/01-VISAO-ESCOPO-DECISOES.md`.

## Papéis

| Papel | Quem é | Pode | Situação |
|---|---|---|---|
| **Organizador** | Exatamente um por vaquinha (D-14) | Criar a vaquinha, convidar, definir e alterar cotas, confirmar ou recusar pagamentos, ver o histórico administrativo | Criar e listar: **IMPLEMENTADO E TESTADO** na Application e na persistência, **sem endpoint HTTP**. O restante: **DECIDIDO MAS NÃO IMPLEMENTADO** |
| **Convidado** | Pessoa com convite individual ainda não ativado | Ver a prévia segura do próprio convite, verificar o código, aceitar a cota proposta | **PROTOTIPADO** |
| **Participante** | Convidado cuja participação foi ativada | Ver os agregados do grupo e os nomes dos ativos, a própria cota e os próprios pagamentos; declarar pagamentos | Regras financeiras: **IMPLEMENTADO E TESTADO** no domínio (em memória). Fluxo completo: **PROTOTIPADO** |

O organizador também pode contribuir e confirmar o próprio pagamento, com autoria registrada (PR #5 e `06-DADOS-INTEGRACAO-FUTURA.md`). **Como** ele passa a contribuir é a decisão **D-06**, ainda pendente (PR #8).

## Jornada planejada

Fonte: `docs/ux/WACA-UX-HANDOFF-FINAL/documentos/04-MAPA-DE-NAVEGACAO.md`. Toda a jornada abaixo está **PROTOTIPADA**. A coluna "Backend" indica o que existe no código.

```mermaid
flowchart LR
  subgraph Organizador
    A[Entrada] --> B[Minhas vaquinhas]
    B --> C[Criar vaquinha]
    C --> D[Resumo]
    D --> E[Convidar: nome, e-mail, cota positiva]
    D --> F[Fila de pagamentos]
    F --> G{Confirmar ou recusar com motivo}
    D --> H[Pessoas / editar cota]
    G --> I[Histórico administrativo]
  end
  subgraph Participante["Convidado e participante"]
    P1[Link individual] --> P2[Prévia segura]
    P2 --> P3[Código temporário]
    P3 --> P4[Aceitar cota]
    P4 --> P5[Ativação confirmada]
    P5 --> P6[Resumo coletivo]
    P6 --> P7[Integrantes: só nomes]
    P6 --> P8[Minha contribuição]
    P8 --> P9[Declarar pagamento: em análise]
    P6 --> P10[Meu histórico]
  end
  E -.convite.-> P1
  P9 -.declaração.-> F
```

| Passo | Backend hoje |
|---|---|
| Entrar (organizador) | Login por código de e-mail: **IMPLEMENTADO E TESTADO** (`/api/autenticacao/*`). O método definitivo de autenticação do organizador continua em aberto no UX (F-01). |
| Criar e listar vaquinhas | Casos de uso e banco: **IMPLEMENTADO E TESTADO**. HTTP: **DECIDIDO MAS NÃO IMPLEMENTADO** (MVP-05). |
| Convidar, ativar convite | **DECIDIDO MAS NÃO IMPLEMENTADO** (DEC-019) |
| Declarar, confirmar, recusar pagamento; alterar cota | Domínio: **IMPLEMENTADO E TESTADO** (em memória). Persistência e HTTP: **DECIDIDO MAS NÃO IMPLEMENTADO** |
| Correção ou anulação de pagamento confirmado | **PENDENTE DE DECISÃO** (F-07); no protótipo é só um percurso conceitual |

## Regras financeiras

| Regra | Fonte | Situação |
|---|---|---|
| Valores em BRL com **centavos exatos**; frações de centavo são inválidas; valor não negativo | `ValorMonetario` (PR #4) | **IMPLEMENTADO E TESTADO** |
| Cota sempre **positiva** | `Participacao` (PR #5) | **IMPLEMENTADO E TESTADO** |
| **Confirmado + Pendente ≤ Cota** | `Participacao` (PR #5) | **IMPLEMENTADO E TESTADO** |
| Declaração nasce **aguardando confirmação** ("em análise") | PR #5 | **IMPLEMENTADO E TESTADO** |
| Recusa exige justificativa; o pagamento recusado **permanece no histórico** e libera a cota | PR #5 | **IMPLEMENTADO E TESTADO** |
| Disponível = Cota − Confirmado − Pendente; Restante = Cota − Confirmado | PR #5 | **IMPLEMENTADO E TESTADO** |
| Arrecadado conta **somente** pagamentos confirmados | PR #5 e UX 01 | Por participação: **IMPLEMENTADO E TESTADO**. Agregado da vaquinha: **DECIDIDO MAS NÃO IMPLEMENTADO** |
| Alterar cota: nova cota ≥ comprometido; mesmo valor (`180`, `180.00`, `180.000`) é **no-op**, sem histórico | PR #6 (WACA-DOMAIN-03-02) | **IMPLEMENTADO E TESTADO** |
| Total combinado = soma das cotas das participações **ativas**; **sem meta independente** | D-07 (PR #8) | **DECIDIDO MAS NÃO IMPLEMENTADO** (a soma ainda não existe) |
| Convite emitido **não** entra no combinado | DEC-019 | **DECIDIDO MAS NÃO IMPLEMENTADO** |
| Comprovante opcional | UX 01 | **DECIDIDO MAS NÃO IMPLEMENTADO**; armazenamento é **PENDENTE DE DECISÃO** (F-09) |
| Valores confirmados não desaparecem num encerramento | UX 01 (DEC-017) | Procedimento de encerramento: **PENDENTE DE DECISÃO** |

Exemplo fictício do UX, usado nos critérios de aceite. Bruno tem cota de R$180, R$60 confirmados e R$80 em análise, portanto R$40 disponíveis. Uma nova declaração de R$40 fica em análise e zera o disponível, sem mudar o arrecadado. Uma cota de R$139 é recusada e uma de R$140 é aceita.

## Privacidade

| Regra | Situação |
|---|---|
| **DEC-018**: nomes dos integrantes ativos e agregados são visíveis aos integrantes; os dados financeiros individuais de terceiros (cota, estado, comprovante, motivo, histórico) são privados; não há ranking | **DECIDIDO MAS NÃO IMPLEMENTADO** no backend; **PROTOTIPADO** no HTML |
| O backend deve aplicar a DEC-018 **nas respostas da API**. É proibido enviar dados de terceiros ao cliente e escondê-los por CSS | Exigência para o MVP-05 e as etapas seguintes |
| `ListarMinhasVaquinhas` só devolve vaquinhas do próprio organizador, e `VaquinhaResumo` não expõe dados financeiros | **IMPLEMENTADO E TESTADO** |
| A identidade da requisição vem só da sessão validada (`ISessaoValidada` / `IAtorAtual`), nunca do corpo, da query string ou de cabeçalhos | **IMPLEMENTADO E TESTADO** |

## Decisões aprovadas (preservar)

| ID | Decisão | Fonte |
|---|---|---|
| **DEC-018** | Nomes dos integrantes ativos e agregados visíveis aos integrantes; dados financeiros individuais de terceiros privados | UX 01 e 08; preservada nos PRs #8 a #11 |
| **DEC-019** | O organizador informa **nome, e-mail e cota positiva** antes de emitir um convite individual. A participação só existe depois de **código temporário + aceite + confirmação de ativação**; só então a pessoa vê os dados internos e sua cota soma ao combinado | UX 01 e 08; PR #8 ("a participação depende do convite e da ativação") |
| **D-07** | Sem meta financeira independente; o total combinado deriva da soma das cotas ativas | PR #8 |
| **D-08** | Despesas e recorrência fora do MVP (sem `Gasto`, sem tipo único/recorrente, sem `Ativa`) | PR #8 |
| **D-14** | Exatamente um organizador responsável; sem coorganizadores nem transferência | PR #8 |

A origem formal da DEC-018 e da DEC-019 é a seção 1 de [`docs/ux/historico/WACA-UX-RULES-01-R03.md`](ux/historico/WACA-UX-RULES-01-R03.md), copiado sem alteração. Pontos do enunciado oficial:

- a DEC-018 **substitui a DEC-013** e permite que o organizador consulte o que precisa para administrar;
- pela DEC-019, o convite é individual e vinculado ao e-mail; convites pendentes, expirados, recusados e revogados não contam no combinado; o participante **não** precisa de conta tradicional.

O texto integral original de D-07, D-08 e D-14 não está versionado; o enunciado acima é o da descrição do PR #8.

## Decisões pendentes

| ID | Questão | Fonte |
|---|---|---|
| **DEC-017** | Encerramento de participação e seu efeito no total combinado. Já se sabe que os valores confirmados não podem desaparecer | PRs #5, #7 e #9 a #11; UX 08 (F-06) |
| **D-06** | Como o organizador passa a contribuir | PRs #8 e #10 |
| **F-11** | Meta independente no MVP. Os protótipos a omitem; o backend segue D-07 (sem meta). **Há tensão entre as duas fontes, e o proprietário deve confirmar** | UX 08; PR #8 |
| **F-01 a F-14** | Autenticação do organizador e recuperação, sessão do participante, parâmetros do código, reemissão e revogação de convite, concorrência e idempotência, anulação ou correção de confirmados, retenção, comprovantes, proteção real da DEC-018, SVG-mestre, testes em dispositivos e contratos frontend/API | `docs/ux/WACA-UX-HANDOFF-FINAL/documentos/08-PENDENCIAS-E-GATES.md` |
| **Q-01, Q-03 a Q-08** | Questões do documento DESIGN-R02 citadas como pendentes no PR #11. **O texto delas não está no repositório**; peça-o ao proprietário | PR #11 |
| Vaquinha | Limite de tamanho e normalização do nome, renomeação, exclusão, paginação e ordenação da listagem, idempotência da criação | PRs #8 e #9 |
| Identidade | Passkeys (exigiria Identity schema v3), recuperação de acesso, provedor de e-mail | PR #11; `docs/05-autenticacao-e-seguranca.md` |

Parte das pendências do UX já tem uma **implementação técnica provisória** no backend, que não equivale a uma decisão de produto. É o caso dos parâmetros do código (F-03: 8 dígitos, 10 minutos, 5 tentativas) e da sessão (F-02: 8 h de inatividade e teto de 7 dias). Esses valores estão em `OpcoesDeDesafios` e `OpcoesDeSessao` e são configuráveis.

## Fora do primeiro MVP

Despesas coletivas, saldo após despesas, saldo negativo, ranking, inadimplência pública, pagamentos reais, integração bancária, upload real de comprovantes e cadastro tradicional com senha (UX 01; D-08).
