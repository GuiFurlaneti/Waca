# WACA-UX-HANDOFF-FINAL

**Documento mestre de UI/UX para auditoria do ChatGPT principal — 24/11/2026.**  
**Origem:** UX-R05.1-FINAL, aprovada como referência visual e funcional, com 49/49 testes reexecutados segundo a auditoria comunicada.  
**Estado:** consolidação documental para auditoria. **Nenhuma autorização para implementar React, backend ou modificar o GitHub Waca.**

A marca aprovada e o HTML final estão anexados **sem alterações** no pacote ZIP. Os tokens e medidas são **candidatos**, enquanto DEC-018, DEC-019 e regras financeiras são decisões vinculantes.

## Índice

1. 01 — Visão, escopo e decisões — `documentos/01-VISAO-ESCOPO-DECISOES.md`
2. 02 — Referência visual e Design System — `documentos/02-DESIGN-SYSTEM-E-REFERENCIA.md`
3. 03 — Inventário de telas e componentes — `documentos/03-INVENTARIO-TELAS-COMPONENTES.md`
4. 04 — Mapa de navegação — `documentos/04-MAPA-DE-NAVEGACAO.md`
5. 05 — Matriz de comportamentos — `documentos/05-MATRIZ-COMPORTAMENTOS.md`
6. 06 — Dados e integração futura — `documentos/06-DADOS-INTEGRACAO-FUTURA.md`
7. 07 — Critérios dos 49 testes — `documentos/07-ACEITE-49-CENARIOS.md`
8. 08 — Pendências e gates — `documentos/08-PENDENCIAS-E-GATES.md`
9. 09 — Encaminhamento à arquitetura — `documentos/09-HANDOFF-CONSOLIDADO.md`
10. 10 — Rastreabilidade — `documentos/10-RASTREABILIDADE-E-FONTES.md`

---

## 01 — Visão, escopo e decisões

**Produto:** Waca, PWA mobile-first de gestão de fundos coletivos.  
**Fonte funcional:** WACA-UX-R05.1-FINAL, auditoria aprovada como referência UX.  
**Destino:** revisão de arquitetura e planejamento de frontend React, não código implementável.

### Experiência alvo

Uma pessoa organiza uma vaquinha, convida nominalmente por e-mail com cota positiva predefinida, analisa declarações de pagamento e acompanha o arrecadado. Um participante verifica o convite por código temporário, aceita a cota, consulta dados agregados e apenas os próprios pagamentos, declara contribuições e acompanha o histórico. Usabilidade clara, pouco atrito, uma ação principal por contexto.

### Decisões aprovadas

| Fonte | Regra a manter | Consequência de UX |
|---|---|---|
| Identidade aprovada | Rosto de vaca frontal original; composição clean, grafite, branco, cinza e verde pastel | Nunca redesenhar a mascote ou introduzir outra linguagem |
| **DEC-018** | Nomes dos integrantes ativos e agregados visíveis a integrantes; dados financeiros individuais de terceiros privados | Listas públicas sem cota, estado, comprovante, motivo, histórico ou ranking de outras pessoas |
| **DEC-019** | Organizador informa **nome, e-mail, cota positiva antes de emitir convite individual** | Convite emitido não ativa participação nem aumenta combinado |
| **DEC-019** | Código temporário + aceite + confirmação de ativação | Só após conclusão confirmada a pessoa vê dados internos e sua cota soma ao combinado |
| Financeiro | Declaração começa **em análise**; arrecadado apenas confirmado válido | Não chamar declaração de “recebimento confirmado” |
| Financeiro | Confirmados e pendentes ocupam cota | Disponível = cota − confirmados − pendentes válidos; recusados liberam limite |
| Financeiro | Comprovante opcional, recusa justificada, correções rastreáveis | Não bloquear declaração sem anexo; manter rejeição/motivo no histórico |
| WACA-DOMAIN-03-02 | Editar cota sem diferença numérica é **no-op** | `180`, `180.00`, `180.000` não alteram valores nem geram histórico |
| Financeiro | Mínimo da cota editável ≥ confirmado + pendente | R$140 aceito; R$139 bloqueado no exemplo de Bruno |
| DEC-017 pendente | Valores confirmados não desaparecem em encerramento | **Não** estabelecer procedimento nem efeito do combinado antecipadamente |

### Cenários de dados **fictícios** e temporalidade

#### Grupo de exemplo antes de Davi

- Ativos: Ana (R$150), Bruno (R$180), Carla (R$100).
- Total combinado de cotas ativas: **R$430**.
- Arrecadado confirmado pelo grupo: **R$210**.
- Bruno: confirmado R$60, em análise R$80, disponível para nova declaração R$40.
- Convite de Davi: cota **proposta** R$120, ainda pendente; **não** integra R$430.

#### Após aceite e ativação de Davi

- Total combinado passa a **R$550** (R$430 + R$120); arrecadado continua R$210 se nenhum outro pagamento for confirmado.
- Davi só passa a ter participação financeira e ver o grupo após a ativação confirmada.

#### Bruno envia R$40

- Declaração nova e independente de R$40, agora **em análise**.
- Bruno: R$60 confirmados, R$120 pendentes (R$80 antigos + R$40 novos), disponível R$0.
- Arrecadado do grupo **continua R$210**. Após confirmação válida desses R$40, se nenhum outro evento intervier, arrecadado passa a R$250.
- Se R$40 forem recusados, permanecem no histórico, liberam R$40 para nova declaração e **não** alteram o arrecadado.

### Fora do primeiro MVP deste handoff

- Despesas coletivas, cálculo de saldo após despesas e saldo negativo; pertencem a fase posterior.
- Ranking de contribuições, inadimplência pública e exposição financeira de terceiros.
- Login obrigatório tradicional para participante, pagamentos reais, integração bancária e upload real.
- Meta independente não foi exibida nas telas R05.1; **a decisão definitiva de escopo da meta ainda está pendente**.
- Correção/anulação de pagamento confirmado é **fluxo conceitual**: não definir autorização nem executar uma operação real.

### Status da consolidação

Aprovação de UX **não** é liberação automática do frontend. O ChatGPT principal deve validar este pacote, fechar as decisões pendentes e somente então preparar instruções técnicas com aprovação explícita do proprietário.

---

