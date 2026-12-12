# Contas públicas: cadastro, confirmação de e-mail e recuperação de senha

> Missão WACA-AUTH-01, ramo `feat/public-account-lifecycle`. **Tudo desligado por padrão.** Nada aqui muda o
> comportamento de produção até alguém ligar as chaves descritas abaixo, com um provedor de e-mail configurado.

## Visão geral

| Fluxo | Telas (hash) | Endpoints (`/api/autenticacao`) |
|---|---|---|
| Criar conta | `#/criar-conta` → `#/confirme-seu-email` | `POST /cadastro`, `POST /confirmacao/reenviar` |
| Confirmar e-mail | `#/confirmar-email?token=…` | `POST /link`, `POST /confirmacao` |
| Esqueci minha senha | `#/esqueci-minha-senha` | `POST /senha/esqueci` |
| Redefinir senha | `#/redefinir-senha?token=…` | `POST /link`, `POST /senha/redefinir` |
| Associar e-mail a uma conta antiga (CPF) | Meu perfil → "E-mail de acesso" | `POST /email` (autenticado) |
| Saber o que está ligado | — | `GET /recursos` → `{ cadastroPublico, recuperacaoDeSenha }` |

Todo `POST` exige o cabeçalho CSRF (`X-XSRF-TOKEN`), como o resto da API.

### Entrada

`POST /entrar` aceita `{ identificador, senha }` (o campo antigo `cpf` continua aceito):

- contém `@` → entrada por e-mail;
- `admin` → conta administrativa (como antes);
- qualquer outra coisa → CPF (contas antigas continuam entrando como sempre).

Conta com e-mail ainda não confirmado: a senha certa devolve `400 { erro: "email_nao_confirmado" }` e **não**
abre sessão. Senha errada devolve o `credenciais_invalidas` de sempre, para não revelar se a conta existe.

## Regras importantes

- **O cliente nunca escolhe papel, estado ou confirmação.** O cadastro cria sempre `Papel = usuario`,
  `EmailConfirmed = false`. Campos extras no JSON são ignorados.
- **Campos obrigatórios:** nome, e-mail, senha e confirmação. CPF, telefone e chave Pix são opcionais e ficam
  cifrados (Data Protection) dentro do token até a confirmação; só então viram perfil. Se o CPF já pertencer a
  outra conta, ele é descartado em silêncio.
- **Confirmar exige a senha da conta.** Isso impede que alguém cadastre o e-mail de outra pessoa e espere ela
  clicar no link: sem a senha de quem cadastrou, o link não confirma nada. Se o dono do e-mail se cadastrar
  depois, a senha antiga e os links anteriores deixam de valer. Cinco senhas erradas invalidam o link.
- **Respostas iguais para quem existe e quem não existe** em `/cadastro`, `/confirmacao/reenviar`,
  `/senha/esqueci` e `/email`, com tempo mínimo de 400 ms.
- **Recuperação só para conta ativa com e-mail confirmado**, e o link vai sempre para o endereço já gravado.
  Ninguém consegue indicar um endereço novo para recuperar uma conta.
- **Redefinir a senha** troca o hash e o security stamp, encerra **todas** as sessões, desbloqueia a conta e
  envia o aviso "Sua senha do Waca foi alterada". Senha recusada pela política não consome o link.

### Política de senha (`PoliticaDeSenha`)

Decisão do produto: mínimo 8 e máximo 128 caracteres, ao menos uma letra maiúscula e um caractere especial,
fora de uma lista local de senhas comuns, sem conter o CPF nem o início do e-mail. Espaços e Unicode são
aceitos, e nada é truncado. Vale para cadastro, redefinição, troca de senha e senhas criadas pelo admin.
Senhas antigas continuam funcionando; a regra só se aplica quando uma senha é definida.

> Ressalva: o NIST SP 800-63B Rev.4 recomenda **não** exigir composição (maiúscula/especial) e pede 15
> caracteres quando a senha é o único fator. A regra acima foi escolhida pelo produto.
> Fontes: <https://pages.nist.gov/800-63-4/sp800-63b/passwords>, <https://github.com/OWASP/ASVS/issues/3242>.

## Tokens

- 32 bytes aleatórios (`RandomNumberGenerator`), em Base64Url (43 caracteres). O banco guarda só o
  SHA-256 (`identidade.tokens_de_conta.hash`, índice único).
