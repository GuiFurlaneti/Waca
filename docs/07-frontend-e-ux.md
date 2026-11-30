# 07 — Frontend e UX

> **Não existe código de frontend (React ou outro) no repositório.** Tudo o que este documento descreve sobre telas está **PROTOTIPADO** num HTML de demonstração com dados fictícios. O protótipo **não** comprova implementação, segurança, autenticação ou persistência.

## Onde está o material

O pacote oficial **WACA-UX-HANDOFF-FINAL** (consolidado em 24/11/2026) foi copiado **sem alterações** para [`docs/ux/WACA-UX-HANDOFF-FINAL/`](ux/WACA-UX-HANDOFF-FINAL/).

- A integridade é conferível pelo `MANIFESTO-SHA256.txt`: 32 de 32 arquivos conferidos na cópia.
- O `docs/ux/.gitattributes` impede a conversão de fim de linha, para que os hashes continuem válidos.

| Material | Caminho | SHA-256 |
|---|---|---|
| Documento mestre | `docs/ux/WACA-UX-HANDOFF-FINAL/WACA-UX-HANDOFF-FINAL.md` | `401e9eca…e659` |
| Protótipo HTML R05.1-FINAL | `docs/ux/WACA-UX-HANDOFF-FINAL/prototipo/Prototipo-Waca-R05.1-FINAL.html` | `462b317a93c5f6253fcbbec4d1a5caf05c5cf6b80afeb5c009a6d50f2af87cc3` |
| Referência visual original (marca) | `docs/ux/WACA-UX-HANDOFF-FINAL/referencia/WACA-REFERENCIA-VISUAL-APROVADA.png` | `66d6ea95f45b0c063e28c9eb4667303024f2c91449993f664d1be3e1b8dd3f23` |
| Mapa de navegação | `documentos/MAPA-NAVEGACAO.png` e `.dot`; texto em `documentos/04-MAPA-DE-NAVEGACAO.md` | ver manifesto |
| Inventário de telas e componentes | `documentos/03-INVENTARIO-TELAS-COMPONENTES.md` | ver manifesto |
| Design system (tokens **candidatos**) | `documentos/02-DESIGN-SYSTEM-E-REFERENCIA.md` | ver manifesto |
| Matriz de comportamentos | `documentos/05-MATRIZ-COMPORTAMENTOS.md` | ver manifesto |
| Dados x integração futura | `documentos/06-DADOS-INTEGRACAO-FUTURA.md` | ver manifesto |
| 49 cenários | `documentos/07-ACEITE-49-CENARIOS.md`; `testes/teste_r05_1_final.py`, `RESULTADOS-R05.1-FINAL.json`, `test-run.log` | ver manifesto |
| Pendências e gates | `documentos/08-PENDENCIAS-E-GATES.md` | ver manifesto |
| Evidências (capturas) | `evidencias/*.png` | ver manifesto |
| Origem da DEC-018 e da DEC-019 | `docs/ux/historico/WACA-UX-RULES-01-R03.md` | `934f56cc…fa24` |

Para ver o protótipo, abra o HTML localmente num navegador. Ele é autocontido e não carrega recursos externos. O painel QA e a troca de papéis são **ferramentas de auditoria**, não funções do produto.

## Status por tema

| Tema | Status |
|---|---|
| Direção estética (vaca original em grafite, branco, cinza, verde pastel, baixa densidade) | Aprovada como referência; **PROTOTIPADO** |
| Marca | Só existe a imagem **raster** aprovada. **SVG-mestre inexistente** (F-12). Não redesenhe a vaca |
| Tokens de cor, tipografia e medidas | **Candidatos**, observados no HTML; não homologados para produção |
| Telas do organizador (12 páginas no protótipo) e do convidado/participante (13 páginas) | **PROTOTIPADO** |
| Regras DEC-018 e DEC-019 nas telas | **PROTOTIPADO**; no backend: **DECIDIDO MAS NÃO IMPLEMENTADO** |
| 49 cenários | Aprovados **no protótipo** (Chromium headless + Playwright, HTML em memória); **não foram reexecutados** nesta documentação |
| Frontend React | Não iniciado |

## Inventário resumido

Os identificadores abaixo são **páginas internas do HTML**, não rotas aprovadas.

- **Organizador:** `welcome`, `org-home`, `org-create`, `org-fund`, `org-invite`, `org-people`, `org-quota`, `org-queue`, `org-review`, `org-reject`, `org-history`, `org-correction` (este último é apenas conceitual).
- **Convidado/participante:** `p-invite`, `p-code`, `p-accept`, `p-status`, `p-activation`, `p-home`, `p-people`, `p-contribution`, `p-pay`, `p-sent`, `p-history`, `p-reentry`, `p-expired`.
- **Componentes conceituais:**
  - estrutura: `AppShell`, `PrimaryAction`, `SecondaryAction`, `FormField`, `MoneyField`;
  - listas: `ListRow`, `ParticipantRow` (somente nome) e `ParticipantAdminRow` (somente organizador);
  - convites e valores: `InviteCard`, `InviteStatus`, `MoneySummary`, `MyContribution`;
  - pagamentos: `PaymentForm`, `PaymentReview` (somente organizador), `HistoryRow`, `ReceiptAttachment`;
  - estados: `EmptyState`, `ErrorState`, `LoadingState`, `UncertainState`, `StatusTag`.