## 02 — Referência visual e Design System

### Identidade — aprovada como direção

- **Referência oficial imutável:** `referencia/WACA-REFERENCIA-VISUAL-APROVADA.png` (SHA-256 `66d6ea95f45b0c063e28c9eb4667303024f2c91449993f664d1be3e1b8dd3f23`).
- Mascote: rosto frontal de vaca com contornos simples em grafite. O HTML embute um **recorte da imagem original**, não novo desenho vetorial. Não confundir recorte de apresentação com SVG-mestre.
- Linguagem: Notion/Inter-like, branco dominante, grafite para leitura, cinza leve para apoio, verde pastel moderado, espaços amplos, poucas caixas e uma ação principal por contexto.
- Não criar nova marca, ilustrações de vaca alternativas, dashboards bancários densos ou cores de destaque sem justificativa.

### Tokens candidatos — observados no HTML final

**Importante:** estes valores estão presentes na demonstração auditada; **não foram homologados como tokens obrigatórios de React**. A R04 também os tratava como candidatos. Onde há diferença, priorizar o protótipo final como referência observada e submeter a decisão final ao design/proprietário.

| Token semântico de referência | Valor observado no R05.1-FINAL | Uso |
|---|---|---|
| `ink` | `#292D2C` | Texto principal e valor financeiro |
| `muted` | `#535E58` | Texto secundário efetivamente usado no HTML |
| `canvas` (tela) | `#FFFFFF` | Fundo predominante das telas |
| `soft` | `#EFF1F1` | Superfícies e botão secundário |
| `mint` | `#A7DEB8` | CTA, com texto grafite |
| `mint-light` | `#E6F4EA` | Fundo de destaque seletivo |
| `line` | `#DFE6E2` | Bordas e divisórias no protótipo |
| `danger` | `#A04435` | Texto de erro/recusa |
| `amber` | `#8D6222` | Texto de alerta/pendência |
| `focus` | `#245F43` | Foco visível (anel de contorno) |
| `radius` | `16px` | Raio base candidato |

A R04 propunha texto secundário `#6B7571`, que apresentou contraste insuficiente sobre `#EFF1F1` (aprox. **4,20:1**). O HTML final usa `#535E58`, que rende aprox. **5,96:1** nesse fundo. Isso **não** homologa automaticamente todas as combinações da interface.

### Contraste de referência, calculado

| Texto/fundo | Relação aproximada |
|---|---:|
| `#292D2C` / `#FFFFFF` | 13,94:1 |
| `#292D2C` / `#A7DEB8` | 9,15:1 |
| `#535E58` / `#FFFFFF` | 6,75:1 |
| `#535E58` / `#EFF1F1` | 5,96:1 |
| `#A04435` / `#FFF0E7` | 5,59:1 |

O contraste precisa ser novamente verificado para **todos os estados reais** (disabled, placeholder, overlay, erro, hover, foco), inclusive texto em escalas menores.

### Tipografia e ritmos — candidatos

| Elemento | Candidato baseado em R04 e HTML |
|---|---|
| Família | Inter; fallback `ui-sans-serif` / fontes de sistema |
| Pesos | 400, 500, 600, 700 |
| Título de página | 26–27 px; linha aproximada 1,18–1,23 |
| Seção | 20–21 px |
| Corpo | 16 px, com espaço adequado |
| Secundário | 13–14 px; evitar microtexto essencial de 12 px |
| Valores destacados | 26–32 px, dígitos tabulares |
| Escala de espaçamento | 4, 8, 12, 16, 20, 24, 32, 48 px |
| Margens de conteúdo | ~19–20 px mobile; conferir em 360 px |
| Botão principal | Altura mínima observada de 52 px, estilo pill |
| Campo de formulário | Altura mínima observada de 48 px |
| Alvos de toque | Meta candidata ≥44×44 px |
| Cartão | Raio de aproximadamente 15–17 px; sombra discreta ou ausente |

### Componentes a reutilizar, sem redesenho

1. **AppShell / Header / Back:** título, papel contextual, botão voltar, ação discreta. No demo existe moldura ilustrativa de smartphone e painel QA, que **não** devem ser copiados para produção.
2. **PrimaryAction / SecondaryAction:** um CTA primário por contexto; loading, disabled, foco, erro e sucesso apenas após confirmação.
3. **TextField / MoneyField / TextArea:** rótulo, dica, erro próximo ao campo, estado preservado após falha recuperável.
4. **ListRow / ParticipantRow:** linha pública (somente nome) e administrativa (nome + cota/estado conforme DEC-018).
5. **InviteCard / InviteStatus:** status por texto e ícone; convidado só vê dados próprios seguros.
6. **MoneySummary / QuotaSummary:** arrecadado **confirmado**, combinado de ativos, minha cota e disponível — sem confundir esses conceitos.
7. **StatusTag:** confirmado, em análise, recusado, pendente, expirado; nunca cor isoladamente.
8. **PaymentForm / PaymentReview / HistoryRow:** comprovante opcional, validações, decisões auditáveis, histórico independente por lançamento.
9. **EmptyState / ErrorState / LoadingOverlay / UncertainState:** mensagens específicas, contexto preservado e prevenção de reenvio duplicado.
10. **ReceiptAttachment:** seleção local ilustrativa no demo; armazenamento e acesso real dependem da arquitetura.

### Estados e acessibilidade

- Foco visível em `button`, `input`, `textarea`, `select`, links e `summary`; a versão final usa outline de 3 px no foco CSS.
- Mensagens de erro vinculadas ao campo e valor digitado preservado.
- Estado de carregamento **não** deve indicar conclusão antecipada.
- Status por ícone **e texto**; desabilitado com explicação quando possível.
- CTA fixo deve considerar safe area e o teclado virtual; o HTML observa `env(safe-area-inset-bottom)`, mas **não valida teclado físico real**.
- Evitar scroll horizontal e elementos clicáveis menores que o alvo esperado. Testar alto contraste, zoom, leitores de tela e movimento reduzido na futura execução autorizada.

### Responsividade

