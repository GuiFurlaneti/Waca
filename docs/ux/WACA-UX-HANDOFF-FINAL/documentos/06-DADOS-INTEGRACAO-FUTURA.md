# 06 — Dados de demonstração, regras de domínio e integração futura

**Objetivo:** distinguir fatos da demonstração R05.1-FINAL de informações e validações que dependerão do sistema real. **Nenhum endpoint, formato JSON de API, tabela ou contrato definitivo é criado aqui.**

## Fontes e natureza dos dados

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

## Invariantes financeiras vinculantes

1. Todo valor válido tem precisão de **centavos**; entradas com frações efetivas de centavo são inválidas. A apresentação pode aceitar zeros extras semanticamente equivalentes.
2. A cota financeira ativa é positiva e vem de participação confirmada, não de convite apenas emitido.
3. Arrecadado confirmado soma apenas pagamentos válidos confirmados; pendentes não contam, mesmo que haja comprovante.
4. Disponível para registrar depende de cota menos confirmado menos pendente; recusa libera disponibilidade sem apagar o registro.
5. Alterações não podem reduzir cota abaixo do comprometido; se o valor em centavos não mudou, **nenhum** histórico novo.
6. Ativação de convite tem proteção contra revogação/expiração entre verificação e aceite; só uma ativação válida contabiliza cota.
7. Histórico de declarações, recusas, motivos, anulações e correções deve preservar os fatos anteriores.
8. Encerrar participação não pode apagar pagamentos confirmados historicamente; política de encerramento **DEC-017** continua pendente.

## Responsabilidades da UI versus sistema real

**Interface pode:** orientar entrada de dados, oferecer validação imediata de UX, mostrar carregamento, bloquear clique repetido visualmente, explicar erros, proteger visualmente navegação expirada, exibir estados autorizados, adaptar layout, manter rascunho local recuperável.

**Interface não pode substituir:** autorização por papel/vínculo, verificação real de convite e código, proteção física dos comprovantes, soma autoritativa, decisão atômica de confirmação, detecção de conflitos, persistência histórica, idempotência e proteção contra requisições diretas.

A futura integração deverá respeitar a **DEC-018 no retorno dos dados**: não entregar cotas/estados/comprovantes de terceiros ao cliente do participante para escondê-los com CSS. O conjunto exato de contratos de dados será definido pela equipe técnica depois da auditoria deste pacote, não por este documento.

## Cenários fictícios e valores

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

## Observação sobre acessos especiais

O organizador pode ser contribuinte e confirmar o próprio pagamento com autoria rastreável, conforme regra de produto informada na R03. Isso **não** determina um mecanismo de segurança, tratamento de conflito de interesse ou permissão técnica específica; essas decisões pertencem ao backend e à arquitetura.
