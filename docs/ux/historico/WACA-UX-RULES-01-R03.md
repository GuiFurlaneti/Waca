# WACA-UX-RULES-01 — Matriz de exibição R03

**Status:** DEC-018 e DEC-019 aplicadas; questões não homologadas identificadas. Sem contratos técnicos.

## 1. Decisões oficiais

- **DEC-018 (substitui DEC-013):** nomes dos integrantes ativos e os totais agregados são visíveis aos integrantes autorizados. Cota, pagamentos, estados financeiros, comprovantes, justificativas e histórico individual de terceiros **não** são visíveis a participantes comuns. Sem inadimplência pública nem ranking. Organizador consulta o que precisa para administrar.
- **DEC-019:** antes do convite, organizador informa **nome + e-mail + cota positiva**. Convite individual vinculado ao e-mail; código temporário enviado para verificação. Só com verificação **e aceite**, seguidos de ativação confirmada, há participação financeira. Apenas cotas ativas contam no total combinado. Convites pendentes, expirados, recusados, revogados não contam. Sem conta tradicional obrigatória de participante.
- **Financeiro:** declaração começa em análise; somente confirmação manual válida integra arrecadado; pendentes + confirmados ocupam cota; comprovante opcional; recusa requer motivo; edição de cota tem histórico e mínimo comprometido; pagamento confirmado é corrigido por anulação e novo lançamento preservando original. Organizador pode ser participante e confirmar o próprio pagamento, com autoria/auditoria.

## 2. Matriz de acesso e apresentação

Legenda: **Sim** autorizado; **Não** proibido; **Cond.** conforme papel e vínculo; **Pendente** somente detalhe não decidido.

| Informação/ação | Convidado antes de ativar | Participante ativo | Organizador |
|---|---|---|---|
| Prévia segura do convite endereçado ao próprio e-mail | Sim (mediante vínculo; sem dados internos) | Não necessário | Cond. gestão |
| Nomes dos participantes ativos | Não | Sim | Sim |
| Total arrecadado confirmado | Não | Sim | Sim |
| Total combinado de participações ativas | Não | Sim | Sim |
| Cota e pagamentos próprios | Não | Sim | Cond. se também contribui |
| Cota/estados/comprovantes/motivos de terceiros | Não | **Não** | Sim, para gestão |
| Histórico financeiro de terceiros | Não | **Não** | Sim, para gestão |
| Convites pendentes/expirados/recusados/revogados | Não (exceto estado do próprio convite) | Não | Sim |
| Criar/emitir/revogar convites não ativados | Não | Não | Sim |
| Definir/editar cotas | Não | Não | Sim |
| Declarar pagamento próprio | Não | Sim, se houver limite | Cond. se também participa |
| Confirmar/recusar pagamento | Não | Não | Sim, inclusive próprio com rastreabilidade |
| Histórico pessoal de recusa e comprovantes | Não | Sim, próprios | Cond. se também participa |
| Despesas, saldo e meta independente como tela MVP | Fora do MVP | Fora do MVP | Fora do MVP |

**O convite não ativo não habilita tela de resumo, integrantes ou pagamentos.** Não mostrar navegação proibida, inclusive chevrons, badges, notificações e prévias de busca.

## 3. Contratos visuais (não API)

### `InviteDraft` / `InviteCard`
- Campos do organizador **obrigatórios**: nome, e-mail, cota positiva. Exibir valor como **'Cota proposta (não contabilizada até ativação)'** até aceite e ativação confirmados.
- Tela de convites: estado legível por texto e ícone, e-mail mascarado nas notificações quando apropriado, sem exposição a participantes alheios.
- **Pendente / Expirado / Recusado / Revogado:** não contribui para combinado, não integra lista de ativos; renovação ou reemissão dependem de definição arquitetural.
- **Aceito e ativo:** move-se para participantes ativos; soma cota ao total combinado **uma única vez**, após confirmação.
- **Código verificado, aceite pendente:** continua não ativo, não contabilizado. Caso o servidor conclua verificação e aceite juntos, a interface ainda exige mensagem de confirmação inequívoca de entrada.

### `Participants`
- Participante comum: **nome e avatar/inicial neutra** de integrante ativo, sem cota, pago, falta, em análise, rejeição, classificação ou link para dado financeiro alheio.
- Organizador: seção 'Participantes ativos' com nomes e cotas; seção independente 'Convites' com não ativos, status e cota proposta. Nenhum convite emitido vira participante público automaticamente.