- 390 px: referência principal de UX; 360 e 430 px: testes executados da demonstração; 820/1280 px: adaptação simulada com painel QA.
- Sem rolagem horizontal nos cinco viewports testados **nos percursos exercitados**; não equivale a homologação visual em aparelhos físicos.
- No desktop do protótipo há um **painel QA** ao lado do celular; isso é uma ferramenta de demonstração, **não uma especificação de navegação desktop do Waca**.
- A definição de layout desktop de produção, breakpoints finais, áreas seguras em iOS/Android e comportamento com teclado real depende de teste posterior.

---

## 03 — Inventário de telas e componentes

**Nomenclatura:** os identificadores abaixo são **páginas internas do HTML de demonstração**, não URLs ou rotas React aprovadas. Agrupar superfícies quando viável; não implementar uma rota por página do protótipo apenas porque há um ID de cenário.

### Telas do organizador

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

### Telas do participante / convidado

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

### Mapa de componentes reutilizáveis (sem obrigar tecnologia)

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

### Regra de reutilização segura

Compartilhar a **aparência** de um componente não significa compartilhar seu conjunto de dados. Por exemplo, `ParticipantRow` comum recebe apenas nome e inicial; `ParticipantAdminRow` recebe cotas e estados. **Nunca enviar dados sigilosos ao cliente para apenas escondê-los via CSS**. O backend futuro deve aplicar a DEC-018 em suas respostas e autorizações.

### Telas não incluídas

Sem despesas, saldo negativo, rankings de contribuintes, cobrança, pagamento bancário, cadastro tradicional obrigatório do participante ou tela de encerramento DEC-017. A eventual meta independente segue pendente de decisão de escopo.

---

## 04 — Mapa de navegação

A imagem `documentos/MAPA-NAVEGACAO.png` resume os **percursos autorizados da demonstração**, não rotas/API definitivas. Os estados vêm do protótipo R05.1-FINAL e das DEC-018/019.

### 1. Organizador

**Entrada visual** → **Minhas vaquinhas** (estado vazio ou lista) → **Criar vaquinha** → **Resumo** → **Convidar (nome, e-mail, cota positiva)** → **Convites não ativos** / **Participantes ativos**.

A partir do resumo, o organizador também acessa **Fila de pagamentos** → **Detalhe** → [**Confirmar recebimento** | **Rejeitar com motivo**] → **Histórico administrativo**. Da lista administrativa de pessoas pode abrir **Editar cota**, validar mínimo comprometido e guardar a trilha somente em alteração real. A interface inclui **Correção/anulação** apenas como narrativa conceitual.

#### Guardas

- Convite apenas emitido não cria participante ativo nem soma cota ao combinado.
- A gestão de convite é separada da administração de participantes ativos.
- Recusa só com justificativa; confirmado e recusado são estados mutuamente exclusivos de um mesmo lançamento.
- Nenhuma operação mostra sucesso enquanto a resposta do sistema não chegar.
- Repetir cota equivalente não gera histórico nem atualização financeira.

### 2. Convidado / participante

**Link individual** → **Prévia segura** → **Código temporário** → **Aceitar cota predefinida** → **Aguardando confirmação da entrada, se necessário** → **Ativação confirmada** → **Resumo coletivo** → [**Integrantes** | **Minha contribuição** → **Declarar pagamento** → **Em análise** | **Meu histórico**].

#### Guardas

- Convite inválido, expirado, recusado ou revogado: **não** entra em `p-accept`, não vê dados internos, não soma cota.
- Convite verificado ainda **não** ativa a participação; aceite só funciona se o convite continuar válido no fechamento da operação.
- Convite aceito/ativo não pode retornar a um aceite operacional nem recusar retroativamente por navegação.
- Sessão expirada: qualquer navegação interna do participante encaminha à tela bloqueada; a revalidação é uma **simulação local**, não autenticação real.
- Dados financeiros individuais de terceiros não podem aparecer nem por navegação, listas, histórico, ferramentas auxiliares ou estados de erro.

### 3. Transições financeiras

1. **Bruno T0:** cota R$180, confirmado R$60, em análise R$80, disponível R$40.
2. Bruno declara R$40: nasce novo lançamento independente, **em análise**; T1 pendentes R$120, disponível R$0; arrecadado coletivo **inalterado**.
3. Organizador confirma: apenas após resposta afirmativa válida o lançamento muda para confirmado e o arrecadado aumenta.
4. Organizador recusa: exige motivo, preserva lançamento/motivo, libera a disponibilidade correspondente; próxima declaração gera **outro** lançamento.
5. Editar cota para R$140 no T0: válido (mínimo 60+80). Para R$139: inválido. Para 180/180.00/180.000: sem efeito financeiro e sem trilha de alteração.
6. Correção de confirmado: **apenas percurso conceitual** original → anulação → novo lançamento relacionado; não especifica autorização nem execução.

### 4. Exceções

| Situação | Rota/estado esperado na experiência |
|---|---|
| Nenhuma vaquinha | Estado vazio + criar |
| Convite indisponível | Mensagem específica, sem dados internos e sem CTA de ativação |
| Código incorreto | Erro junto ao campo; valor válido preservado |
| Erro de rede | Mensagem contextual; sem declaração de sucesso; rascunho preservado |
| Resultado incerto | Bloqueio de reenvio impulsivo; “Consultar situação” é simulado |
| Alteração concorrente | Informar divergência, revalidar e solicitar revisão antes de salvar |
| Limite atingido | Impedir declaração além do valor disponível |
| Sessão expirada | Conteúdos privados ocultos; acesso restrito até revalidação |
| Lançamento rejeitado | Histórico preserva motivo; permite outro lançamento quando houver limite |

### 5. Separação entre navegação do produto e laboratório QA

O protótipo possui ações de **QA** para alternar ator, carregar fixture, simular falhas, reiniciar estados e restaurar convites. Essas ações não são funcionalidades previstas no Waca de produção, nem prova de autenticação ou autorização. Não devem entrar no mapa de navegação do usuário final.

---

## 05 — Matriz de comportamentos

**Leitura:** “sucesso” significa **resultado de UX que a futura interface deve apresentar após confirmação autoritativa do sistema**. No HTML R05.1-FINAL isso é apenas simulado em memória. Não há API, transação real nem autorização implementada.

### Organizador

