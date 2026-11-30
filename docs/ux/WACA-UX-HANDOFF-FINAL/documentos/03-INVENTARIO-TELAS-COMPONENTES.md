# 03 — Inventário de telas e componentes

**Nomenclatura:** os identificadores abaixo são **páginas internas do HTML de demonstração**, não URLs ou rotas React aprovadas. Agrupar superfícies quando viável; não implementar uma rota por página do protótipo apenas porque há um ID de cenário.

## Telas do organizador

| Página no protótipo | Finalidade | Componentes principais | Dado protegido / observação |
|---|---|---|---|
| `welcome` | Identidade original e escolha de jornada simulada | `Brand`, `PrimaryAction`, `SecondaryAction` | Método de login do organizador pendente; seleção QA não é login |
| `org-home` | Lista de vaquinhas / vazio | `AppShell`, `ListRow`, `EmptyState`, `PrimaryAction` | Nome e arrecadado confirmado dos fundos permitidos |
| `org-create` | Criar vaquinha | `FormField`, `PrimaryAction`, `IssueState` | Nome obrigatório; meta independente omitida provisoriamente |
| `org-fund` | Resumo coletivo / navegação contextual | `MoneySummary`, `ListRow`, `StatusTag` | Arrecadado confirmado ≠ combinado de ativos |
| `org-invite` | Nome, e-mail e cota positiva antes da emissão | `InviteForm`, `MoneyField`, `PrimaryAction` | Cota proposta **não** entra no combinado até ativação |
| `org-people` | Ativos versus convites não ativos | `ParticipantAdminRow`, `InviteCard`, `InviteStatus` | Financeiro individual apenas na superfície administrativa |
| `org-quota` | Edição de cota | `MoneyField`, `InfoState`, `PrimaryAction` | Mínimo comprometido, no-op, histórico e concorrência |
| `org-queue` | Fila de pagamentos pendentes | `PaymentQueueRow`, `EmptyState`, `StatusTag` | R$80 antigo e R$40 novo são lançamentos separados |
| `org-review` | Detalhe e confirmação manual | `PaymentReview`, `ReceiptAttachment`, `PrimaryAction` | Comprovante opcional; confirmação somente após resposta positiva |
| `org-reject` | Recusa motivada | `TextArea`, `FormError`, `PrimaryAction` | Motivo obrigatório; registro original preservado |
| `org-history` | Histórico administrativo | `HistoryRow`, `StatusTag`, `EmptyState` | Decisões, motivos, alterações de cota e autoria conforme domínio |
| `org-correction` | Percurso conceitual de anulação / novo lançamento | `HistoryRow`, `InfoState` | **Não é** operação executável aprovada; autorização pendente |

## Telas do participante / convidado

| Página no protótipo | Finalidade | Componentes principais | Condição de exposição |
|---|---|---|---|
| `p-invite` | Prévia segura do convite ou aviso de indisponibilidade | `InviteCard`, `IssueState` | Sem totais/nomes internos antes de ativação |
| `p-code` | Entrada de código temporário | `FormField`, `FormError`, `PrimaryAction` | Código `TESTE` só existe na demonstração; tamanho/duração indefinidos |
| `p-accept` | Aceitar cota positiva previamente informada | `MyQuotaPreview`, `PrimaryAction`, `SecondaryAction` | Só depois de verificar e com convite ainda pendente |
| `p-status` | Entrada ainda não confirmada | `IssueState`, `PrimaryAction` | Não tratar aceite não concluído como ativação |
| `p-activation` | Confirmação de ativação | `SuccessState`, `PrimaryAction` | Só após confirmação simulada; conta cota uma única vez |
| `p-home` | Resumo coletivo | `MoneySummary`, `ListRow` | Só arrecadado e combinado coletivos; sem detalhes financeiros alheios |
| `p-people` | Nomes dos integrantes ativos | `ParticipantRow` | **Nome/inicial apenas**; nenhuma cota, status ou pagamento de terceiros |
| `p-contribution` | Cota própria e disponibilidade | `MyContribution`, `StatusTag`, `PrimaryAction` | Próprio participante; exemplo Bruno 180/60/80/40 |
| `p-pay` | Declaração de pagamento | `MoneyField`, `ReceiptAttachment`, `PrimaryAction` | Positivo ≤ disponível; comprovante opcional |
| `p-sent` | Declaração recebida para análise | `SuccessState`, `StatusTag` | Texto correto: **“Declaração enviada para análise”** |
| `p-history` | Histórico pessoal | `HistoryRow`, `StatusTag`, `EmptyState` | Somente próprios lançamentos e motivos de recusa |
| `p-reentry` | Retorno com sessão simulada válida/expirada | `SessionState`, `PrimaryAction` | Sem cadastro tradicional obrigatório |
| `p-expired` | Bloqueio visual de sessão expirada | `IssueState`, `PrimaryAction` | Ocultar conteúdos internos; guarda visual **não** é segurança real |

## Mapa de componentes reutilizáveis (sem obrigar tecnologia)

| Componente conceitual | Organizador | Participante | Variantes e comportamento |
|---|---|---|---|
| `AppShell`, `Back`, `PageTitle` | Sim | Sim | Cabeçalho, papel, foco, estado de carregamento |
| `Brand` | Entrada | Entrada segura | Usa **imagem aprovada**; não novo SVG |
| `PrimaryAction`, `SecondaryAction`, `IconAction` | Sim | Sim | Idle, loading, disabled, foco, falha, sem duplo envio |
| `FormField`, `MoneyField`, `InlineError` | Convite, cota, nome, motivo | Código, pagamento | Erro inline e rascunho preservado |
| `ListRow` | Vaquinhas e administração | Atalhos e histórico próprio | Exposição subordinada ao papel |
| `ParticipantRow` | Pode compor lista | Lista de nomes | **Variante pública** nunca recebe dados financeiros de terceiros |
| `ParticipantAdminRow` | Somente organizador | **Proibido** | Cota, pagamentos e status individuais |
| `InviteCard`, `InviteStatus` | Gestão de convites | Somente convite próprio | Pend., recusado, expirado, revogado, ativado |
| `MoneySummary` | Sim | Sim | Agregados; esconder percentual quando combinado = R$0 |
| `MyContribution` | Se também participante | Próprio | Cota, confirmado, em análise, disponível |
| `PaymentReview` | Sim | **Proibido** | Evidências e decisões de terceiros |
| `PaymentForm` | Apenas contribuição própria, se aplicável | Própria | Comprovante opcional, centavos exatos |
| `HistoryRow` | Administrativo | Pessoal | Mantém registros independentes e motivos autorizados |
| `EmptyState`, `ErrorState`, `LoadingState`, `UncertainState` | Sim | Sim | Nunca ocultar o contexto do erro e nunca afirmar sucesso não confirmado |

## Regra de reutilização segura

Compartilhar a **aparência** de um componente não significa compartilhar seu conjunto de dados. Por exemplo, `ParticipantRow` comum recebe apenas nome e inicial; `ParticipantAdminRow` recebe cotas e estados. **Nunca enviar dados sigilosos ao cliente para apenas escondê-los via CSS**. O backend futuro deve aplicar a DEC-018 em suas respostas e autorizações.

## Telas não incluídas

Sem despesas, saldo negativo, rankings de contribuintes, cobrança, pagamento bancário, cadastro tradicional obrigatório do participante ou tela de encerramento DEC-017. A eventual meta independente segue pendente de decisão de escopo.