- Uso único: a linha é travada com `SELECT … FOR UPDATE`, conferida e marcada como consumida na mesma
  transação. Pedir um novo link invalida os anteriores da mesma finalidade.
- Validade: confirmação 24 h, redefinição 30 min (`Waca:Email:ValidadeDaConfirmacao` / `ValidadeDaRedefinicao`).
- `POST /link` só consulta a situação (`valido`, `expirado`, `invalido`) e **não consome** o token: leitores de
  e-mail que abrem links automaticamente não queimam o link.
- No navegador, o token é lido do endereço, guardado só em memória e apagado da barra com
  `history.replaceState`. A política `Referrer-Policy: no-referrer` já impede que ele vaze por *Referer*.

## E-mails

Os e-mails não são enviados durante a requisição. A requisição grava uma linha em
`identidade.emails_pendentes` (conteúdo cifrado com Data Protection) na **mesma transação** da conta e do
token, e o `ServicoDaFilaDeEmails` (um `BackgroundService`) envia:

- acorda a cada 10 s, ou na hora quando algo é enfileirado;
- trava as linhas com `FOR UPDATE SKIP LOCKED` (várias instâncias não enviam o mesmo e-mail);
- até 5 tentativas em falhas transitórias, com espera de 30 s, 1 min, 2 min, 4 min; a chave de idempotência
  (`waca-<id>`) é a mesma em todas, então o provedor não duplica;
- falha permanente (chave recusada, domínio não verificado, pedido inválido) descarta a linha e apaga o
  conteúdo; o motivo fica em `ultimo_erro` (código curto, sem dados pessoais);
- link que já venceu não é enviado (`prazo_vencido`);
- limite diário (`Waca:Email:LimiteDiario`, padrão 90, abaixo dos 100/dia do plano gratuito do Resend);
- uma vez por hora apaga linhas da fila e tokens com mais de 7 dias. **Contas nunca são apagadas.**

Modelos (`ModelosDeEmail`): confirmação, redefinição, senha alterada e associação de e-mail. HTML com estilos
inline e versão em texto simples; todo dado vindo do usuário é escapado.

### Provedores (`Waca:Email:Provedor`)

| Valor | Uso |
|---|---|
| vazio (padrão) | Nenhum envio. Se uma das chaves de acesso estiver ligada, **a API não sobe**. |
| `Arquivo` | Só em Development: grava `.txt` e `.html` em `%LOCALAPPDATA%/Waca/emails-desenvolvimento` (ou `Waca:Email:Diretorio`). |
| `Resend` | HTTP direto em `POST https://api.resend.com/emails`, com `Authorization: Bearer` e `Idempotency-Key`. Sem SDK. |

## Configuração

Variáveis de ambiente (no Render: *Environment*). **Nunca** coloque a chave em arquivo versionado.

| Variável | Exemplo | Obrigatória quando |
|---|---|---|
| `Waca__Acesso__CadastroPublico` | `true` | liga o cadastro (padrão `false`) |
| `Waca__Acesso__RecuperacaoDeSenha` | `true` | liga a recuperação e a associação (padrão `false`) |
| `Waca__Email__Provedor` | `Resend` | qualquer chave ligada |
| `Waca__Email__Resend__ChaveDaApi` | *(segredo)* | provedor Resend |
| `Waca__Email__Remetente` | `nao-responda@<domínio verificado>` | provedor Resend |
| `Waca__Email__NomeDoRemetente` | `Waca` | opcional |
| `Waca__Email__UrlPublica` | `https://waca-beta.onrender.com` | sempre; `https`, sem consulta. É a base dos links |
| `Waca__Email__Suporte` | — | opcional; só aparece no e-mail de senha alterada se preenchido |
| `Waca__Email__LimiteDiario` | `90` | opcional |
| `Waca__Contas__Limites__PedidosPorIp` | `10` | opcional (por 15 min) |
| `Waca__Contas__Limites__PedidosGlobaisPorMinuto` | `60` | opcional |

**Domínio próprio:** quando o Waca tiver domínio, basta trocar `Waca__Email__UrlPublica` e
`Waca__Email__Remetente`. Nada no código depende de `onrender.com`.

### Passos para o Resend (quando autorizado)

1. Criar a conta no Resend (decisão e contratação: responsáveis do produto).
2. Ter um domínio próprio. O Resend não envia de `onrender.com`; sem domínio verificado, só envia para o
   próprio e-mail da conta (modo de teste).
