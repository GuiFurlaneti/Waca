# 07 — Frontend, UX e marca

> **Não existe código de frontend (React ou outro) no repositório.** O que este documento descreve sobre telas é **PROTOTIPADO**: um HTML de demonstração com dados fictícios e imagens conceituais. Nada disso comprova implementação, segurança, autenticação ou persistência.

## Duas fontes, com papéis diferentes

| Pasta | O que é | Quando usar |
|---|---|---|
| [`docs/ux/WACA-UX-HANDOFF-FINAL/`](ux/WACA-UX-HANDOFF-FINAL/) | Pacote **histórico** de UX (24/11/2026): protótipo HTML R05.1-FINAL, imagem raster original da marca, design system candidato, inventário, navegação, 49 cenários. **Preservado sem alterações** | Comportamento, fluxos, estados, privacidade e critérios de aceite |
| [`docs/brand/`](brand/LEIA-ME.md) | Pacote de marca **R03** (30/11/2026): **SVGs vetoriais monocromáticos** da logo e do símbolo, ícones de app e imagens conceituais de apresentação | Fonte **atual** dos vetores da marca para o frontend |

O pacote histórico afirma que "não existe SVG-mestre". Isso era verdade em 24/11/2026. A marca original raster continua preservada em `docs/ux/WACA-UX-HANDOFF-FINAL/referencia/WACA-REFERENCIA-VISUAL-APROVADA.png`. A vetorização foi feita depois: os SVGs estão em `docs/brand/R03/02-LOGO-VETORIAL/`.

## Pacote histórico de UX

A integridade é conferível pelo `MANIFESTO-SHA256.txt` (32 de 32 arquivos). O `docs/ux/.gitattributes` impede a conversão de fim de linha.

| Material | Caminho | SHA-256 |
|---|---|---|
| Documento mestre | `docs/ux/WACA-UX-HANDOFF-FINAL/WACA-UX-HANDOFF-FINAL.md` | `401e9eca…e659` |
| Protótipo HTML R05.1-FINAL | `…/prototipo/Prototipo-Waca-R05.1-FINAL.html` | `462b317a93c5f6253fcbbec4d1a5caf05c5cf6b80afeb5c009a6d50f2af87cc3` |
| Referência visual original (raster) | `…/referencia/WACA-REFERENCIA-VISUAL-APROVADA.png` | `66d6ea95f45b0c063e28c9eb4667303024f2c91449993f664d1be3e1b8dd3f23` |
| Mapa de navegação | `…/documentos/MAPA-NAVEGACAO.png` e `.dot`; texto em `04-MAPA-DE-NAVEGACAO.md` | ver manifesto |
| Inventário de telas e componentes | `…/documentos/03-INVENTARIO-TELAS-COMPONENTES.md` | ver manifesto |
| Design system (tokens **candidatos**) | `…/documentos/02-DESIGN-SYSTEM-E-REFERENCIA.md` | ver manifesto |
| Matriz de comportamentos | `…/documentos/05-MATRIZ-COMPORTAMENTOS.md` | ver manifesto |
| Dados x integração futura | `…/documentos/06-DADOS-INTEGRACAO-FUTURA.md` | ver manifesto |
| 49 cenários | `…/documentos/07-ACEITE-49-CENARIOS.md`; `…/testes/` | ver manifesto |
| Pendências e gates | `…/documentos/08-PENDENCIAS-E-GATES.md` | ver manifesto |
| Origem da DEC-018 e da DEC-019 | `docs/ux/historico/WACA-UX-RULES-01-R03.md` | `934f56cc…fa24` |

**Como ver o protótipo:** abra `docs/ux/WACA-UX-HANDOFF-FINAL/prototipo/Prototipo-Waca-R05.1-FINAL.html` localmente num navegador. O arquivo é autocontido e não carrega recursos externos. O painel QA e a troca de papéis são **ferramentas de auditoria**, não funções do produto.

## Marca vetorial (R03)

Detalhes, hashes e instruções completas em [`docs/brand/LEIA-ME.md`](brand/LEIA-ME.md). Resumo:
- A geometria R01 foi aprovada e a marca passou a ser **monocromática** (preto puro ou branco puro).
- **Mestres ativos:** `WACA-LOGO-MASTER-MONOCROMATICA-PRETA.svg` e `WACA-LOGO-MASTER-MONOCROMATICA-BRANCA.svg`. Há também as versões horizontal, vertical, símbolo e wordmark em preto e branco, e ícones de app de 1024 px.
- **Referências históricas ausentes:** `WACA-LOGO-MASTER-APROVADA.svg` (`c718e9c5…`) e `WACA-SIMBOLO-MASTER-APROVADO.svg` (`c60db789…`) **não foram recuperados**. Os hashes ficam registrados só como proveniência, e a ausência deles não impede o uso dos mestres ativos.
- **Contraste vigente:** logo **preta** em fundo branco, muito claro **ou verde pastel** (13,8:1). Logo **branca** só em preto ou grafite escuro (a branca sobre o verde pastel dá ≈ 1,5:1). Isso substitui, por legibilidade, a recomendação contrária do guia R03.
- A paleta da interface e as regras de aplicação continuam candidatas até a homologação.

