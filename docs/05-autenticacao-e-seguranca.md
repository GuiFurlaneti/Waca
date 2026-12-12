# 05 — Autenticação, sessões e segurança

> Conferido no código da `main` em `7b76178` (30/11/2026), que inclui o logout (MVP-04C2, PR #15).
> Não há senha em lugar nenhum: o acesso é por **código de uso único enviado por e-mail**.
>
> **Atualização (WACA-AUTH-01, dez/2026):** cadastro público, confirmação de e-mail, recuperação de senha,
> entrada por e-mail e a nova política de senha estão descritos em [contas-publicas.md](contas-publicas.md).

## Endpoints

Prefixo: `/api/autenticacao`. Todo POST exige o cabeçalho `X-XSRF-TOKEN` (ver CSRF). As respostas JSON usam *camelCase*.

| Método e rota | Acesso | Corpo | Respostas | Desde |
|---|---|---|---|---|
| `GET /antiforgery` | anônimo | — | `204` + cookies `XSRF-TOKEN` e `__Host-waca-antiforgery`; `429` | PR #14 |
| `POST /codigo` | anônimo | `{ "email": "..." }` | `202 { "referencia": "<guid v7>" }` **sempre**, exista ou não conta e mesmo com a cota esgotada; `400 { "erro": "email_invalido" }`; `400 { "erro": "requisicao_invalida" }` (CSRF); `429` | PR #14 |
| `POST /confirmar` | anônimo | `{ "referencia", "email", "codigo" }` | `204` + cookie de sessão + novo `XSRF-TOKEN`; `400 { "erro": "codigo_invalido_ou_expirado" }` (**qualquer** recusa); `400` (CSRF); `429`; `500` (falha de banco, com tudo desfeito) | PR #14 |
| `GET /eu` | autenticado | — | `200 { "pessoaId", "email" }`; `401`; `429` | PR #14 |
| `POST /sair` | autenticado | ignorado | `204` (cookie apagado e `XSRF-TOKEN` descartado); `401`; `400` (CSRF); `500` (nada revogado) | PR #15 |
| `POST /sair-todos` | autenticado | ignorado | `204`; `401`; `400` (CSRF); `500` (nada revogado) | PR #15 |

Qualquer outra rota exige autenticação (`FallbackPolicy`) e responde `401` a anônimos. Não há endpoints de vaquinhas.

## Fluxo de login

```mermaid
sequenceDiagram
  autonumber
  participant B as Navegador
  participant A as API
  participant DB as PostgreSQL
  participant M as Entrega de e-mail

  B->>A: GET /antiforgery
  A-->>B: 204 + XSRF-TOKEN (anônimo)
  B->>A: POST /codigo {email} + X-XSRF-TOKEN
  A->>A: valida e normaliza o e-mail
  A->>DB: transação + pg_advisory_xact_lock(finalidade, e-mail)
  A->>DB: confere cotas, invalida o desafio aberto anterior, grava o novo (só HMAC)
  A->>M: entrega o código (depois do commit)
  A-->>B: 202 {referencia}
  B->>A: POST /confirmar {referencia, email, codigo} + X-XSRF-TOKEN
  A->>DB: transação: SELECT ... FOR UPDATE no desafio
  alt código recusado
    A->>DB: grava a tentativa (commit)
    A-->>B: 400 codigo_invalido_ou_expirado
  else código correto
    A->>DB: consome o desafio, cria ou reutiliza a conta, cria a sessão (um único commit)
    A-->>B: 204 + __Host-waca-sessao + novo XSRF-TOKEN
  end
```

### Normalização de e-mail
`EmailAddressAttribute`, sem espaços nas extremidades, até 256 caracteres, normalizado pelo `ILookupNormalizer` do Identity (maiúsculas invariantes). Desafio e conta usam o mesmo e-mail normalizado.

### Código e HMAC (`Waca.Infrastructure/Identidade/Desafios`)
- O código é gerado por `RandomNumberGenerator`, com 8 dígitos e zeros à esquerda preservados.
- O banco grava somente o **HMAC-SHA256** (`segredo_hash`, 32 bytes). A mensagem liga, com prefixo de tamanho, o id do desafio, a finalidade, o e-mail normalizado e o código.
- A chave fica **fora do banco**, em configuração:
  - `Waca:Desafios:Chave:VersaoAtual`: número positivo;
  - `Waca:Desafios:Chave:Chaves:<versão>`: Base64 de 32 a 64 bytes, não trivial e sem repetição entre versões.
  - Não existe chave padrão: sem chave válida, a API não inicia.
- **Rotação:** `versao_chave` é gravada em cada desafio. O chaveiro emite com a versão atual e verifica com qualquer versão configurada.
  - Procedimento sugerido, **ainda não exercitado em ambiente real**: adicionar a nova versão, mudar `VersaoAtual` e remover a antiga só depois que os desafios emitidos com ela tiverem expirado (validade de 10 min).

### Cotas e abuso (`OpcoesDeDesafios`, configuráveis em `Waca:Desafios:Parametros`)

| Parâmetro | Padrão |
|---|---|
| Dígitos | 8 |
| Validade | 10 min |
| Tentativas por desafio | 5 (depois disso o desafio é invalidado) |
| Intervalo mínimo entre emissões (mesmo e-mail e finalidade) | 60 s |
| Cota curta | 3 emissões em 15 min |
| Cota longa | 10 emissões em 24 h |
| Retenção depois de expirar | 7 dias (`LimpezaDeDesafios`, **sem agendamento**) |

São valores provisórios e testáveis, não decisão de produto. O `POST /codigo` sempre responde 202 com uma referência no mesmo formato, para não revelar se a conta existe nem se a cota acabou. Tentativas erradas **não** acionam o *lockout* do Identity.

### Criação de conta e transação única (`ConfirmacaoDeAcesso`)
Numa só transação PostgreSQL:
1. Verifica e consome o desafio (`SELECT ... FOR UPDATE`). O relógio é lido **depois** dos bloqueios (PR #13).
2. Procura a conta pelo e-mail normalizado:
   - se não existe, cria `UsuarioWaca` com id Guid v7, `Ativa` e `EmailConfirmed = true`;
   - se existe: conta `Desativada` ou bloqueada temporariamente é recusada, com o desafio consumido e sem sessão; caso contrário, o security stamp é garantido **antes** de confirmar o e-mail (PR #14, fix `e526384`).
3. Cria a linha em `identidade.sessoes`.
4. Commit único. O cookie só é emitido depois dele.

Qualquer falha desfaz tudo, inclusive o consumo do código. Um conflito em `EmailIndex` (cadastro simultâneo) faz a transação ser repetida uma única vez.

## Cookie, sessão e Data Protection

| Item | Valor |
|---|---|
| Cookie de sessão | `__Host-waca-sessao`: `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/`, sem `Domain`, sem `Expires` (cookie de sessão do navegador), salvo com "Manter conectado" |
| Esquema | `IdentityConstants.ApplicationScheme` (cookies do Identity) |
| Claims próprias | `sid` (id da linha em `identidade.sessoes`), `amr = otp_email`, mais o security stamp do Identity |
| Inatividade | 8 h, com expiração deslizante (`Waca:Sessao:Inatividade`) |
| "Manter conectado" no computador | 7 dias de inatividade e teto de 30 dias; cookie persistente |
| "Manter conectado" no celular ou app instalado | 90 dias de inatividade e teto de 1 ano; cookie persistente |
| Substituição do cookie | a cada 24 h de uso; o anterior vale 2 min depois que o novo é usado e, reaparecendo depois disso, revoga a sessão |
| Teto absoluto sem "Manter conectado" | 7 dias, gravado em `expira_absoluta_em` (`Waca:Sessao:TetoAbsoluto`) |
| Data Protection | `SetApplicationName("Waca")`, chaves em `identidade."DataProtectionKeys"`. Fora de Development exige certificado (`Waca:DataProtection:CaminhoDoCertificado` e `SenhaDoCertificado`) para proteger as chaves em repouso; **em Development as chaves ficam sem criptografia** |

### Validação a cada requisição (`ValidadorDeSessao`)
1. Roda o `SecurityStampValidator` do Identity (a cada 30 min, preservando `sid`, `amr` e `ger`).
2. Exige `NameIdentifier`, `sid`, `amr = otp_email` e o stamp.
3. Consulta o PostgreSQL (sessão + conta). A sessão é recusada se estiver revogada, se passou do teto absoluto, se a conta não está `Ativa` ou não tem e-mail confirmado, ou se o stamp do cookie difere do atual.
4. Confere a geração do cookie (`ger`) e, de tempos em tempos, o substitui.
5. Em caso de falha, rejeita o principal e apaga o cookie (`401` em endpoints protegidos). Só depois disso publica `ISessaoValidada`.

Não há cache: a revogação vale em todas as instâncias e depois de reinícios, a partir da **primeira requisição seguinte** ao commit. Uma falha de banco vira erro, nunca acesso anônimo bem-sucedido.

### Logout e revogação (MVP-04C2)
- **`/sair`** (só a sessão atual): `UPDATE identidade.sessoes SET revogada_em = ... WHERE id = sid AND pessoa_id = pessoa AND revogada_em IS NULL`. É confirmado antes do `SignOutAsync`. Não muda o stamp nem as outras sessões. Chamadas simultâneas não reabrem a sessão.
- **`/sair-todos`** (todas as sessões da conta), numa única transação:
  1. `SELECT ... FOR NO KEY UPDATE` da conta;
  2. revogação de todas as sessões abertas da pessoa;
  3. `UserManager.UpdateSecurityStampAsync` no mesmo contexto;
  4. commit.

  Qualquer falha desfaz tudo. Ordem dos bloqueios: conta → sessões → conta, sem ciclos.
- **Login paralelo:** um login que leu o stamp antigo e confirma depois do `/sair-todos` cria uma linha que fica sem `revogada_em`. O cookie dele, porém, carrega o stamp antigo e é recusado na primeira requisição.
- O logout apaga o cookie legível `XSRF-TOKEN`. Para logar de novo, o cliente chama `GET /antiforgery` outra vez.

## CSRF

- Middleware global (`ProtecaoContraCsrf`) valida **todo** POST, PUT, PATCH e DELETE, inclusive os anônimos. Falha → `400 { "erro": "requisicao_invalida" }`.
- O token de requisição vem no cookie legível `XSRF-TOKEN` e volta no cabeçalho `X-XSRF-TOKEN`. O cookie-token fica em `__Host-waca-antiforgery` (`HttpOnly`).
- Os tokens são ligados à identidade: um token anônimo não serve depois do login, e o token de outra pessoa é recusado. O `/confirmar` emite um token novo.
- Como o CSRF roda antes da autorização, um cookie revogado enviado com o token antigo recebe **400**, não 401.

## Limite por IP e proxy

- A política `autenticacao` usa janela fixa de **10 requisições por minuto por IP** (`Waca:LimitePorIp:PermissoesPorJanela` e `Janela`), em memória, por instância. Excedido → `429`.
- Aplica-se ao grupo `/api/autenticacao`: `/antiforgery`, `/codigo`, `/confirmar` e `/eu`. `/sair` e `/sair-todos` têm `DisableRateLimiting()`, para que um limite esgotado não impeça encerrar sessões.
- O IP vem de `RemoteIpAddress`. `X-Forwarded-For` e `X-Forwarded-Proto` só são aceitos de proxies configurados em `Waca:Proxy:ProxiesConfiaveis` ou `RedesConfiaveis` (`ForwardLimit = 1`). Sem essa configuração, os cabeçalhos são ignorados.
- **Não** use `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` na hospedagem: essa variável confiaria em qualquer proxy.

## Development x produção

| Aspecto | Development | Qualquer outro ambiente |
|---|---|---|
| Inicialização | Permitida | **Sempre recusada** por `ValidarInicializacao`. Exige `AllowedHosts` explícito, um certificado do Data Protection com chave privada **e** um provedor de e-mail aprovado, que ainda não existe. Não contorne essa proteção |
| Entrega do código | `EntregaEmArquivoParaDesenvolvimento`: arquivo `.eml` em `%LOCALAPPDATA%/Waca/emails-desenvolvimento` (ou `Waca:Desenvolvimento:DiretorioDeEmails`), com permissão 0700 em Unix | Nenhuma. O provedor real é **PENDENTE DE DECISÃO** |
| HSTS | Não | Sim |
| Chaves do Data Protection | Sem criptografia em repouso | Protegidas por certificado |
| `AllowedHosts` | `localhost` (`appsettings.json`) | Precisa ser explícito |

## Logs

Os testes garantem que os logs não expõem código, e-mail, cookies ou tokens (`ProtecoesHttpTests`) nem security stamps (`ProtecoesDaSaidaHttpTests`). Os `ToString()` de pedidos e resultados também não expõem esses dados.

## Riscos residuais

1. Quem conhece um e-mail pode esgotar a cota de emissão dele e atrasar o acesso do titular por até 24 h. O limite por IP reduz, mas não elimina, esse risco.
2. O limite por IP vale por instância e em memória. Com várias instâncias, é preciso avaliar um limite distribuído.
3. O *lockout* temporário bloqueia apenas novas sessões; sessões existentes continuam válidas.
4. O contrato do `/confirmar` inclui o e-mail junto com a referência.
5. As chaves do Data Protection não são criptografadas em Development.
6. As instâncias precisam de relógio sincronizado (NTP); a data de revogação tolera relógio atrasado.
7. Não há provedor de e-mail, recuperação de acesso nem troca de e-mail (a finalidade `TrocaDeEmail` existe só no banco).
8. **Logout:** não tem limite próprio (exige sessão e CSRF e só afeta a própria conta); um login concorrente com `/sair-todos` deixa uma linha sem `revogada_em`, que não autentica.
9. A limpeza de desafios (`LimpezaDeDesafios`) não está agendada.
