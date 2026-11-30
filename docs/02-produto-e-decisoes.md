# 02 — Produto, papéis, regras e decisões

> Este documento **não cria decisões**. Ele reúne o que está registrado nas fontes citadas em cada seção: código, descrições dos PRs no GitHub, o pacote de UX em `docs/ux/` e o pacote de marca em `docs/brand/`.

## Objetivo do Waca

PWA *mobile-first* de gestão de fundos coletivos ("vaquinhas"):
- uma pessoa organiza uma vaquinha e convida participantes nominalmente, cada um com uma cota;
- analisa as declarações de pagamento e acompanha o arrecadado;
- cada participante vê os dados agregados do grupo e apenas os próprios dados financeiros.

Fonte: `docs/ux/WACA-UX-HANDOFF-FINAL/documentos/01-VISAO-ESCOPO-DECISOES.md`.

## Papéis

| Papel | Quem é | Pode | Situação |
|---|---|---|---|
| **Organizador** | Exatamente um por vaquinha (D-14) | Criar a vaquinha, convidar, definir e alterar cotas, confirmar ou recusar pagamentos, ver o histórico administrativo | Criar e listar: **IMPLEMENTADO E TESTADO** na Application e na persistência, **sem endpoint HTTP**. Restante: **DECIDIDO MAS NÃO IMPLEMENTADO** |
| **Convidado** | Pessoa com convite individual ainda não ativado | Ver a prévia segura do próprio convite, verificar o código, aceitar a cota proposta | **PROTOTIPADO** |
| **Participante** | Convidado cuja participação foi ativada | Ver os agregados do grupo e os nomes dos ativos, a própria cota e os próprios pagamentos; declarar pagamentos | Regras financeiras: **IMPLEMENTADO E TESTADO** no domínio (em memória). Fluxo: **PROTOTIPADO** |