| Ação/entrada | Estado inicial + validações | Sucesso de UX | Falha/estado alternativo | Privacidade |
|---|---|---|---|---|
| Acessar jornada | Entrada com marca | Minhas vaquinhas, lista ou vazio | Autenticação/recuperação ainda pendente | Não abrir dados sem direito de acesso real |
| Criar vaquinha (nome) | Nome não vazio | Nova vaquinha na lista e resumo | Erro inline, erro de rede, loading, resultado incerto | Somente grupo do responsável |
| Emitir convite | Nome + e-mail válido + cota monetária **positiva** em centavos exatos | Convite individual **pendente**, cota não entra no combinado | Campo inválido, fração de centavo, rede, concorrência | E-mail e cota proposta só admin e convidado autorizado |
| Gerenciar convite | Convite não ativo e estado atual revalidado | Estado pendente/expirado/recusado/revogado legível | Revogado/expirado não ativável; reemissão ainda indefinida | Convites não aparecem na lista pública de ativos |
| Definir/editar cota | Somente admin; cota positiva ≥ confirmado+pendente | Valor atualizado após resposta + trilha se **realmente mudou** | R$139 recusado no T0; erro inline e concorrência | Não expor cota alheia em telas de participante |
| Salvar mesma cota | Novo valor em centavos **igual** ao atual (`180`, `180.00`, `180.000`) | Mensagem “A cota já possui esse valor”, **sem** alteração/histórico | Fração de centavo segue inválida | Nenhum dado alterado para terceiros |
| Abrir fila | Pagamentos efetivamente em análise | Listar cada lançamento independentemente | Estado vazio e falhas de carregamento | Apenas organizador vê pagamentos individuais |
| Confirmar pagamento | Lançamento pendente + recebimento verificado externamente | Status confirmado; arrecadado atualizado após confirmação | Mudança concorrente, rede incerta; não duplicar | Histórico/autoria, inclusive quando organizador confirma o próprio |
| Recusar pagamento | Lançamento pendente + **motivo preenchido** | Registro recusado permanece com motivo; valor liberado na cota | Motivo vazio: botão bloqueado/erro próximo | Motivo próprio só titular e administrador |
| Consultar histórico administrativo | Sessão/admin autorizado | Registros, motivos e alterações preservados | Vazio, rede, loading | Dados individuais não públicos |
| Solicitar correção/anulação de confirmado | Registro existente | **Somente visualização conceitual** de original/anulação/novo lançamento | Autorização e estados finais pendentes | Não simular aprovação/execução definitiva |

### Convidado e participante

| Ação/entrada | Estado inicial + validações | Sucesso de UX | Falha/estado alternativo | Privacidade |
|---|---|---|---|---|
| Abrir link | Convite associado a e-mail; estado válido | Prévia segura própria | Inválido/expirado/recusado/revogado → mensagem sem dados internos | Não exibir nomes/valores coletivos antes de ativar |
| Verificar código | Código temporário para e-mail associado | Habilitar etapa de aceite | Código incorreto, rede, convite alterado | Código `TESTE` só existe na demo |
| Aceitar cota | Código verificado, convite ainda pendente e cota predefinida positiva | **Após confirmação**, participação ativa e combinado atualizado uma vez | Revogação, expiração ou estado concorrente interrompem; resultado incerto não ativa visualmente | Sem dados internos até ativação efetiva |
| Recusar convite | Verificado, ainda não ativo | Convite recusado, combinado inalterado | Convite já aceito não pode ser recusado retroativamente | Não mostra dados internos |
| Consultar resumo | Participação ativa e sessão válida | Arrecadado **confirmado** e combinado de ativos | Expirou sessão → bloqueio; carregamento/rede | Sem finanças individuais de terceiros |
| Consultar integrantes | Participação ativa e sessão válida | Nomes/iniciais dos ativos | Sem ativos, erro de rede, sessão expirada | **Proibido** status, cota ou histórico de terceiros |
| Consultar própria cota | Ativo e sessão válida | Cota, confirmado, em análise e **disponível para registrar** | Sem limite: CTA inativo contextualizado | Somente dados do próprio |
| Declarar pagamento | Valor positivo ≤ disponível e com centavos exatos; comprovante opcional | **Declaração enviada para análise**, novo lançamento pendente, sem mexer no arrecadado | Valor > disponível, fração centavo, erro rede, resultado incerto, concorrência | Apenas o próprio e admin veem lançamento |
| Consultar pagamento recusado | Histórico do próprio | Motivo original, estado recusado e lançamentos posteriores separados | Rede/erro/expiração | Não expor motivo de terceiros |
| Reentrada | Sessão simulada válida/expirada | Acesso ao próprio grupo ou tela de bloqueio e revalidação | Sessão expirada protege toda navegação privada | Pré-sessão sem dados internos |

### Estados transversais obrigatórios

- **Inicial/vazio:** título, descrição objetiva, ação pertinente — nunca inventar saldos ou registros.
- **Carregando:** ação bloqueada contra duplo clique; sem sucesso antecipado.
- **Validação:** erro perto do campo; preservar valor digitado; foco perceptível no erro.
- **Rede:** rascunho preservado; deixar explícito que conclusão não foi confirmada.
- **Incerto:** evitar reenvio; consultar situação antes de tentar novamente; no demo essa consulta é fictícia.
- **Concorrência:** dados podem ter mudado; pedir revisão antes de nova tentativa.
- **Segurança visual:** em sessão expirada, ocultar todos os conteúdos financeiros internos do participante; não confundir com controle real de acesso.
- **Histórico imutável em apresentação:** recusa não apaga lançamento; reenvio vira novo lançamento; correção/anulação só conceitual até a arquitetura definir autorização.

### Regras monetárias que a UI deve espelhar

- Aceitar representações equivalentes `140.00`, `0.01`, `10.50`, `10.500` (zeros adicionais não são fração efetiva).
- Rejeitar `140.005`, `0.001` e outras frações efetivas de centavo, **sem arredondamento silencioso**.
- Não depender de ponto flutuante para exatidão. A demo usa centavos inteiros.
- Não autorizar redução de cota abaixo de confirmado+pendente; somar pendentes apenas ao **comprometido**, não ao arrecadado.
- No-op de cota equivalente: preservar histórico e números, com feedback neutro.

**Observação:** estes são contratos de **comportamento visual**, não contratos de API ou especificação de classes C#.

---

## 06 — Dados e integração futura

