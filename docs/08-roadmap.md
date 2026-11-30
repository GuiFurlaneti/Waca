# 08 — Roadmap técnico

> Nenhuma etapa tem prazo ou estimativa: elas dependem de investigação e de decisões ainda abertas.
> O processo usado até aqui deve continuar: **uma missão por etapa → PR → CI → auditoria independente → merge por merge commit**. Nada é implementado sem autorização expressa do proprietário.

## Ponto exato de continuação (30/11/2026)

1. **PR #15 (MVP-04C2, logout)** está aberto, com CI aprovada (611/611) e aguardando a auditoria independente e a autorização de merge.
2. Depois do merge do #15, a próxima etapa de código é o **MVP-05 (API autenticada de vaquinhas)**. Antes de começar, confira se o #15 foi integrado, se há PRs novos e se a `main` mudou.
3. Este PR de documentação (WACA-HANDOFF-01) é independente do código e não bloqueia o #15.

## Etapas

### 1. Concluir o MVP-04C2: logout e revogação
- **Estado:** IMPLEMENTADO MAS AINDA NÃO VALIDADO (PR #15; CI 611/611; sem merge).
- **Dependências:** auditoria independente; autorização de merge.
- **Aceite:** merge por merge commit; CI de `push` na `main` com 611/611; `main` local sincronizada por *fast-forward*.
- **Riscos:** logout sem limite próprio; a linha de um login concorrente fica sem `revogada_em` (não autentica); 400 em vez de 401 com token antigo.

### 2. MVP-05: API autenticada de vaquinhas
- **Estado:** DECIDIDO MAS NÃO IMPLEMENTADO. Os casos de uso `CriarVaquinha` e `ListarMinhasVaquinhas` e a persistência existem e estão testados, mas não estão ligados à API.
- **Dependências:** etapa 1. Decisões de: formato JSON; tradução das exceções da Application para HTTP; paginação e ordenação; idempotência da criação; limite do nome; relação entre `vaquinhas.organizador_id` e a conta (sem FK hoje, contextos separados); uso do `WacaDbContext` na mesma connection string.
- **Aceite:**
  - endpoints autenticados, com CSRF nos POST;
  - `IAtorAtual` como única fonte de identidade;
  - isolamento por organizador comprovado por testes HTTP com PostgreSQL;
  - nenhum dado financeiro na listagem;
  - DEC-018 preservada;
  - nenhum endpoint anônimo novo (o teste existente de lista anônima continua passando);
  - CI completa aprovada.
- **Riscos:** registrar os dois `DbContext` na API sem misturar históricos de migration; transações que cruzam os dois contextos (evitar até haver decisão).

### 3. MVP-06: primeiro frontend React
- **Estado:** PROTOTIPADO (HTML R05.1-FINAL). Nenhum código.
- **Dependências:** etapa 2. Os gates do UX (`docs/ux/WACA-UX-HANDOFF-FINAL/documentos/08-PENDENCIAS-E-GATES.md`): homologar os tokens, decidir F-01/F-02 e a hospedagem na **mesma origem** (cookies `SameSite=Strict`, sem CORS) e definir os contratos (F-14).
- **Aceite:** cenários aplicáveis dos 49 reexecutados contra a API real; responsividade de 360 a 1280 px; acessibilidade básica; nenhum dado de terceiros no cliente; marca usando a imagem aprovada (sem SVG improvisado).
- **Riscos:** confundir protótipo com especificação de rotas; copiar o painel QA; usar tokens não homologados como definitivos.

### 4. Convites (DEC-019)
- **Estado:** DECIDIDO MAS NÃO IMPLEMENTADO.
- **Dependências:** etapas 2 e 3 (ao menos o contrato); provedor de e-mail real (para produção); decisões F-03 (parâmetros do código de convite) e F-04 (expiração, revogação e reemissão). Avaliar o reaproveitamento do motor de desafios (`FinalidadeDesafio`), o que exige uma nova finalidade e uma migration.
- **Aceite:** o convite exige nome, e-mail e cota positiva; não conta no combinado; ativação só com código + aceite + confirmação; convite revogado ou expirado entre a verificação e o aceite não ativa (cenários 33 e 34); o participante não precisa de senha.
- **Riscos:** concorrência entre revogação e aceite; enumeração de convites; privacidade da prévia.

### 5. Participações e cotas persistidas
- **Estado:** domínio IMPLEMENTADO E TESTADO (`Participacao`, alteração de cota, reconstituição); persistência DECIDIDO MAS NÃO IMPLEMENTADO.
- **Dependências:** etapa 4; controle de concorrência (token de versão, conforme os PRs #5 a #7); limite de valor de negócio no banco (indefinido).
- **Aceite:** cota positiva; no-op de mesmo valor sem histórico; redução abaixo do comprometido recusada; histórico imutável; reconstituição validada na leitura; total combinado = soma das participações ativas (D-07).
- **Riscos:** atualizações concorrentes sobre a mesma participação; arredondamento no transporte JSON.

### 6. Declaração e confirmação de pagamentos
- **Estado:** domínio IMPLEMENTADO E TESTADO; persistência e HTTP DECIDIDO MAS NÃO IMPLEMENTADO. Comprovantes: PENDENTE DE DECISÃO (F-09).
- **Dependências:** etapa 5; autorização (somente o organizador confirma ou recusa); D-06 (contribuição do organizador).
- **Aceite:** declaração nasce em análise; Confirmado + Pendente ≤ Cota; a recusa exige motivo e preserva o registro; o arrecadado conta só os confirmados; os cenários 05 a 09 e 36 e 37 são reproduzidos com dados reais.
- **Riscos:** dupla confirmação concorrente; vazamento de motivo ou comprovante de terceiros (DEC-018).

### 7. Despesas e saldo
- **Estado:** fora do MVP (D-08). As classes `Gasto` e `Vaquinha` em `Waca.Domain/Entidades` são legado, não especificação.
- **Dependências:** nova decisão de produto.

### 8. Histórico, correções e decisões pendentes
- **Estado:** PENDENTE DE DECISÃO: DEC-017 (encerramento), F-07 (anulação ou correção de confirmados), F-08 (autoria e retenção), D-06, F-11 (meta) e Q-01 a Q-08.
- **Aceite:** só depois das decisões. Valores confirmados nunca desaparecem.

### 9. Preparação de produção
- **Estado:** PENDENTE DE DECISÃO.
- **Itens:**
  - provedor de e-mail (sem ele a API **não inicia** fora de Development);
  - hospedagem e proxy reverso (`Waca:Proxy`);
  - certificado do Data Protection;
  - `AllowedHosts`;
  - rate limiting distribuído;
  - agendamento da `LimpezaDeDesafios`;
  - observabilidade;
  - backups;
  - aplicação controlada das migrations;
  - remoção ou migração das entidades legadas;
  - NTP;
  - revisão de LGPD e retenção.
- **Risco:** relaxar `ValidarInicializacao` para "fazer funcionar" sem os requisitos. **Não faça isso.**
