# 05 — Matriz de comportamentos e estados

**Leitura:** “sucesso” significa **resultado de UX que a futura interface deve apresentar após confirmação autoritativa do sistema**. No HTML R05.1-FINAL isso é apenas simulado em memória. Não há API, transação real nem autorização implementada.

## Organizador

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

## Convidado e participante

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

## Estados transversais obrigatórios

- **Inicial/vazio:** título, descrição objetiva, ação pertinente — nunca inventar saldos ou registros.
- **Carregando:** ação bloqueada contra duplo clique; sem sucesso antecipado.
- **Validação:** erro perto do campo; preservar valor digitado; foco perceptível no erro.
- **Rede:** rascunho preservado; deixar explícito que conclusão não foi confirmada.
- **Incerto:** evitar reenvio; consultar situação antes de tentar novamente; no demo essa consulta é fictícia.
- **Concorrência:** dados podem ter mudado; pedir revisão antes de nova tentativa.
- **Segurança visual:** em sessão expirada, ocultar todos os conteúdos financeiros internos do participante; não confundir com controle real de acesso.
- **Histórico imutável em apresentação:** recusa não apaga lançamento; reenvio vira novo lançamento; correção/anulação só conceitual até a arquitetura definir autorização.

## Regras monetárias que a UI deve espelhar

- Aceitar representações equivalentes `140.00`, `0.01`, `10.50`, `10.500` (zeros adicionais não são fração efetiva).
- Rejeitar `140.005`, `0.001` e outras frações efetivas de centavo, **sem arredondamento silencioso**.
- Não depender de ponto flutuante para exatidão. A demo usa centavos inteiros.
- Não autorizar redução de cota abaixo de confirmado+pendente; somar pendentes apenas ao **comprometido**, não ao arrecadado.
- No-op de cota equivalente: preservar histórico e números, com feedback neutro.

**Observação:** estes são contratos de **comportamento visual**, não contratos de API ou especificação de classes C#.