**Objetivo:** distinguir fatos da demonstração R05.1-FINAL de informações e validações que dependerão do sistema real. **Nenhum endpoint, formato JSON de API, tabela ou contrato definitivo é criado aqui.**

### Fontes e natureza dos dados

| Informações | No HTML isolado | No produto futuro | Responsável por garantir regra |
|---|---|---|---|
| Vaquinha e título | Dados de sessão simulados (`Viagem da galera`) | Vaquinhas autorizadas ao usuário | API/domínio/controle de acesso |
| Participantes ativos | Fixture Ana/Bruno/Carla, Davi ativável | Participantes com associação válida | Domínio e autorização; DEC-018 |
| Convite individual | Objeto local nome/e-mail/cota/estado | Convite real com estado, e-mail de destino e cota proposta | Serviço/domínio; DEC-019 |
| Código temporário | **`TESTE` apenas como atalho QA** | Verificação de código por mecanismo aprovado | Arquitetura; regras ainda pendentes |
| Cota | Centavos inteiros no protótipo | Valor monetário exato, cota positiva | Domínio C#; `ValorMonetario` e participação |
| Total combinado | Soma local de cotas de ativos | Soma autoritativa das participações financeiras ativas | Domínio C#, sem contar convites não ativos |
| Arrecadado | R$210 base fictícia + pagamentos confirmados simulados | Soma de lançamentos confirmados válidos | Domínio C# / persistência |
| Disponível individual | Cota − confirmados − pendentes válidos | Valor autoritativo sujeito a concorrência | Domínio C#; UI só orienta |
| Declaração de pagamento | Nova entrada em array local `LAN-...` | Registro independente com estado e identidade do titular | Domínio C# e backend |
| Comprovante | Nome de arquivo selecionado, sem upload | Armazenamento, autorização e retenção a definir | Backend/segurança/documentação |
| Recusa | Motivo guardado na sessão local | Motivo persistido e acessível a titular/admin | Domínio, trilha de auditoria |
| Edição de cota | Checagem local + registro de histórico se mudou | Checagem autoritativa, concorrência, histórico | Domínio; WACA-DOMAIN-03-02 |
| Correção de confirmado | Somente narrativa de UI | Anulação e novo lançamento relacionados | Arquitetura/domínio; autorização pendente |
| Sessão/ator | QA troca perfil, guarda de tela local | Autenticação/autorização reais | Backend; política de sessão ainda aberta |

### Invariantes financeiras vinculantes

1. Todo valor válido tem precisão de **centavos**; entradas com frações efetivas de centavo são inválidas. A apresentação pode aceitar zeros extras semanticamente equivalentes.
2. A cota financeira ativa é positiva e vem de participação confirmada, não de convite apenas emitido.
3. Arrecadado confirmado soma apenas pagamentos válidos confirmados; pendentes não contam, mesmo que haja comprovante.
4. Disponível para registrar depende de cota menos confirmado menos pendente; recusa libera disponibilidade sem apagar o registro.
5. Alterações não podem reduzir cota abaixo do comprometido; se o valor em centavos não mudou, **nenhum** histórico novo.
6. Ativação de convite tem proteção contra revogação/expiração entre verificação e aceite; só uma ativação válida contabiliza cota.
7. Histórico de declarações, recusas, motivos, anulações e correções deve preservar os fatos anteriores.
8. Encerrar participação não pode apagar pagamentos confirmados historicamente; política de encerramento **DEC-017** continua pendente.

### Responsabilidades da UI versus sistema real

**Interface pode:** orientar entrada de dados, oferecer validação imediata de UX, mostrar carregamento, bloquear clique repetido visualmente, explicar erros, proteger visualmente navegação expirada, exibir estados autorizados, adaptar layout, manter rascunho local recuperável.

**Interface não pode substituir:** autorização por papel/vínculo, verificação real de convite e código, proteção física dos comprovantes, soma autoritativa, decisão atômica de confirmação, detecção de conflitos, persistência histórica, idempotência e proteção contra requisições diretas.

A futura integração deverá respeitar a **DEC-018 no retorno dos dados**: não entregar cotas/estados/comprovantes de terceiros ao cliente do participante para escondê-los com CSS. O conjunto exato de contratos de dados será definido pela equipe técnica depois da auditoria deste pacote, não por este documento.

### Cenários fictícios e valores

| Cenário | Valor de referência | Observação |
|---|---:|---|
| Combinado antes de Davi | R$430,00 | Ana 150 + Bruno 180 + Carla 100 |
| Arrecadado antes de novos eventos | R$210,00 | Apenas confirmado do grupo |
| Convite de Davi | R$120,00 | Ainda não contabilizado ao emitir |
| Combinado após ativar Davi | R$550,00 | Arrecadado permanece R$210 sem nova confirmação |
| Cota Bruno | R$180,00 | Exemplo T0 |
| Bruno confirmado | R$60,00 | Mesmo em T1 após declaração |
| Bruno pendente T0 | R$80,00 | Registro anterior |
| Bruno disponível T0 | R$40,00 | 180 − 60 − 80 |
| Bruno pendente T1 | R$120,00 | R$80 anterior + R$40 novo |
| Bruno disponível T1 | R$0,00 | Nenhum novo registro até liberar limite |

**Não copiar fixtures como dados de teste obrigatórios do domínio de produção**. São exemplos de UX usados para critérios verificáveis.

### Observação sobre acessos especiais

O organizador pode ser contribuinte e confirmar o próprio pagamento com autoria rastreável, conforme regra de produto informada na R03. Isso **não** determina um mecanismo de segurança, tratamento de conflito de interesse ou permissão técnica específica; essas decisões pertencem ao backend e à arquitetura.

---

## 07 — Critérios dos 49 testes

**Fonte verificável:** `testes/RESULTADOS-R05.1-FINAL.json`, `teste_r05_1_final.py` e `test-run.log`, copiados do UX-R05.1-FINAL. O ChatGPT principal informou reexecução independente **49/49 aprovados**. Durante esta consolidação documental **não houve nova execução da suíte**.

**Interpretação:** a aprovação abaixo é da **demonstração local**. Para o futuro frontend, cada linha torna-se um **critério de aceitação a reexecutar e adaptar à integração real**, não um resultado já aprovado do React. Casos de segurança/autorização de API, autenticação e dispositivos precisam de testes adicionais, não presentes nessa suíte.