O organizador também pode contribuir e confirmar o próprio pagamento, com autoria registrada (PR #5 e `06-DADOS-INTEGRACAO-FUTURA.md`). **Como** ele passa a contribuir é a decisão **D-06**, ainda pendente (PR #8).

## Jornada planejada

Fonte: `docs/ux/WACA-UX-HANDOFF-FINAL/documentos/04-MAPA-DE-NAVEGACAO.md`. A jornada inteira está **PROTOTIPADA**. A tabela seguinte indica o que já existe no backend.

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
| Entrar e sair (organizador) | Login por código de e-mail, sessão, `/eu`, logout individual e global: **IMPLEMENTADO E TESTADO** (`/api/autenticacao/*`). O método definitivo de autenticação do organizador continua em aberto no UX (F-01) |
| Criar e listar vaquinhas | Casos de uso e banco: **IMPLEMENTADO E TESTADO**. HTTP: **DECIDIDO MAS NÃO IMPLEMENTADO** (MVP-05) |
| Convidar e ativar convite | **DECIDIDO MAS NÃO IMPLEMENTADO** (DEC-019) |
| Declarar, confirmar ou recusar pagamento; alterar cota | Domínio: **IMPLEMENTADO E TESTADO** (em memória). Persistência e HTTP: **DECIDIDO MAS NÃO IMPLEMENTADO** |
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
| Arrecadado conta **somente** pagamentos confirmados | PR #5; UX 01 | Por participação: **IMPLEMENTADO E TESTADO**. Agregado da vaquinha: **DECIDIDO MAS NÃO IMPLEMENTADO** |
| Alterar cota: nova cota ≥ comprometido; o mesmo valor (`180`, `180.00`, `180.000`) é **no-op**, sem histórico | PR #6 (WACA-DOMAIN-03-02) | **IMPLEMENTADO E TESTADO** |
| Total combinado = soma das cotas das participações **ativas**; **sem meta independente** | D-07 (PR #8) | **DECIDIDO MAS NÃO IMPLEMENTADO** (a soma ainda não existe) |
| Convite emitido **não** entra no combinado | DEC-019 | **DECIDIDO MAS NÃO IMPLEMENTADO** |
| Comprovante opcional | UX 01 | **DECIDIDO MAS NÃO IMPLEMENTADO**. O armazenamento é **PENDENTE DE DECISÃO** (F-09) |
| Valores confirmados não desaparecem num encerramento | UX 01 (DEC-017) | O procedimento de encerramento é **PENDENTE DE DECISÃO** |

Exemplo fictício do UX, usado nos critérios de aceite. Bruno tem cota de R$ 180, com R$ 60 confirmados e R$ 80 em análise, então R$ 40 disponíveis. Uma nova declaração de R$ 40 fica em análise e zera o disponível, sem mudar o arrecadado. Uma cota de R$ 139 é recusada e uma de R$ 140 é aceita.

## Privacidade

| Regra | Situação |
|---|---|
| **DEC-018**: nomes dos integrantes ativos e agregados visíveis aos integrantes. Dados financeiros individuais de terceiros (cota, estado, comprovante, motivo, histórico) são privados. Sem ranking | **DECIDIDO MAS NÃO IMPLEMENTADO** no backend; **PROTOTIPADO** no HTML |
| O backend deve aplicar a DEC-018 **nas respostas da API**. É proibido enviar dados de terceiros ao cliente e escondê-los por CSS | Exigência para o MVP-05 e as etapas seguintes |
| `ListarMinhasVaquinhas` só devolve vaquinhas do próprio organizador; `VaquinhaResumo` não expõe dados financeiros | **IMPLEMENTADO E TESTADO** |
| A identidade da requisição vem só da sessão validada (`ISessaoValidada` / `IAtorAtual`), nunca do corpo, da query string ou de cabeçalhos | **IMPLEMENTADO E TESTADO** |

## Decisões aprovadas (preservar; não redefinir)

| ID | Decisão | Fonte |
|---|---|---|
| **DEC-018** | Nomes dos integrantes ativos e agregados visíveis aos integrantes; dados financeiros individuais de terceiros privados | Texto oficial em [`docs/ux/historico/WACA-UX-RULES-01-R03.md`](ux/historico/WACA-UX-RULES-01-R03.md), seção 1 |
| **DEC-019** | Convite individual: o organizador informa **nome, e-mail e cota positiva** antes de emiti-lo. A participação só existe depois de **código temporário + aceite + confirmação de ativação**; só então a pessoa vê os dados internos e a cota soma ao combinado | Texto oficial no mesmo arquivo, seção 1; PR #8 |
| **D-07** | Sem meta financeira independente; o total combinado deriva da soma das cotas ativas | Enunciado na descrição do PR #8 |
| **D-08** | Despesas e recorrência fora do primeiro MVP (sem `Gasto`, sem tipo único ou recorrente, sem `Ativa`) | Enunciado na descrição do PR #8 |
| **D-14** | Exatamente um organizador responsável, sem coorganizadores nem transferência | Enunciado na descrição do PR #8 |

Do texto oficial: a DEC-018 **substitui a DEC-013** e permite que o organizador consulte o que precisa para administrar. Na DEC-019, convites pendentes, expirados, recusados e revogados não contam no combinado, e o participante **não** precisa de conta tradicional.

### Meta independente: D-07 prevalece sobre F-11

O pacote UX (24/11/2026) lista **F-11** ("meta independente estará no MVP?") como questão aberta. A **D-07**, aplicada no código desde o PR #8, é a **decisão vigente para o primeiro MVP**: não existe meta independente. **F-11 não autoriza adicionar meta** enquanto D-07 estiver vigente. Qualquer mudança exige aprovação explícita do proprietário.

## Decisões realmente abertas (de produto ou arquitetura)

| ID | Questão | Fonte | Precisa ser decidida antes do MVP-05? |
|---|---|---|---|
| **DEC-017** | Encerramento de participação e efeito no total combinado. Já se sabe que os valores confirmados não podem desaparecer | PRs #5, #7, #9–#11; UX 08 (F-06) | Não (afeta participações) |
| **D-06** | Como o organizador passa a contribuir | PRs #8 e #10 | Não (afeta participações e pagamentos) |
| **F-01 a F-14** | Autenticação e recuperação do organizador; sessão do participante; parâmetros do código; convite expirado ou revogado e reemissão; concorrência e idempotência; anulação ou correção de confirmados; retenção; comprovantes; proteção real da DEC-018; SVG-mestre e homologação de design; testes em dispositivos; contratos frontend/API | `docs/ux/WACA-UX-HANDOFF-FINAL/documentos/08-PENDENCIAS-E-GATES.md` | **F-14 (contratos) e F-05 (idempotência) sim, para a parte de vaquinhas.** As demais, só nas etapas de convite, pagamento ou frontend |
| Vaquinha | Limite e normalização do nome; renomeação; exclusão; paginação e ordenação; idempotência da criação | PRs #8 e #9 | **Sim** (contrato do MVP-05) |
| Produção | Provedor de e-mail, hospedagem, proxy, certificado do Data Protection | `docs/05`, `docs/08` | Não (o MVP-05 roda em Development) |
| Marca | Homologar a paleta da interface e as regras de aplicação; corrigir a capa conceitual (`waca-06`) e substituir a `waca-01` por dados fictícios. Os mestres monocromáticos ativos já estão definidos | `docs/brand/LEIA-ME.md` | Não (a homologação é necessária antes do MVP-06) |

Parte dessas pendências já tem uma **implementação técnica provisória** no backend, o que não equivale a uma decisão de produto:
- **F-03 (parâmetros do código):** 8 dígitos, validade de 10 min e 5 tentativas (`OpcoesDeDesafios`);
- **F-02 (sessão):** 8 h de inatividade e teto de 7 dias (`OpcoesDeSessao`).

## Documentos históricos cujo texto original está ausente

Estes itens **não** são decisões abertas por si só: o problema é a falta do texto original. O enunciado verificável abaixo é o que pode ser usado. **Não reconstrua os textos como se fossem documentos oficiais.**

| ID | Enunciado verificável | Fonte disponível | Informação ausente | Impacto | Decisão necessária antes da próxima etapa? |
|---|---|---|---|---|---|
| D-07, D-08, D-14 | Os enunciados da tabela de decisões aprovadas | Descrição do PR #8; código | Texto integral e data de aprovação | Baixo: o enunciado é suficiente para implementar | Não |
| D-06 | "Como o organizador passa a contribuir" está pendente | PRs #8 e #10 | Texto da questão e alternativas consideradas | Médio, nas etapas de participação | Não para o MVP-05 |
| DEC-017 | Encerramento de participação; os confirmados não desaparecem | PRs; UX 01 e 08 | Texto da proposta | Médio, nas etapas de participação | Não para o MVP-05 |
| DEC-013 | Foi **substituída** pela DEC-018 | `WACA-UX-RULES-01-R03.md` | Texto original | Nenhum (substituída) | Não |
| Q-01, Q-03 a Q-08 | Questões do documento DESIGN-R02, "pendentes" segundo o PR #11 | PR #11 | **Todo o conteúdo** | Desconhecido, mas o PR #11 é a etapa de identidade, então as questões provavelmente tratam de autenticação | Pedir ao proprietário antes de mudar autenticação; não bloqueia o MVP-05 |
| Devolutiva da R05.1-FINAL | O protótipo foi aprovado como referência (49/49) | Declarações dentro do pacote UX | Registro independente da aprovação | Baixo | Não |

## Fora do primeiro MVP

Despesas coletivas, saldo após despesas, saldo negativo, ranking, inadimplência pública, pagamentos reais, integração bancária, upload real de comprovantes e cadastro tradicional com senha (UX 01; D-08).