**Regra de reutilização segura:** compartilhar a aparência de um componente não significa compartilhar os dados. **Nunca** envie dados de terceiros ao cliente para escondê-los por CSS.

## Responsividade e acessibilidade (requisitos herdados)

- Referência principal: 390 px. Testado no protótipo em 360, 390, 430, 820 e 1280 px, sem rolagem horizontal.
- Foco visível (contorno de 3 px), erro junto ao campo com o valor preservado, status por **ícone e texto** (nunca só cor), alvos de toque ≥ 44×44 px (candidato) e CTA fixo respeitando a *safe area*.
- Contraste do texto secundário corrigido para `#535E58` (≈ 5,96:1 sobre `#EFF1F1`). Revalide em todos os estados reais.
- **Não testado:** iOS/Safari, Android físico, teclado virtual real, leitores de tela, zoom de 200 a 400% e movimento reduzido (F-13).

## Os 49 cenários

A lista integral está em `docs/ux/WACA-UX-HANDOFF-FINAL/documentos/07-ACEITE-49-CENARIOS.md`. Grupos:

| Faixa | Conteúdo |
|---|---|
| 01–21 (R05) | Marca, criação, convite DEC-019, privacidade DEC-018, declaração e confirmação, cota 139/140, pagamento 41/40, rejeição motivada, arrecadado só com confirmação, sessão expirada, erro de rede, resultado incerto, concorrência, convite inválido, correção conceitual, responsividade em 5 larguras, foco em viewport curto |
| 22–44 (R05.1) | Precisão monetária (frações de centavo recusadas, zeros extras aceitos), convite revogado durante ou depois da verificação, convite ativo não reabre, lançamentos independentes depois de recusa, proteção de sessão expirada, regressão DEC-018 e responsividade |
| 45–49 (R05.1-FINAL) | No-op de cota equivalente (180 / 180.00 / 180.000), sem histórico novo, sem relaxar a validação de frações |

Para o futuro frontend, cada cenário é um **critério de aceite a reexecutar contra a integração real**. Segurança, autorização de API e dispositivos exigem testes **novos**, que esta suíte não cobre.

## Contrato para o futuro frontend

### O que já existe e pode ser consumido (`main`)
- Login por código: `GET /api/autenticacao/antiforgery`, `POST /codigo`, `POST /confirmar` e `GET /eu`, descritos no doc 05.
- Protocolo CSRF: leia o cookie `XSRF-TOKEN` e envie o valor no cabeçalho `X-XSRF-TOKEN` em todo POST, PUT, PATCH e DELETE. Releia o token depois do login (ele muda) e depois do logout (é apagado; chame `/antiforgery` de novo).
- Sessão por cookie `HttpOnly`. O JavaScript **não** acessa a sessão; use `GET /eu` para saber quem está autenticado.
- Logout (`POST /sair` e `/sair-todos`): **somente no PR #15**.

### Restrições técnicas atuais que o frontend precisa respeitar
- Os cookies são `SameSite=Strict` e `__Host-` (HTTPS, sem `Domain`). **Não há CORS configurado.** Na prática, o frontend precisa ser servido na **mesma origem** da API (ou atrás do mesmo host por proxy reverso). Essa escolha de hospedagem é **PENDENTE DE DECISÃO**.
- `AllowedHosts` está restrito a `localhost`.
- Erros relevantes:
  - `400 codigo_invalido_ou_expirado` (genérico de propósito);
  - `400 email_invalido`;
  - `400 requisicao_invalida` (CSRF);
  - `401`, `429` e `500`.

### O que ainda precisa ser definido (F-14, MVP-05 em diante)
- Endpoints de vaquinhas, convites, participações, pagamentos e histórico; formatos JSON; paginação; idempotência; tradução das exceções da Application para HTTP.
- Representação monetária no JSON. O domínio exige centavos exatos; o formato de transporte não foi decidido.
- As respostas devem aplicar a DEC-018 **no servidor**: o participante nunca recebe cota, estado, comprovante, motivo ou histórico de terceiros.

## Artefatos ausentes ou não homologados

| Artefato | Situação | O que falta |
|---|---|---|
| SVG-mestre da marca | **Não existe** (F-12) | Desenho fiel à imagem aprovada, em missão própria. Existe um `waca-logo.svg` num projeto de portfólio do proprietário, fora deste repositório, sem homologação nem origem documentada. **Não foi adotado** |
| Tokens homologados (HEX, medidas, tipografia) | Só candidatos | Homologação de design |
| Contratos frontend/API | Não definidos | Especificação técnica (F-14) |
| Testes em dispositivos reais e acessibilidade assistiva | Não executados | QA futuro (F-13) |
| Devolutiva oficial que aprovou a R05.1-FINAL (reexecução 49/49) | Não versionada | Só existe a declaração dentro do pacote; peça o registro ao proprietário se precisar de prova independente |
| Documentos intermediários de UX (R02, R03, R04, R04.1, R05, R05.1; DS-01-R01/R04; HANDOFF-01-R00/R03/R04; IA-01; WIREFRAMES; UX-REVIEW-01-R02) | Disponíveis nos arquivos locais do proprietário; **não incluídos** (superados pela R05.1-FINAL, conforme a política de prevalência) | Incluir só se o proprietário pedir |
| Texto das questões Q-01 a Q-08 (DESIGN-R02) e texto original de D-06, D-07, D-08 e D-14 | Não versionados | Pedir ao proprietário |