### Resumo da evidência histórica

- 21 cenários base R05 **reconstruídos do roteiro anterior** na suíte R05.1.
- 23 verificações adicionais R05.1 de precisão, convites, histórico, sessão e responsividade.
- 5 verificações R05.1-FINAL de edição de cota sem diferença real.
- Resultado da última suíte entregue: **49 aprovados, 0 falhas**; ambiente Chromium headless/Playwright com HTML em memória.

### Lista integral de critérios herdados

| Nº | Critério a preservar na implementação futura | Resultado histórico no protótipo |
|---:|---|---|
| 01 | R05-01 Marca original e abertura | APROVADO (demo) |
| 02 | R05-02 Organizador vazio, validação, criação e carregamento | APROVADO (demo) |
| 03 | R05-03 Convite DEC-019 e contabilização após ativação | APROVADO (demo) |
| 04 | R05-04 DEC-018 nomes sem valores de terceiros | APROVADO (demo) |
| 05 | R05-05 Davi declara e organizador confirma | APROVADO (demo) |
| 06 | R05-06 Cota 139 bloqueada e 140 aceita com histórico | APROVADO (demo) |
| 07 | R05-07 Pagamento 41 bloqueado e 40 pendente | APROVADO (demo) |
| 08 | R05-08 Rejeição motivada libera limite e mantém histórico | APROVADO (demo) |
| 09 | R05-09 Somente confirmação aumenta arrecadado | APROVADO (demo) |
| 10 | R05-10 Sessão expirada oculta e revalidação retorna | APROVADO (demo) |
| 11 | R05-11 Erro de rede mantém rascunho | APROVADO (demo) |
| 12 | R05-12 Resultado incerto bloqueia reenvio | APROVADO (demo) |
| 13 | R05-13 Concorrência mantém cota e rascunho | APROVADO (demo) |
| 14 | R05-14 Convite inválido / expirado | APROVADO (demo) |
| 15 | R05-15 Correção financeira conceitual não executa anulação | APROVADO (demo) |
| 16 | R05-16 Responsividade sem scroll horizontal 360px | APROVADO (demo) |
| 17 | R05-17 Responsividade sem scroll horizontal 390px | APROVADO (demo) |
| 18 | R05-18 Responsividade sem scroll horizontal 430px | APROVADO (demo) |
| 19 | R05-19 Responsividade sem scroll horizontal 820px | APROVADO (demo) |
| 20 | R05-20 Responsividade sem scroll horizontal 1280px | APROVADO (demo) |
| 21 | R05-21 Foco e CTA em viewport curto | APROVADO (demo) |
| 22 | R05.1 precisão rejeita quota=0.001 | APROVADO (demo) |
| 23 | R05.1 precisão rejeita quota=140.005 | APROVADO (demo) |
| 24 | R05.1 precisão rejeita edit=140.005 | APROVADO (demo) |
| 25 | R05.1 precisão rejeita pay=0.001 | APROVADO (demo) |
| 26 | R05.1 precisão rejeita pay=10.501 | APROVADO (demo) |
| 27 | R05.1 precisão convite aceita 140.00 | APROVADO (demo) |
| 28 | R05.1 precisão convite aceita 0.01 | APROVADO (demo) |
| 29 | R05.1 precisão convite aceita 10.50 | APROVADO (demo) |
| 30 | R05.1 precisão convite aceita 10.500 | APROVADO (demo) |
| 31 | R05.1 edição permite zeros adicionais e centavos exatos | APROVADO (demo) |
| 32 | R05.1 pagamento aceita 10.500 como 10.50 | APROVADO (demo) |
| 33 | R05.1 revogado após verificação não pode aceitar | APROVADO (demo) |
| 34 | R05.1 revogação durante aceite bloqueia conclusão tardia | APROVADO (demo) |
| 35 | R05.1 não reabre aceite nem recusa convite ativo | APROVADO (demo) |
| 36 | R05.1 Bruno rejeita e redeclara com dois lançamentos preservados | APROVADO (demo) |
| 37 | R05.1 Davi conserva recusado após segunda declaração | APROVADO (demo) |
| 38 | R05.1 sessão expirada protege todos os acessos internos | APROVADO (demo) |
| 39 | R05.1 regressão DEC-018 no resumo e lista do Davi | APROVADO (demo) |
| 40 | R05.1 regressão responsividade 360px | APROVADO (demo) |
| 41 | R05.1 regressão responsividade 390px | APROVADO (demo) |
| 42 | R05.1 regressão responsividade 430px | APROVADO (demo) |
| 43 | R05.1 regressão responsividade 820px | APROVADO (demo) |
| 44 | R05.1 regressão responsividade 1280px | APROVADO (demo) |
| 45 | R05.1-FINAL cota 180 equivalente 180 sem histórico | APROVADO (demo) |
| 46 | R05.1-FINAL cota 180 equivalente 180.00 sem histórico | APROVADO (demo) |
| 47 | R05.1-FINAL cota 180 equivalente 180.000 sem histórico | APROVADO (demo) |
| 48 | R05.1-FINAL cota alterada depois equivalência sem novo histórico | APROVADO (demo) |
| 49 | R05.1-FINAL no-op não desativa validação de fração de centavo | APROVADO (demo) |

### Recomendações para transformar os testes em aceitação futura

#### 1. Testes de UI em navegador

Reexecutar as jornadas com viewport 360, 390, 430, 820 e 1280 px; medir `scrollWidth` versus `clientWidth`; exercitar navegação por teclado, foco visível, teclado virtual real (posteriormente) e estado com formulário preenchido quando há rede/concorrência.

#### 2. Testes de regras com integração autorizada

Validar a precisão monetária no backend C# e não apenas no campo; convite somente ativa após verificação e aceite com estado ainda válido; operações idempotentes e atômicas; valores de cotas e de arrecadado calculados por fonte autoritativa; no-op não gera histórico; cada declaração cria lançamento distinto; a rejeição nunca apaga o lançamento anterior.

#### 3. Testes de segurança e privacidade (**novos, não cobertos pelos 49**)

Verificar controle de acesso real por papel/vínculo, consultas diretas, arquivos e URLs de comprovantes, filtros de busca, histórico, notificações e mensagens de erro. O painel QA permite alternar papéis deliberadamente e não é modelo de autenticação de produção.