## Imagens conceituais R03

`docs/brand/R03/01-IMAGENS-DO-PRODUTO/` contém cinco composições estáticas, **demonstrativas**, geradas e compostas digitalmente a partir do protótipo. Elas **não** são capturas de um frontend e **não** provam que alguma funcionalidade existe. A matriz completa (finalidade, aprovação, problemas, uso autorizado) está em [`docs/brand/LEIA-ME.md`](brand/LEIA-ME.md#imagens-conceituais-matriz-de-status). Resumo:
- `waca-02` a `waca-05`: referências conceituais sem ressalva conhecida, com dados fictícios e respeitando a DEC-018;
- `waca-06-capa-portfolio.png`: **referência conceitual com ressalva visual, não homologada para publicação** (artefatos perto do letreiro);
- `waca-01-minhas-vaquinhas.png`: **fora do repositório**, porque usa um nome real; será substituída por uma versão com dados fictícios.

## Status por tema

| Tema | Status |
|---|---|
| Direção estética (vaca original, branco, cinza, verde pastel, baixa densidade) | Aprovada como referência; **PROTOTIPADO** |
| Marca | Raster original preservado; **mestres monocromáticos R03 ativos**; antigos mestres R01 registrados só como proveniência |
| Tokens de cor, tipografia e medidas | **Candidatos**, não homologados |
| Telas do organizador (12 páginas no protótipo) e do convidado/participante (13) | **PROTOTIPADO** |
| DEC-018 e DEC-019 nas telas | **PROTOTIPADO**; no backend: **DECIDIDO MAS NÃO IMPLEMENTADO** |
| 49 cenários | Aprovados **somente no protótipo** (Chromium headless + Playwright, HTML em memória). **Não foram reexecutados** nesta documentação |
| Frontend React | **Não iniciado** |

## Inventário resumido

Os identificadores abaixo são **páginas internas do HTML**, não rotas aprovadas.

- **Organizador:** `welcome`, `org-home`, `org-create`, `org-fund`, `org-invite`, `org-people`, `org-quota`, `org-queue`, `org-review`, `org-reject`, `org-history`, `org-correction` (este último é apenas conceitual).
- **Convidado/participante:** `p-invite`, `p-code`, `p-accept`, `p-status`, `p-activation`, `p-home`, `p-people`, `p-contribution`, `p-pay`, `p-sent`, `p-history`, `p-reentry`, `p-expired`.
- **Componentes conceituais:**
  - estrutura e entrada: `AppShell`, `PrimaryAction`, `SecondaryAction`, `FormField`, `MoneyField`;
  - listas: `ListRow`, `ParticipantRow` (só nome), `ParticipantAdminRow` (só para o organizador);
  - convites e valores: `InviteCard`, `InviteStatus`, `MoneySummary`, `MyContribution`;
  - pagamentos: `PaymentForm`, `PaymentReview` (só para o organizador), `HistoryRow`, `ReceiptAttachment`;
  - estados: `EmptyState`, `ErrorState`, `LoadingState`, `UncertainState`, `StatusTag`.

**Regra de reutilização segura:** compartilhar a aparência de um componente não significa compartilhar os dados. **Nunca** envie dados de terceiros ao cliente para escondê-los por CSS.

## Responsividade e acessibilidade (requisitos herdados)

- Referência principal: 390 px. O protótipo foi testado em 360, 390, 430, 820 e 1280 px, sem rolagem horizontal.
- Requisitos: foco visível (contorno de 3 px); erro junto ao campo, com o valor preservado; status por **ícone e texto**, nunca só por cor; alvos de toque ≥ 44×44 px (valor candidato); CTA fixo respeitando a *safe area*.
- O contraste do texto secundário foi corrigido para `#535E58` (≈ 5,96:1 sobre `#EFF1F1`). Revalide em todos os estados reais.
- **Não testado:** iOS/Safari, Android físico, teclado virtual real, leitores de tela, zoom de 200 a 400% e movimento reduzido (F-13).

## Os 49 cenários

A lista integral está em `docs/ux/WACA-UX-HANDOFF-FINAL/documentos/07-ACEITE-49-CENARIOS.md`.

| Faixa | Conteúdo |
|---|---|
| 01–21 (R05) | Marca, criação, convite DEC-019, privacidade DEC-018, declaração e confirmação, cota 139/140, pagamento 41/40, rejeição motivada, arrecadado só com confirmação, sessão expirada, erro de rede, resultado incerto, concorrência, convite inválido, correção conceitual, responsividade em 5 larguras, foco em viewport curto |
| 22–44 (R05.1) | Precisão monetária (frações de centavo recusadas, zeros extras aceitos), convite revogado durante ou depois da verificação, convite ativo não reabre, lançamentos independentes depois de recusa, proteção da sessão expirada, regressão DEC-018 e responsividade |
| 45–49 (R05.1-FINAL) | No-op de cota equivalente (180 / 180.00 / 180.000), sem histórico novo, sem relaxar a validação de frações |

Os 49 testes validaram **somente o protótipo HTML**. As futuras telas precisam ser testadas de novo contra a **API real**. Segurança, autorização de API e dispositivos exigem testes **novos**, que essa suíte não cobre.

## Contrato para o futuro frontend

### O que já existe na API (`main`)
- **Login por código:** `GET /api/autenticacao/antiforgery`, `POST /codigo`, `POST /confirmar` e `GET /eu`.
- **Logout:** `POST /sair` (só a sessão atual) e `POST /sair-todos` (todas as sessões da conta).
- Os detalhes estão em [`05-autenticacao-e-seguranca.md`](05-autenticacao-e-seguranca.md).
- **Protocolo CSRF:**
  - leia o cookie `XSRF-TOKEN` e envie o valor no cabeçalho `X-XSRF-TOKEN` em todo POST, PUT, PATCH e DELETE;
  - releia o token depois do login, porque ele muda;
  - depois do logout o token é apagado: chame `/antiforgery` de novo antes de outro login.
- **Sessão:** cookie `HttpOnly`. O JavaScript **não** acessa a sessão; use `GET /eu` para saber quem está autenticado.

### Restrições técnicas atuais
- Os cookies são `SameSite=Strict` e `__Host-` (HTTPS, sem `Domain`), e **não há CORS configurado**.
  - Na prática, o frontend precisa ser servido na **mesma origem** da API, ou atrás do mesmo host por meio de proxy reverso.
  - Essa escolha de hospedagem é **PENDENTE DE DECISÃO**.
- `AllowedHosts` está restrito a `localhost`.
- Erros relevantes:
  - `400 codigo_invalido_ou_expirado` (genérico de propósito);
  - `400 email_invalido`;
  - `400 requisicao_invalida` (CSRF);
  - `401`, `429` e `500`.

### O que ainda precisa ser definido (F-14, MVP-05 em diante)
- Endpoints de vaquinhas, convites, participações, pagamentos e histórico: formatos JSON, paginação, idempotência e tradução das exceções da Application para HTTP.
- Representação monetária no JSON: o domínio exige centavos exatos, mas o formato de transporte não foi decidido.
- As respostas devem aplicar a DEC-018 **no servidor**: o participante nunca recebe cota, estado, comprovante, motivo ou histórico de terceiros.

## Artefatos ausentes ou não homologados

| Artefato | Situação | O que falta |
|---|---|---|
| Antigos mestres `WACA-LOGO-MASTER-APROVADA.svg` e `WACA-SIMBOLO-MASTER-APROVADO.svg` | Não recuperados; hashes registrados só como proveniência | Nada bloqueante: os mestres monocromáticos são os ativos |
| `waca-01-minhas-vaquinhas.png` (R03) | Fora do repositório (nome real) | Versão com dados fictícios, em missão própria |
| `waca-06-capa-portfolio.png` (R03) | Ressalva visual; não homologada para publicação | Correção visual, em missão própria |
| Tokens homologados (HEX, medidas, tipografia) | Só candidatos | Homologação de design |
| Contratos frontend/API | Não definidos | Especificação técnica (F-14) |
| Testes em dispositivos reais e com acessibilidade assistiva | Não executados | QA futuro (F-13) |
| Devolutiva oficial que aprovou a R05.1-FINAL (reexecução 49/49) | Não versionada | Pedir o registro ao proprietário, se for preciso uma prova independente |
| Documentos intermediários de UX (R02, R03, R04, R04.1, R05, R05.1; DS-01; HANDOFF-01; IA-01; WIREFRAMES; UX-REVIEW-01) | Nos arquivos locais do proprietário; **não incluídos** (superados pela R05.1-FINAL) | Incluir só se o proprietário pedir |
| Texto de Q-01 a Q-08 e texto original de D-06, D-07, D-08 e D-14 | Não versionados | Ver o doc 02, seção "Documentos históricos cujo texto original está ausente" |
