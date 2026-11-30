# 02 — Design System e referência visual

## Identidade — aprovada como direção

- **Referência oficial imutável:** `../referencia/WACA-REFERENCIA-VISUAL-APROVADA.png` (SHA-256 `66d6ea95f45b0c063e28c9eb4667303024f2c91449993f664d1be3e1b8dd3f23`).
- Mascote: rosto frontal de vaca com contornos simples em grafite. O HTML embute um **recorte da imagem original**, não novo desenho vetorial. Não confundir recorte de apresentação com SVG-mestre.
- Linguagem: Notion/Inter-like, branco dominante, grafite para leitura, cinza leve para apoio, verde pastel moderado, espaços amplos, poucas caixas e uma ação principal por contexto.
- Não criar nova marca, ilustrações de vaca alternativas, dashboards bancários densos ou cores de destaque sem justificativa.

## Tokens candidatos — observados no HTML final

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

## Contraste de referência, calculado

| Texto/fundo | Relação aproximada |
|---|---:|
| `#292D2C` / `#FFFFFF` | 13,94:1 |
| `#292D2C` / `#A7DEB8` | 9,15:1 |
| `#535E58` / `#FFFFFF` | 6,75:1 |
| `#535E58` / `#EFF1F1` | 5,96:1 |
| `#A04435` / `#FFF0E7` | 5,59:1 |

O contraste precisa ser novamente verificado para **todos os estados reais** (disabled, placeholder, overlay, erro, hover, foco), inclusive texto em escalas menores.

## Tipografia e ritmos — candidatos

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

## Componentes a reutilizar, sem redesenho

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

## Estados e acessibilidade

- Foco visível em `button`, `input`, `textarea`, `select`, links e `summary`; a versão final usa outline de 3 px no foco CSS.
- Mensagens de erro vinculadas ao campo e valor digitado preservado.
- Estado de carregamento **não** deve indicar conclusão antecipada.
- Status por ícone **e texto**; desabilitado com explicação quando possível.
- CTA fixo deve considerar safe area e o teclado virtual; o HTML observa `env(safe-area-inset-bottom)`, mas **não valida teclado físico real**.
- Evitar scroll horizontal e elementos clicáveis menores que o alvo esperado. Testar alto contraste, zoom, leitores de tela e movimento reduzido na futura execução autorizada.

## Responsividade

- 390 px: referência principal de UX; 360 e 430 px: testes executados da demonstração; 820/1280 px: adaptação simulada com painel QA.
- Sem rolagem horizontal nos cinco viewports testados **nos percursos exercitados**; não equivale a homologação visual em aparelhos físicos.
- No desktop do protótipo há um **painel QA** ao lado do celular; isso é uma ferramenta de demonstração, **não uma especificação de navegação desktop do Waca**.
- A definição de layout desktop de produção, breakpoints finais, áreas seguras em iOS/Android e comportamento com teclado real depende de teste posterior.