3. Em *Domains*, adicionar o domínio (de preferência um subdomínio como `mail.<domínio>`) e criar no DNS os
   registros que o painel mostrar (SPF e DKIM). Opcional e recomendado: DMARC (`_dmarc`, começando com `p=none`).
4. Desligar *open tracking* e *click tracking* no domínio: reescrever links quebraria a garantia de que o token
   não passa por terceiros.
5. Criar uma API key com permissão **só de envio** (*Sending access*) e restrita ao domínio.
6. Cadastrar as variáveis acima no Render. Ligar primeiro só `RecuperacaoDeSenha`, testar com uma conta
   própria, e só depois `CadastroPublico`.

## Banco de dados

Migration `20261212170356_ContasPublicas` (contexto `WacaIdentidadeDbContext`): **só cria** duas tabelas e
seus índices no schema `identidade`; não altera nem apaga nada existente.

- `tokens_de_conta`: FK para `AspNetUsers` com `ON DELETE CASCADE`; `CHECK` de finalidade, tamanho do hash
  (32 bytes), validade e tentativas.
- `emails_pendentes`: sem FK (o histórico de envio não deve impedir nada), `CHECK` de modelo.

Aplicação: a API **não** aplica migrations sozinha. Em desenvolvimento, `iniciar-waca.ps1` aplica; em
produção, o passo `-Acao Banco` descrito em [publicacao.md](publicacao.md). **Não aplicar em produção sem
autorização.** O código novo só usa essas tabelas quando uma das chaves está ligada; com as chaves desligadas,
a API nova funciona mesmo antes da migration (a fila só é processada com provedor configurado).

Reversão: desligar as chaves basta para parar tudo. Para remover as tabelas, voltar o contexto de identidade
para a migration anterior (`dotnet ef database update <anterior> --context WacaIdentidadeDbContext`), o que
apaga tokens e fila pendente, mas nenhuma conta.

## Contas antigas

As contas de produção foram criadas por CPF e não têm e-mail. Elas continuam entrando por CPF e senha. Para
poder recuperar a senha, o titular entra e associa um e-mail em "Meu perfil" (pede a senha atual e um link
de confirmação). Até lá, a recuperação para essas contas continua sendo pelo administrador.

## Limites e abuso

- Por IP: 10 pedidos a cada 15 min, somando `/cadastro`, `/confirmacao/reenviar`, `/senha/esqueci` e `/email`
  (os que criam conta ou enviam e-mail; política `contas-por-ip`). Ajuste `Waca__Contas__Limites__PedidosPorIp` se
  muitas pessoas compartilharem o mesmo IP.
- `/recursos`, `/link`, `/confirmacao` e `/senha/redefinir`: 60/min por IP (`contas-consulta`). Esses só agem
  com um token de 256 bits e cada link aceita no máximo 5 senhas erradas, então abrir o link de novo ou errar a
  senha não consome a cota acima.
- Global: 60 pedidos públicos por minuto por instância.
- Por conta: um e-mail a cada 60 s e no máximo 5 por hora (contados nos próprios tokens, sem vazar se a conta
  existe).
- Os limites por IP são em memória e por instância.

## Testes

- `Waca.Api.Tests/Contas/ContaPublicaHttpTests.cs`: fluxos HTTP completos com Postgres real e um remetente
  falso (`RemetenteDeTeste`), incluindo concorrência, expiração, reutilização, enumeração, CSRF, logs e fila.
- `Waca.Infrastructure.Tests/Email/RemetenteResendTests.cs`: integração HTTP com servidor falso (nada sai da
  máquina), classificação de erros, tempo esgotado, idempotência e modelos.
- `Waca.Infrastructure.Tests/Identidade/PoliticaDeSenhaTests.cs`.

## Limitações conhecidas

- Sem domínio próprio não há envio real; o cadastro e a recuperação precisam ficar desligados em produção.
- Não há Política de Privacidade nem Termos de Uso; o cadastro aberto ao público depende deles.
- Não há endereço de suporte definido (`Waca:Email:Suporte` fica vazio).
- Contas que nunca confirmam o e-mail ficam pendentes. Não há limpeza automática; a limpeza manual deve apagar
  apenas contas com `EmailConfirmed = false`, sem CPF, sem perfil e criadas há mais de 7 dias.
- O bloqueio por senhas erradas pode ser usado para atrasar o acesso de alguém (risco já existente).