#### 4. Testes de dispositivo e acessibilidade (**novos, não cobertos pelos 49**)

Testar zoom 200% e 400%, leitores de tela (VoiceOver/TalkBack), teclados físicos e virtuais, Safari/WebKit, Android/iOS físicos, safe areas e orientação. Rever texto pequeno e CTA fixo em telas com histórico longo.

#### 5. Evidências originais disponíveis

As capturas ficam em `evidencias/`. Exemplos: `08-dois-lancamentos-bruno.png`, `09-dois-lancamentos-davi.png`, `10-sessao-expirada-bloqueio.png`, `no-op-cota-180-equivalente.png`, `11-responsivo-390.png`, `11-responsivo-1280.png`.

**Gate:** somente após repetir e ampliar esses critérios para o frontend/autorização real, e após permissão expressa para implementar, deve-se falar em aceite de produção.

---

## 08 — Pendências e gates

**Status:** este documento não resolve pendências e **não autoriza implementação**. DEC-018 e DEC-019 estão aprovadas e não devem ser reabertas sem decisão formal.

| ID | Questão aberta | Responsável proposto | Consequência para frontend/UX |
|---|---|---|---|
| F-01 | Autenticação e recuperação de acesso do organizador | Proprietário + arquitetura | Fluxo visual de entrada não fixa login real |
| F-02 | Sessão de participante, revalidação e expiração | Arquitetura | Tela bloqueada é aprovada visualmente; mecanismo real pendente |
| F-03 | Código temporário (formato, validade, tentativas, reenvio) | Arquitetura | Não fixar quantidade de dígitos, tempo ou provedor |
| F-04 | Convite expirado/revogado, reemissão e recuperação | Arquitetura/produto | Não oferecer ação de reemissão como disponível sem regra aprovada |
| F-05 | Concorrência, persistência, idempotência e eventos financeiros | Arquitetura/domínio | Revalidar cota e convite no servidor; guardar histórico corretamente |
| F-06 | Encerramento de participação **DEC-017** e efeito no combinado | Proprietário + arquitetura | Não inventar baixa/exclusão; preservar arrecadado histórico |
| F-07 | Quem solicita, autoriza e executa anulação/correção de confirmado | Arquitetura/produto | Fluxo continua somente conceitual |
| F-08 | Dados auditáveis de autoria, vínculo e retenção de correções | Arquitetura | Histórico visual só exemplifica, não determina esquema |
| F-09 | Formatos, tamanho, armazenamento, retenção e acesso a comprovantes | Arquitetura/segurança | Anexo continua opcional; sem requisitos de upload inventados |
| F-10 | Proteção real dos dados DEC-018 (inclusive links, arquivos, logs e APIs) | Arquitetura/segurança | Testes de UI não comprovam segurança |
| F-11 | Meta independente estará no MVP? | Proprietário + ChatGPT principal | Provisoriamente omitida; decisão de escopo final pendente |
| F-12 | SVG-mestre fiel à imagem aprovada e homologação de HEX/medidas/componentes | Proprietário + design | Manter arte raster original; tokens ainda candidatos |
| F-13 | Testes de dispositivo: iOS/Safari, Android, teclado virtual, leitor de tela, zoom | QA/front futuro | Responsividade R05.1 só foi testada em viewport Chromium |
| F-14 | Contratos entre frontend futuro e API/domain C# | ChatGPT principal/arquitetura | Não definidos neste handoff |

### Gates sequenciais antes do código de produção

1. **Auditoria deste pacote:** consistência do inventário, fluxos, privacidade, tokens e artefatos originais.
2. **Decisões de produto/arquitetura:** fechar bloqueios necessários ao MVP (principalmente autenticação, sessão, convites reais e integração financeira) sem reabrir DEC-018/019.
3. **Homologação de design:** aprovar tokens exatos, logo-mestre em missão separada, responsividade e acessibilidade de uso real.
4. **Especificação técnica autorizada:** contratos de API e responsabilidades do domínio revisados pelo ChatGPT principal.
5. **Autorização expressa do proprietário:** somente então começar trabalho no repositório Waca.

### Limites da evidência existente

- **49/49** referem-se a interações locais no Chromium de um HTML de demonstração; 21 cenários foram reconstruídos de roteiro histórico no ciclo R05.1.
- Não comprova segurança, autenticação, autorização backend, persistência, transações, upload, qualidade de integração, performance ou teste em aparelho físico.
- Painel QA e alternância de papéis são **recursos exclusivos de auditoria**, não funções de usuário.
- O HTML e o resultado dos testes são copiados da versão auditada; nenhuma suíte foi rodada novamente como requisito desta consolidação documental.

---

## 09 — Encaminhamento à arquitetura

**Para:** ChatGPT principal responsável por produto e arquitetura.  
**Data:** 24/11/2026.  
**Resultado da origem:** UX-R05.1-FINAL aprovada como referência visual e funcional, **49/49 testes**, segundo auditoria comunicada.  
**Status do presente documento:** **enviado para auditoria de consolidação**; nenhuma implementação autorizada.

### Finalidade e material entregue

Consolidar o Design System, inventário de telas, navegação, comportamentos, dados e responsabilidades futuras, 49 critérios de aceitação, pendências e artefatos da versão final — sem inventar APIs ou redesenhar telas. Inclui HTML final **inalterado**, marca oficial **inalterada**, evidências e resultados anteriores.

### Ordem recomendada de leitura

1. `01-VISAO-ESCOPO-DECISOES.md` — invariantes e exclusões.
2. `02-DESIGN-SYSTEM-E-REFERENCIA.md` — estética e tokens **candidatos**.
3. `03-INVENTARIO-TELAS-COMPONENTES.md` — inventário agrupado, papéis e reutilização segura.
4. `04-MAPA-DE-NAVEGACAO.md` + `documentos/MAPA-NAVEGACAO.png` — jornadas e transições.
5. `05-MATRIZ-COMPORTAMENTOS.md` — ação, entrada, erro, sucesso, privacidade.
6. `06-DADOS-INTEGRACAO-FUTURA.md` — demonstração versus domínio/API.
7. `07-ACEITE-49-CENARIOS.md` — regressões herdadas e lacunas.
8. `08-PENDENCIAS-E-GATES.md` — decisões e aprovações pendentes.

