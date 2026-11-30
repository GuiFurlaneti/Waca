# 04 — Banco de dados (PostgreSQL)

> Conferido nas migrations da `main` em `7b76178` (30/11/2026). O logout (PR #15) não criou migration: usa a coluna `revogada_em`, que já existia.
> Versão usada nos testes e na CI: **PostgreSQL 16.13** (`postgres:16.13@sha256:5d143123fdf80462d1778cd4f24b9f7ca13c87174bca19141fb194c5a1ebca59`).

## Dois `DbContext`, um banco

| Contexto | Schema | Histórico de migrations | Usado pela API hoje? |
|---|---|---|---|
| `WacaDbContext` (`Waca.Infrastructure/Persistencia`) | `public` | `public."__EFMigrationsHistory"` | **Não** (só testes e Application) |
| `WacaIdentidadeDbContext` (`Waca.Infrastructure/Identidade`) | `identidade` | `identidade."__EFMigrationsHistory"` | **Sim** |

Os dois contextos não compartilham tabelas, schemas nem migrations; isso é verificado por `CoexistenciaDosContextosTests` e `ModeloDeIdentidadeTests`. Nenhuma aplicação executa `EnsureCreated` nem aplica migrations ao iniciar. As fábricas de design-time (`WacaDbContextFactory`, `WacaIdentidadeDbContextFactory`) não contêm connection string.

## Migrations existentes

| Ordem | Migration | Contexto | Cria |
|---|---|---|---|
| 1 | `20261125124258_CriacaoInicialVaquinhas` | `WacaDbContext` | `vaquinhas` |
| 1 | `20261126132912_CriacaoInicialIdentidade` | `WacaIdentidadeDbContext` | schema `identidade`, `AspNetUsers`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `DataProtectionKeys` |
| 2 | `20261126155304_DesafiosDeAcesso` | `WacaIdentidadeDbContext` | `desafios_acesso` |
| 3 | `20261126195338_SessoesDeAcesso` | `WacaIdentidadeDbContext` | `sessoes` |

## Diagrama

```mermaid
erDiagram
  vaquinhas {
    uuid id PK
    text nome
    uuid organizador_id
    timestamptz criada_em
  }
  AspNetUsers {
    uuid Id PK
    varchar Estado "Ativa | Desativada"
    varchar Email "256, não vazio"
    varchar NormalizedEmail "256, UNIQUE (EmailIndex)"
    varchar UserName
    varchar NormalizedUserName "UNIQUE (UserNameIndex)"
    bool EmailConfirmed
    text SecurityStamp
    text ConcurrencyStamp
    timestamptz LockoutEnd
  }
  AspNetUserClaims }o--|| AspNetUsers : UserId
  AspNetUserLogins }o--|| AspNetUsers : UserId
  AspNetUserTokens }o--|| AspNetUsers : UserId
  sessoes {
    uuid id PK "= claim sid"
    uuid pessoa_id FK
    timestamptz criada_em
    timestamptz expira_absoluta_em
    timestamptz revogada_em "NULL = aberta"
  }
  sessoes }o--|| AspNetUsers : "fk_sessoes_pessoa ON DELETE CASCADE"
  desafios_acesso {
    uuid id PK "= referencia"
    varchar finalidade "Acesso | TrocaDeEmail"
    varchar email_normalizado
    uuid pessoa_id "sem FK"
    bytea segredo_hash "HMAC-SHA256, 32 bytes"
    smallint versao_chave
    timestamptz criado_em
    timestamptz expira_em
    int tentativas
    int max_tentativas
    timestamptz consumido_em
    timestamptz invalidado_em
  }
  DataProtectionKeys {
    int Id PK
    text FriendlyName
    text Xml
  }
```

`vaquinhas.organizador_id` **não** tem chave estrangeira para `AspNetUsers`: os contextos são independentes e a relação ainda não foi decidida (MVP-05).

## Regras de integridade no banco

### `public.vaquinhas`
- `pk_vaquinhas` (`id`, sem valor padrão; o id vem da Application) e `ix_vaquinhas_organizador_id`.
- Coluna `nome` é `text`: o limite de tamanho ainda não foi decidido.

### `identidade."AspNetUsers"`
- `EmailIndex` **UNIQUE** sobre `NormalizedEmail` (no Identity padrão ele não é único). É a garantia real contra cadastros duplicados simultâneos.
- `UserNameIndex` UNIQUE. O nome de usuário deriva do `Id`, não do e-mail.
- `CK_AspNetUsers_Id_NaoVazio`, `CK_AspNetUsers_Estado` (`'Ativa'`, `'Desativada'`) e `CK_AspNetUsers_Email_NaoVazio`.
- Identity schema **versão 2** fixada (sem papéis e sem passkeys). O contexto recusa construir o modelo com outras opções.

### `identidade.desafios_acesso`
- `pk_desafios_acesso`; `ux_desafios_acesso_aberto` UNIQUE em (`email_normalizado`, `finalidade`) `WHERE consumido_em IS NULL AND invalidado_em IS NULL`, ou seja, no máximo um desafio aberto por e-mail e finalidade.
- `ix_desafios_acesso_cota` (`email_normalizado`, `finalidade`, `criado_em`) e `ix_desafios_acesso_expira_em`.
- 12 restrições `CHECK`:
  - `ck_desafios_acesso_id`, `_finalidade`, `_email`, `_segredo` (`octet_length = 32`), `_versao_chave` (> 0);
  - `_validade` (`expira_em > criado_em`), `_tentativas` (1 a 10), `_esgotado`, `_consumo` (antes de expirar), `_invalidacao`;
  - `_estado_final` (não pode estar consumido **e** invalidado) e `_pessoa`.
- Não tem chave estrangeira nem gatilhos. O código em texto **nunca** é gravado.

### `identidade.sessoes`
- `pk_sessoes`, `ck_sessoes_id`, `ck_sessoes_validade` (`expira_absoluta_em > criada_em`) e `ck_sessoes_revogacao` (`revogada_em IS NULL OR revogada_em >= criada_em`).
- `fk_sessoes_pessoa` → `AspNetUsers("Id")` **ON DELETE CASCADE** e `ix_sessoes_pessoa_id`.
- O logout é uma **exclusão lógica**: grava `revogada_em`, nunca apaga linhas, e a data gravada nunca é anterior a `criada_em`.

## Ambiente local

> **Atenção:** as instruções abaixo seguem o modelo das ferramentas e do código, mas **não foram executadas** na máquina de quem escreveu esta documentação, que não tem Docker. Valide-as na primeira execução e corrija o documento se algo divergir.

1. Suba um PostgreSQL 16 só para você, publicado apenas em loopback:
   ```bash
   docker run --name waca-pg -e POSTGRES_PASSWORD=<senha-local-qualquer> -p 127.0.0.1:5432:5432 -d postgres:16.13
   ```
2. Instale o `dotnet-ef` **na mesma versão do EF Core**, sem instalação global:
   ```bash
   dotnet tool install dotnet-ef --version 10.0.15 --tool-path ./.ferramentas
   ```
   A pasta `.ferramentas` não deve ser versionada.
3. Aplique as migrations dos dois contextos no **seu** banco local:
   ```bash
   ./.ferramentas/dotnet-ef database update --project Waca.Infrastructure/Waca.Infrastructure.csproj --context WacaIdentidadeDbContext --connection "Host=127.0.0.1;Port=5432;Database=waca_dev;Username=postgres;Password=<senha-local-qualquer>"
   ./.ferramentas/dotnet-ef database update --project Waca.Infrastructure/Waca.Infrastructure.csproj --context WacaDbContext --connection "<mesma connection string>"
   ```
   A API só precisa do primeiro comando. O segundo prepara a tabela de vaquinhas para o MVP-05.

**Nunca** aponte esses comandos para um banco compartilhado, de homologação ou de produção sem aprovação explícita. Não há ambiente externo definido.

## Criar futuras migrations com segurança

1. Altere o modelo (configuração `IEntityTypeConfiguration`) e gere a migration **com o contexto explícito**. Gerar uma migration não acessa banco:
   ```bash
   ./.ferramentas/dotnet-ef migrations add <Nome> --project Waca.Infrastructure/Waca.Infrastructure.csproj --context WacaIdentidadeDbContext --output-dir Identidade/Migrations
   ./.ferramentas/dotnet-ef migrations add <Nome> --project Waca.Infrastructure/Waca.Infrastructure.csproj --context WacaDbContext --output-dir Persistencia/Migrations
   ```
2. Revise o SQL gerado (`dotnet-ef migrations script --context <Contexto>`) e o snapshot.
3. **Não edite migrations já integradas à `main`.** Crie uma nova.
4. `dotnet-ef migrations remove` precisa de banco. Para descartar uma migration ainda não publicada, sem banco, apague os dois arquivos dela e restaure o snapshot com `git restore`.
5. Atualize os testes que listam tabelas, restrições ou migrations. Nos testes existentes, prefira contagens dinâmicas (`GetMigrations().Count()`): uma contagem fixa já quebrou a CI no MVP-04B.
6. Rode a suíte com Docker (ou espere pela CI). Os testes `MigrationsDeIdentidadeTests`, `MigrationDeDesafiosTests`, `MigrationTests` e `SessoesPersistidasTests` verificam schema, restrições, reaplicação idempotente e preservação de dados.
7. `HasPendingModelChanges()` precisa continuar falso; já existe teste para isso.