### `ListItem`
- Variante pública de pessoa **sem** segunda linha financeira ou badges de quitação.
- Variante administrativa contextual pode mostrar status/cota para organizador.
- Variante de convite pode mostrar e-mail e cota proposta só em superfície administrativa.

### `MoneySummary`
- `Arrecadado confirmado` = soma de pagamentos confirmados válidos. **Não** inclui pendentes; recebimentos confirmados antigos preservados quando participação se encerra, conforme regra de não apagar valores.
- `Total combinado` = soma de cotas de **participações financeiras ativas**. Nunca incluir convites pendentes/expirados/recusados/revogados.
- Se `total combinado` = 0, mostrar valor rotulado e **sem porcentagem**; arrecadado pode ser positivo por histórico de encerramentos e não deve ser apagado.
- Meta independente permanece fora das telas do primeiro MVP como **proposta de escopo**, sujeita a consolidação; não confluir com combinado.

### `QuotaEditor`
- Somente organizador. Cota positiva. Em edição, mínimo não inferior a confirmados + em análise ativos. Preservar alterações históricas e sinalizar concorrência. Organizador-contribuinte obedece às mesmas regras.

### `PaymentForm` / `PaymentReview`
- Disponível = cota − confirmados válidos − pendentes ativos; rejeitado não ocupa limite. Envio positivo ≤ disponível. Comprovante opcional; ausência rotulada.
- Enviado = **'Em análise'**, não 'Recebido'. Confirmação é manual e só vale após resposta do sistema; recusa com motivo obrigatório e rastreado; não aceitar reenvio duplicado em resultado incerto.

### `History`
- Pessoal: pagamentos próprios confirmados, em análise, recusados e seus motivos; anulados e novos lançamentos vinculados **próprios**.
- Administrativo: decisões, autor, data, cotas, anulações e correções; pode conter registros do próprio organizador como contribuinte.
- Nunca usar feed público 'Bruno não pagou', rankings ou resumo por participante em telas de integrantes comuns.

## 4. Snapshot financeiro fictício de teste

| Variável | T0 — antes de novo registro de Bruno | T1 — após envio de mais R$40 |
|---|---:|---:|
| Cota Bruno | R$180 | R$180 |
| Confirmado Bruno | R$60 | R$60 |
| Pendentes Bruno | R$80 (1 registro) | R$120 (R$80 + R$40; 2 registros) |
| Ainda registrável Bruno | R$40 | R$0 |
| Arrecadado total grupo | R$210 | R$210 |
| Combinado de ativos | R$430 | R$430 |

**Convite de Davi, cota proposta R$120, pendente em T0/T1:** combinado não muda. **T2 após aceite+ativação de Davi:** combinado R$550, arrecadado R$210 (sem outras alterações). Em T1 o novo registro de R$40 **não** substitui o registro anterior de R$80.

## 5. Regras de acessibilidade e privacidade transversal

Verificar também notificações, títulos de acessibilidade, arquivos, URLs profundas, pesquisa, exportações e estados vazios, não só texto visual. Status em texto + ícone. Erros vinculados ao campo, foco no primeiro erro, rascunho preservado em falha recuperável. A matriz é exigência de **experiência**, não substitui controles de acesso reais a serem definidos pela arquitetura.

## 6. Cenários de auditoria

- [ ] Convidado só vê prévia segura do próprio convite; nenhum total ou nome interno antes de ativação.
- [ ] Emitir convite de Davi R$120 não altera R$430; ativá-lo altera para R$550 **apenas uma vez**.
- [ ] Expirar, recusar e revogar convite pendente não altera o combinado nem o arrecadado.
- [ ] Participante lista Ana/Bruno/Carla **sem** valores/estados alheios; histórico só do próprio.
- [ ] Bruno registra R$40 T0, passa a pendentes R$120 T1, sem mudar arrecadado R$210.
- [ ] Recusar R$40 com motivo libera R$40 para novo envio e preserva a recusa.
- [ ] Cota de Bruno não pode cair para R$139 no T0; mínimo R$140.
- [ ] Organizador pode decidir próprio pagamento com autoria preservada.
- [ ] Encerramento de participação não faz dinheiro validamente arrecadado desaparecer; política do combinado fica sinalizada como pendente.
- [ ] Nenhuma tela do MVP contém despesas, saldo negativo ou CTA correspondente.
