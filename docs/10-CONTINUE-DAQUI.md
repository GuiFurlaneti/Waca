# Continue daqui

> **Retrato datado: 30/11/2026. SHA de referência da `main`: `7b76178431cc27b5fb2ac8c6b3cf212fe2e2f3a5`.**
> Antes de qualquer coisa, abra o GitHub e confira se a `main` ainda está nesse commit, se há PRs novos e se a CI mais recente passou. Se algo mudou, este documento pode estar desatualizado. Nesse caso, confie no código e na CI.

## 1. Último commit integrado
- [`7b76178`](https://github.com/GuiFurlaneti/Waca/commit/7b76178431cc27b5fb2ac8c6b3cf212fe2e2f3a5): merge do PR #15 (MVP-04C2, logout e revogação), em 30/11/2026.

## 2. Estado dos PRs
| PR | Situação |
|---|---|
| #1 a #15 | Integrados (histórico em [`01-estado-atual.md`](01-estado-atual.md)) |
| [#16](https://github.com/GuiFurlaneti/Waca/pull/16) | Esta documentação. Aberto, aguardando auditoria; não bloqueia código |

## 3. Última CI da `main`
- Execução [46436207510](https://github.com/GuiFurlaneti/Waca/actions/runs/46436207510) (`push`, commit `7b76178`): **611/611**.
  - Por projeto: Domain 156, Application 48, Infrastructure 343, Api 64.
  - 0 ignorados; build Release com 0 avisos e 0 erros.

## 4. O que existe (backend)
- **Domínio:**
  - `ValorMonetario`, `Participacao`, `Pagamento`, alteração de cota com histórico e reconstituição, só em memória;
  - agregado `Vaquinha` (`Waca.Domain.Vaquinhas`).
- **Application:** `CriarVaquinha` e `ListarMinhasVaquinhas`, com `IAtorAtual` como única fonte de identidade.
- **PostgreSQL:**
  - vaquinhas (`WacaDbContext`, schema `public`);
  - identidade, desafios e sessões (`WacaIdentidadeDbContext`, schema `identidade`).
- **API HTTP** (só autenticação; detalhes em [`05`](05-autenticacao-e-seguranca.md)):
  - `GET /api/autenticacao/antiforgery`: tokens CSRF;
  - `POST /api/autenticacao/codigo`: solicita o código por e-mail;
  - `POST /api/autenticacao/confirmar`: confirma o código, cria ou reutiliza a conta e abre a sessão;
  - `GET /api/autenticacao/eu`: identidade autenticada;
  - `POST /api/autenticacao/sair`: encerra a sessão atual;
  - `POST /api/autenticacao/sair-todos`: encerra todas as sessões da conta.
- **Segurança:**
  - cookie `__Host-waca-sessao` (HttpOnly, Secure, SameSite=Strict);
  - sessão validada no banco a cada requisição;
  - CSRF global;
  - limite por IP;
  - Data Protection com as chaves no banco.

## 5. O que não existe
- API HTTP de vaquinhas, convites, participações, pagamentos e histórico.
- Frontend (React ou outro). Existem só o protótipo HTML e imagens conceituais.
- Envio real de e-mail. **A API não inicia fora de Development** por isso.
- Persistência de participações e pagamentos, encerramento (DEC-017), despesas.
- Deploy, hospedagem, proxy, observabilidade.

## 6. Pré-requisitos
- .NET SDK 10.0.x.
- Docker local, para os testes de PostgreSQL. Sem ele, 212 testes falham com `DockerUnavailableException`, o que é falta de ambiente, não defeito.
- `dotnet-ef` 10.0.15, em pasta local, só para migrations.

```bash
dotnet restore Waca.slnx
dotnet build Waca.slnx --configuration Release --no-restore
dotnet test Waca.slnx --configuration Release --no-build
```

## 7. Configuração local segura
- Variáveis de ambiente da sessão do terminal (nunca em `appsettings*.json`):
  - `ConnectionStrings__Identidade`: o **seu** PostgreSQL local;
  - `Waca__Desafios__Chave__VersaoAtual=1`;
  - `Waca__Desafios__Chave__Chaves__1`: Base64 de 32 bytes aleatórios gerados por você.
- Não há segredos no repositório. Não versione chaves, connection strings nem o diretório de `.eml`.
- Banco local e migrations: [`04-banco-de-dados.md`](04-banco-de-dados.md). Nada é aplicado automaticamente.

## 8. Testar o login em Development
Roteiro completo em [`06-ambiente-e-testes.md`](06-ambiente-e-testes.md#teste-manual-do-login-com-arquivos-eml-development). Resumo: API no perfil `https` → `GET /antiforgery` → `POST /codigo` → ler o código no `.eml` em `%LOCALAPPDATA%/Waca/emails-desenvolvimento` → `POST /confirmar` → `GET /eu` → `POST /sair`.

> Esse roteiro **ainda não foi executado manualmente** com banco real. O fluxo é coberto pelos testes automatizados (CI). Valide e corrija o roteiro na primeira execução.

## 9. Ver o protótipo
Abra `docs/ux/WACA-UX-HANDOFF-FINAL/prototipo/Prototipo-Waca-R05.1-FINAL.html` num navegador. Ele é autocontido e usa dados fictícios. O painel QA é ferramenta de auditoria, não funcionalidade. Guia em [`07-frontend-e-ux.md`](07-frontend-e-ux.md).

## 10. Marca vetorial
- [`docs/brand/LEIA-ME.md`](brand/LEIA-ME.md): os **mestres ativos** são `WACA-LOGO-MASTER-MONOCROMATICA-PRETA.svg` e `-BRANCA.svg`, além do símbolo, de variantes e de ícones de app.
- **Contraste:** logo **preta** em fundo branco, claro ou verde pastel; **branca** só em preto ou grafite escuro.
- Os antigos mestres R01 (`WACA-LOGO-MASTER-APROVADA.svg`, `WACA-SIMBOLO-MASTER-APROVADO.svg`) não foram recuperados e ficam registrados só como proveniência.
- As imagens R03 são conceituais. A capa `waca-06` **não** está homologada para publicação, e a `waca-01` está fora do repositório.

## 11. O que não pode mudar sem autorização do proprietário
- **DEC-018:** privacidade por participante.
- **DEC-019:** convite individual com nome, e-mail, cota positiva, código, aceite e ativação.
- **D-07:** sem meta independente. F-11 não autoriza criar meta.
- **D-08:** sem despesas nem recorrência no primeiro MVP.
- **D-14:** um único organizador.
- Regras financeiras do domínio, por exemplo Confirmado + Pendente ≤ Cota e no-op de cota. Detalhes em [`02`](02-produto-e-decisoes.md).
- O processo: PR + CI + auditoria + merge por merge commit, sem *force push*, *rebase* nem auto-merge.

## 12. Pendências
- **Produto:**
  - DEC-017 e D-06;
  - F-01 a F-14 (UX);
  - texto de Q-01 a Q-08;
  - limite e renomeação do nome da vaquinha;
  - homologação da paleta e das regras da marca; correção da capa `waca-06`; versão fictícia da `waca-01`.
- **Técnicas:**
  - contratos JSON e representação monetária;
  - idempotência;
  - erros HTTP;
  - dois DbContexts na API;
  - provedor de e-mail e hospedagem;
  - rate limiting distribuído;
  - agendamento da limpeza de desafios.

## 13. Próxima missão recomendada
**MVP-05: API autenticada de vaquinhas.** Ligar `CriarVaquinha` e `ListarMinhasVaquinhas` à API, com `IAtorAtual` e o `RepositorioVaquinhas` existentes.

Antes de codificar, peça ao proprietário as decisões de contrato JSON, idempotência, erros HTTP, paginação, limite do nome e a configuração dos dois DbContexts ([`08-roadmap.md`](08-roadmap.md)).

## 14. Critérios de aceite do MVP-05
1. Endpoints autenticados; POST com CSRF; nenhum endpoint anônimo novo.
2. Identidade só de `IAtorAtual`. Corpo, query string e cabeçalhos não substituem o ator, com testes que comprovem isso.
3. Isolamento por organizador comprovado com testes HTTP + PostgreSQL.
4. Listagem sem dados financeiros; DEC-018 preservada.
5. Erros HTTP consistentes, sem detalhes internos; logs sem dados pessoais.
6. Domínio, D-07, D-08 e D-14 inalterados; migrations só com missão própria.
7. CI completa aprovada, com as contagens novas registradas na documentação.

## 15. Riscos conhecidos
- Testes de PostgreSQL só rodam com Docker; sem ele, a prova é a CI.
- Duas classes `Vaquinha`: use só `Waca.Domain.Vaquinhas.Vaquinha`; a de `Waca.Domain.Entidades` é legado.
- O limite por IP vale por instância; o logout não tem limite próprio.
- Um login concorrente com `/sair-todos` deixa uma linha de sessão sem `revogada_em`, que não autentica.
- A chave do Data Protection fica sem criptografia em Development.
- O protótipo e as imagens R03 não são o produto.
- Mais riscos em [`09-transferencia-e-riscos.md`](09-transferencia-e-riscos.md) e no doc 05.

## 16. Nunca faça isto para "fazer funcionar"
- **Não** relaxe nem remova `ValidarInicializacao` para a API iniciar em produção sem provedor de e-mail, certificado do Data Protection e `AllowedHosts` explícito.
- **Não** crie chave HMAC padrão ou de exemplo no código nem em `appsettings`; **não** versione segredos.
- **Não** aceite identidade vinda do cliente (`X-User-Id`, `pessoaId` em corpo ou query, identidade fixa) como login.
- **Não** desligue o CSRF nem o `ValidadorDeSessao`; **não** troque o cookie `__Host-`, `Secure`, `SameSite=Strict` por configuração mais fraca para contornar a falta de CORS ou de HTTPS.
- **Não** use `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` na hospedagem; configure `Waca:Proxy` com os proxies conhecidos.
- **Não** aponte os testes ou o `dotnet-ef` para um banco compartilhado ou de produção. Os testes só usam o Testcontainers.
- **Não** declare aprovados testes que não rodaram, nem trate `DockerUnavailableException` como sucesso.
- **Não** envie ao cliente dados de terceiros para escondê-los na interface (DEC-018).
- **Não** altere os arquivos de `docs/ux/WACA-UX-HANDOFF-FINAL/`: são histórico com hashes publicados.
