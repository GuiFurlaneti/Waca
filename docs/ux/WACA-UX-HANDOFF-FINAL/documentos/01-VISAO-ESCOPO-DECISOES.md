# 01 — Visão, escopo e decisões vinculantes

**Produto:** Waca, PWA mobile-first de gestão de fundos coletivos.  
**Fonte funcional:** WACA-UX-R05.1-FINAL, auditoria aprovada como referência UX.  
**Destino:** revisão de arquitetura e planejamento de frontend React, não código implementável.

## Experiência alvo

Uma pessoa organiza uma vaquinha, convida nominalmente por e-mail com cota positiva predefinida, analisa declarações de pagamento e acompanha o arrecadado. Um participante verifica o convite por código temporário, aceita a cota, consulta dados agregados e apenas os próprios pagamentos, declara contribuições e acompanha o histórico. Usabilidade clara, pouco atrito, uma ação principal por contexto.

## Decisões aprovadas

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

## Cenários de dados **fictícios** e temporalidade

### Grupo de exemplo antes de Davi

- Ativos: Ana (R$150), Bruno (R$180), Carla (R$100).
- Total combinado de cotas ativas: **R$430**.
- Arrecadado confirmado pelo grupo: **R$210**.
- Bruno: confirmado R$60, em análise R$80, disponível para nova declaração R$40.
- Convite de Davi: cota **proposta** R$120, ainda pendente; **não** integra R$430.

### Após aceite e ativação de Davi

- Total combinado passa a **R$550** (R$430 + R$120); arrecadado continua R$210 se nenhum outro pagamento for confirmado.
- Davi só passa a ter participação financeira e ver o grupo após a ativação confirmada.

### Bruno envia R$40

- Declaração nova e independente de R$40, agora **em análise**.
- Bruno: R$60 confirmados, R$120 pendentes (R$80 antigos + R$40 novos), disponível R$0.
- Arrecadado do grupo **continua R$210**. Após confirmação válida desses R$40, se nenhum outro evento intervier, arrecadado passa a R$250.
- Se R$40 forem recusados, permanecem no histórico, liberam R$40 para nova declaração e **não** alteram o arrecadado.

## Fora do primeiro MVP deste handoff

- Despesas coletivas, cálculo de saldo após despesas e saldo negativo; pertencem a fase posterior.
- Ranking de contribuições, inadimplência pública e exposição financeira de terceiros.
- Login obrigatório tradicional para participante, pagamentos reais, integração bancária e upload real.
- Meta independente não foi exibida nas telas R05.1; **a decisão definitiva de escopo da meta ainda está pendente**.
- Correção/anulação de pagamento confirmado é **fluxo conceitual**: não definir autorização nem executar uma operação real.

## Status da consolidação

Aprovação de UX **não** é liberação automática do frontend. O ChatGPT principal deve validar este pacote, fechar as decisões pendentes e somente então preparar instruções técnicas com aprovação explícita do proprietário.
