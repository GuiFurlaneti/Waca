# 04 — Mapa de navegação e condições de transição

A imagem `MAPA-NAVEGACAO.png` resume os **percursos autorizados da demonstração**, não rotas/API definitivas. Os estados vêm do protótipo R05.1-FINAL e das DEC-018/019.

## 1. Organizador

**Entrada visual** → **Minhas vaquinhas** (estado vazio ou lista) → **Criar vaquinha** → **Resumo** → **Convidar (nome, e-mail, cota positiva)** → **Convites não ativos** / **Participantes ativos**.

A partir do resumo, o organizador também acessa **Fila de pagamentos** → **Detalhe** → [**Confirmar recebimento** | **Rejeitar com motivo**] → **Histórico administrativo**. Da lista administrativa de pessoas pode abrir **Editar cota**, validar mínimo comprometido e guardar a trilha somente em alteração real. A interface inclui **Correção/anulação** apenas como narrativa conceitual.

### Guardas

- Convite apenas emitido não cria participante ativo nem soma cota ao combinado.
- A gestão de convite é separada da administração de participantes ativos.
- Recusa só com justificativa; confirmado e recusado são estados mutuamente exclusivos de um mesmo lançamento.
- Nenhuma operação mostra sucesso enquanto a resposta do sistema não chegar.
- Repetir cota equivalente não gera histórico nem atualização financeira.

## 2. Convidado / participante

**Link individual** → **Prévia segura** → **Código temporário** → **Aceitar cota predefinida** → **Aguardando confirmação da entrada, se necessário** → **Ativação confirmada** → **Resumo coletivo** → [**Integrantes** | **Minha contribuição** → **Declarar pagamento** → **Em análise** | **Meu histórico**].

### Guardas

- Convite inválido, expirado, recusado ou revogado: **não** entra em `p-accept`, não vê dados internos, não soma cota.
- Convite verificado ainda **não** ativa a participação; aceite só funciona se o convite continuar válido no fechamento da operação.
- Convite aceito/ativo não pode retornar a um aceite operacional nem recusar retroativamente por navegação.
- Sessão expirada: qualquer navegação interna do participante encaminha à tela bloqueada; a revalidação é uma **simulação local**, não autenticação real.
- Dados financeiros individuais de terceiros não podem aparecer nem por navegação, listas, histórico, ferramentas auxiliares ou estados de erro.

## 3. Transições financeiras

1. **Bruno T0:** cota R$180, confirmado R$60, em análise R$80, disponível R$40.
2. Bruno declara R$40: nasce novo lançamento independente, **em análise**; T1 pendentes R$120, disponível R$0; arrecadado coletivo **inalterado**.
3. Organizador confirma: apenas após resposta afirmativa válida o lançamento muda para confirmado e o arrecadado aumenta.
4. Organizador recusa: exige motivo, preserva lançamento/motivo, libera a disponibilidade correspondente; próxima declaração gera **outro** lançamento.
5. Editar cota para R$140 no T0: válido (mínimo 60+80). Para R$139: inválido. Para 180/180.00/180.000: sem efeito financeiro e sem trilha de alteração.
6. Correção de confirmado: **apenas percurso conceitual** original → anulação → novo lançamento relacionado; não especifica autorização nem execução.

## 4. Exceções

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

## 5. Separação entre navegação do produto e laboratório QA

O protótipo possui ações de **QA** para alternar ator, carregar fixture, simular falhas, reiniciar estados e restaurar convites. Essas ações não são funcionalidades previstas no Waca de produção, nem prova de autenticação ou autorização. Não devem entrar no mapa de navegação do usuário final.
