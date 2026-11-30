# 08 — Roadmap técnico

> Retrato de 30/11/2026, `main` em `7b76178`. Nenhuma etapa tem prazo ou estimativa: elas dependem de investigação e de decisões ainda abertas.
> O processo usado até aqui deve continuar: **uma missão por etapa → PR → CI → auditoria independente → merge por merge commit**. Nada é implementado sem autorização expressa do proprietário.

## Marcos concluídos

| Marco | PR | Merge |
|---|---|---|
| Domínio financeiro (DOMAIN-02 a 04) | #4 a #7 | `fe1e84e` |
| MVP-01 a 03: agregado `Vaquinha`, casos de uso, PostgreSQL | #8 a #10 | `895ca53` |
| MVP-04A/B: identidade e desafios de acesso | #11 a #13 | `dfca5c6` |
| MVP-04C1: login HTTP e sessões | #14 | `5ad09e5` |
| **MVP-04C2: logout e revogação** | **#15** | **`7b76178`** (CI de push 611/611) |

## Ponto exato de continuação

1. O [PR #16](https://github.com/GuiFurlaneti/Waca/pull/16) (esta documentação) aguarda auditoria. Ele não bloqueia código.
2. O **próximo marco de código é o MVP-05**. Antes de começar, confira no GitHub se a `main` mudou e se há PRs novos.

## Próximas etapas

### 1. MVP-05: API autenticada de vaquinhas (**próximo**)
- **Objetivo:** ligar os casos de uso existentes `CriarVaquinha` e `ListarMinhasVaquinhas` à API HTTP, com a identidade autenticada (`IAtorAtual`) e o repositório PostgreSQL existente (`RepositorioVaquinhas`, `WacaDbContext`).
- **Estado:** casos de uso, persistência e testes existem; nada está ligado à API. **DECIDIDO MAS NÃO IMPLEMENTADO.**
- **Decisões técnicas necessárias antes de codificar:**
  - contratos JSON (pedido e resposta, nomes, datas);
  - representação monetária no JSON (não usada pela criação nem pela listagem atuais, mas precisa ser definida para não ser improvisada depois);
  - idempotência da criação (hoje, um reenvio cria outra vaquinha);
  - tradução das exceções da Application para HTTP (`AtorNaoIdentificadoException`, `EntradaInvalidaException`, `FalhaNoRepositorioException`);
  - paginação e ordenação da listagem;
  - limite do nome;
  - configuração dos **dois DbContexts** na API, com connection string e históricos de migration separados, sem transação entre contextos;
  - relação entre `vaquinhas.organizador_id` e a conta (hoje sem chave estrangeira, porque os contextos são separados).
- **Critérios de aceite:**
  1. Endpoints autenticados; POST com CSRF; nenhum endpoint anônimo novo (o teste existente da lista anônima continua passando).
  2. A identidade vem só de `IAtorAtual`. Corpo, query string e cabeçalhos não substituem o ator, com teste no estilo dos já existentes para `/eu` e logout.
  3. Isolamento por organizador comprovado por testes HTTP com PostgreSQL (duas pessoas, cada uma vê só as próprias vaquinhas).
  4. Nenhum dado financeiro na listagem; DEC-018 preservada.
  5. Erros traduzidos de forma consistente e sem vazar detalhes internos; logs sem dados pessoais.
  6. Nenhuma alteração nas regras do domínio nem em D-07, D-08 ou D-14. Migrations, só se a decisão de FK exigir, e com missão própria.
  7. CI completa aprovada; contagens novas registradas.
- **Riscos:** misturar os históricos de migration; transações entre contextos; criação duplicada sem idempotência; contrato JSON improvisado que depois vincule o frontend.

### 2. MVP-06: primeiro frontend React
- **Estado:** **PROTOTIPADO** (HTML R05.1-FINAL e imagens R03). Nenhum código.
- **Dependências:**
  - o MVP-05;
  - os gates do UX (`docs/ux/WACA-UX-HANDOFF-FINAL/documentos/08-PENDENCIAS-E-GATES.md`): homologar tokens e as regras de aplicação da marca (mestres monocromáticos ativos em `docs/brand/LEIA-ME.md`), decidir F-01/F-02 e definir os contratos (F-14);
  - hospedagem na **mesma origem** da API (cookies `SameSite=Strict`, sem CORS).
- **Aceite:**
  - cenários aplicáveis dos 49 reexecutados contra a API real;
  - responsividade de 360 a 1280 px e acessibilidade básica;
  - nenhum dado de terceiros no cliente;
  - marca a partir dos SVGs de `docs/brand/`.
- **Riscos:** confundir protótipo ou imagens conceituais com especificação; copiar o painel QA; adotar tokens candidatos como definitivos.

### 3. Convites (DEC-019)
- **Estado:** **DECIDIDO MAS NÃO IMPLEMENTADO.**
- **Dependências:**
  - etapas 1 e 2, ao menos o contrato;
  - provedor de e-mail real (para produção);
  - F-03 (parâmetros do código de convite) e F-04 (expiração, revogação, reemissão).
  - Avaliar o reaproveitamento do motor de desafios (`FinalidadeDesafio`), que exigiria uma nova finalidade e uma migration.
- **Aceite:**
  - o convite exige nome, e-mail e cota positiva e não conta no combinado;
  - a ativação só acontece com código + aceite + confirmação;
  - um convite revogado ou expirado entre a verificação e o aceite não ativa (cenários 33 e 34);
  - o participante não precisa de senha.
- **Riscos:** concorrência entre revogação e aceite; enumeração de convites; privacidade da prévia.

### 4. Participações e cotas persistidas
- **Estado:** domínio **IMPLEMENTADO E TESTADO** (`Participacao`, alteração de cota, reconstituição); persistência **DECIDIDO MAS NÃO IMPLEMENTADO**.
- **Dependências:** etapa 3; controle de concorrência (token de versão, previsto nos PRs #5 a #7); limite de valor de negócio no banco (indefinido); D-06; DEC-017.
- **Aceite:**
  - cota positiva;
  - o mesmo valor é no-op, sem histórico;
  - redução abaixo do comprometido é recusada;
  - histórico imutável e reconstituição validada;
  - total combinado = soma das ativas (D-07).
- **Riscos:** atualizações concorrentes; arredondamento no transporte.

### 5. Declaração e confirmação de pagamentos
- **Estado:** domínio **IMPLEMENTADO E TESTADO**; persistência e HTTP **DECIDIDO MAS NÃO IMPLEMENTADO**. Comprovantes: **PENDENTE DE DECISÃO** (F-09).
- **Dependências:** etapa 4; autorização (só o organizador confirma ou recusa); D-06.
- **Aceite:**
  - a declaração nasce em análise;
  - Confirmado + Pendente ≤ Cota;
  - a recusa exige motivo e preserva o registro;
  - o arrecadado conta só os confirmados;
  - os cenários 05 a 09, 36 e 37 são reproduzidos com dados reais.
- **Riscos:** dupla confirmação concorrente; vazamento de motivo ou comprovante de terceiros (DEC-018).

### 6. Histórico, correções e decisões pendentes
- **Estado:** **PENDENTE DE DECISÃO**: DEC-017 (encerramento), F-07 (anulação ou correção de confirmados), F-08 (autoria e retenção), D-06 e Q-01 a Q-08.
- **Aceite:** só depois das decisões. Valores confirmados nunca desaparecem.

### 7. Recursos fora do primeiro MVP (só quando autorizados)
- Despesas, saldo e recorrência (D-08). Meta independente: proibida enquanto D-07 estiver vigente (F-11 não a autoriza).
- As classes `Gasto` e `Vaquinha` em `Waca.Domain/Entidades` são legado, não especificação.

### 8. Preparação para produção
- **Estado:** **PENDENTE DE DECISÃO.**
- **Itens:**
  - provedor de e-mail (sem ele a API **não inicia** fora de Development);
  - hospedagem e proxy reverso (`Waca:Proxy`);
  - certificado do Data Protection;
  - `AllowedHosts`;
  - rate limiting distribuído;
  - agendamento da `LimpezaDeDesafios`;
  - observabilidade e backups;
  - aplicação controlada das migrations;
  - remoção ou migração das entidades legadas;
  - NTP;
  - revisão de LGPD e retenção.
- **Risco:** relaxar `ValidarInicializacao` para "fazer funcionar" sem os requisitos. **Não faça isso.**