### O que está pronto

- Linguagem visual aprovada como referência: marca original e baixa densidade.
- DEC-018 e DEC-019 documentadas em todas as jornadas.
- Telas e microcópias do MVP consolidadas, com registros financeiros privados por papel.
- Estados do protótipo navegável: campos inválidos, loading, rede, resultado incerto, concorrência, convite revogado/expirado, sessão expirada, pagamentos em análise e rejeitados.
- Regressão histórica de 49 cenários aprovada independentemente, segundo devolutiva oficial.
- Demonstração de no-op: nova cota numericamente igual não grava alteração.

### O que **não** está pronto

- Nenhuma API, autenticador, banco, fluxo de cobrança ou infraestrutura real.
- Nenhum contrato definitivo entre frontend e backend.
- Nenhum SVG-mestre homologado; a imagem original é a referência única.
- Nenhuma homologação dos HEX/dimensões como valores finais de produção.
- Nenhuma aprovação de comportamento de encerramento DEC-017 ou autorização para anulação financeira.
- Nenhuma certificação de usabilidade com aparelhos reais, teclado virtual, leitor de tela ou segurança.

### Recomendações para a auditoria

1. Verificar os hashes do HTML e da marca comparando com `MANIFESTO-SHA256.txt`.
2. Reproduzir no protótipo: Bruno 180/60/80/40; declaração R$40; recusa com motivo e histórico; novo lançamento preservado; no-op 180/180.000.
3. Conferir convite Davi R$120: combinado de R$430 para R$550 **somente após aceitação e ativação**; caso revogado, não ativa.
4. Conferir participante ativo com lista nominal sem finanças de terceiros, inclusive após expiração de sessão.
5. Validar quais pendências bloqueiam a autorização do MVP e quais podem ser tratadas depois sem mudar as decisões UX aprovadas.

### Declaração de integridade

Os recursos foram **copiados, não editados**: HTML de UX-R05.1-FINAL e PNG de marca mantêm seus hashes de origem. Capturas, log, JSON e suíte de regressão também são evidências do ciclo anterior. Nenhum arquivo do repositório `GuiFurlaneti/Waca` foi lido ou modificado nesta consolidação; o trabalho ocorreu apenas em `/mnt/data`.

**Decisão solicitada ao ChatGPT principal:** aprovar ou devolver este handoff consolidado para planejamento posterior. **Não** tratar essa aprovação documental como autorização para escrever React.

---

## 10 — Rastreabilidade

Este arquivo demonstra de onde vieram as afirmações de UX. **Os arquivos de fonte listados estavam disponíveis no ambiente de preparação e foram inspecionados; somente artefatos necessários foram copiados para o pacote.** Não buscar equivalentes externos nem substituir a referência aprovada por uma imagem gerada.

| Prioridade | Fonte revisada | Usada para |
|---|---|---|
| 1 | Devolutiva oficial **WACA-UX-HANDOFF-FINAL**, 24/11/2026 | Status aprovado como referência, 49 testes reexecutados, escopo da consolidação, proibição de código de produção |
| 1 | `/mnt/data/WACA-UX-R05.1-FINAL/Prototipo-Waca-R05.1-FINAL.html` | Páginas e componentes presentes, microcópias, comportamento local, estilos observados, IDs dos cenários |
| 1 | `/mnt/data/WACA-UX-R05.1-FINAL/RESULTADOS-R05.1-FINAL.json` e `teste_r05_1_final.py` | Lista integral dos 49 testes históricos; sem extrapolar para aceite real de API/segurança |
| 1 | `/mnt/data/WACA-REFERENCIA-VISUAL-APROVADA.png` | Identidade original da vaca, mantida byte a byte |
| 2 | `WACA-UX-R03-AUDITORIA/WACA-UX-RULES-01-R03.md` | DEC-018, DEC-019, política de dados por papel, exemplo financeiro T0/T1/T2 |
| 2 | `WACA-UX-R04-AUDITORIA/documentos/WACA-DS-01-R04.md` | Tokens candidatos, contraste, responsividade e limitações |
| 2 | `WACA-UX-R04-AUDITORIA/documentos/WACA-WIREFRAMES-HIFI-R04.md` | Catálogo de superfícies, estados e microcópias originais, posteriormente corrigidos em R04.1/R05.1 |
| 2 | `WACA-UX-R05.1-AUDITORIA/documentos/MAPA-TRANSICOES-R05.1.md` | Exceções de convite, pagamentos independentes e guarda de sessão |
| 2 | `WACA-UX-R05.1-AUDITORIA/documentos/PROBLEMAS-E-PENDENCIAS-R05.1.md` e `WACA-UX-R04.1-AUDITORIA/documentos/WACA-R04.1-PENDENCIAS.md` | Limitações de integração, segurança, histórico, DEC-017 e acessibilidade |
| 3 | `WACA-UX-R05.1-FINAL/test-run.log` e capturas | Corroboração do relatório de 49 testes e de estados verificados |

### Política de prevalência

1. As decisões **DEC-018** e **DEC-019** e os requisitos financeiros da auditoria prevalecem sobre propostas antigas.
2. A **UX-R05.1-FINAL auditada** prevalece sobre telas e fluxos desatualizados da R04/R05 para comportamentos corrigidos.
3. A **imagem original aprovada** prevalece sobre pranchas geradas que tenham alterado traços da vaca.
4. Tokens específicos são **candidatos**, não “aprovados” pelo simples fato de existirem no CSS do protótipo.
5. Regras técnicas pendentes não podem ser inferidas de UI simulada nem de fixtures.

### Integridade e controles documentais

- SHA-256 da marca: `66d6ea95f45b0c063e28c9eb4667303024f2c91449993f664d1be3e1b8dd3f23`.
- SHA-256 do HTML R05.1-FINAL: `462b317a93c5f6253fcbbec4d1a5caf05c5cf6b80afeb5c009a6d50f2af87cc3`.
- O manifesto do pacote permite verificar todos os arquivos entregues, mas **não substitui auditoria de segurança**.
- A documentação consolidada e o diagrama foram **novos arquivos de handoff**; o protótipo, a marca, os testes e as capturas **não foram modificados**.

---

