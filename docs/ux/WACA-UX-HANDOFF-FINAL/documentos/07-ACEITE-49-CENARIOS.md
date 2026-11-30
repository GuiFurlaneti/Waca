# 07 — Critérios de aceitação reutilizando os 49 cenários

**Fonte verificável:** `../testes/RESULTADOS-R05.1-FINAL.json`, `teste_r05_1_final.py` e `test-run.log`, copiados do UX-R05.1-FINAL. O ChatGPT principal informou reexecução independente **49/49 aprovados**. Durante esta consolidação documental **não houve nova execução da suíte**.

**Interpretação:** a aprovação abaixo é da **demonstração local**. Para o futuro frontend, cada linha torna-se um **critério de aceitação a reexecutar e adaptar à integração real**, não um resultado já aprovado do React. Casos de segurança/autorização de API, autenticação e dispositivos precisam de testes adicionais, não presentes nessa suíte.

## Resumo da evidência histórica

- 21 cenários base R05 **reconstruídos do roteiro anterior** na suíte R05.1.
- 23 verificações adicionais R05.1 de precisão, convites, histórico, sessão e responsividade.
- 5 verificações R05.1-FINAL de edição de cota sem diferença real.
- Resultado da última suíte entregue: **49 aprovados, 0 falhas**; ambiente Chromium headless/Playwright com HTML em memória.

## Lista integral de critérios herdados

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

## Recomendações para transformar os testes em aceitação futura

### 1. Testes de UI em navegador

Reexecutar as jornadas com viewport 360, 390, 430, 820 e 1280 px; medir `scrollWidth` versus `clientWidth`; exercitar navegação por teclado, foco visível, teclado virtual real (posteriormente) e estado com formulário preenchido quando há rede/concorrência.

### 2. Testes de regras com integração autorizada

Validar a precisão monetária no backend C# e não apenas no campo; convite somente ativa após verificação e aceite com estado ainda válido; operações idempotentes e atômicas; valores de cotas e de arrecadado calculados por fonte autoritativa; no-op não gera histórico; cada declaração cria lançamento distinto; a rejeição nunca apaga o lançamento anterior.

### 3. Testes de segurança e privacidade (**novos, não cobertos pelos 49**)

Verificar controle de acesso real por papel/vínculo, consultas diretas, arquivos e URLs de comprovantes, filtros de busca, histórico, notificações e mensagens de erro. O painel QA permite alternar papéis deliberadamente e não é modelo de autenticação de produção.

### 4. Testes de dispositivo e acessibilidade (**novos, não cobertos pelos 49**)

Testar zoom 200% e 400%, leitores de tela (VoiceOver/TalkBack), teclados físicos e virtuais, Safari/WebKit, Android/iOS físicos, safe areas e orientação. Rever texto pequeno e CTA fixo em telas com histórico longo.

### 5. Evidências originais disponíveis

As capturas ficam em `../evidencias/`. Exemplos: `08-dois-lancamentos-bruno.png`, `09-dois-lancamentos-davi.png`, `10-sessao-expirada-bloqueio.png`, `no-op-cota-180-equivalente.png`, `11-responsivo-390.png`, `11-responsivo-1280.png`.

**Gate:** somente após repetir e ampliar esses critérios para o frontend/autorização real, e após permissão expressa para implementar, deve-se falar em aceite de produção.
