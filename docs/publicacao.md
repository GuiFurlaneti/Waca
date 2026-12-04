# Publicar o beta de graça (Render + Neon)

Limites dos planos gratuitos mudam; confira nas páginas oficiais ao criar as contas.

## Antes
1. Faça commit e envie o código para a branch `main` no GitHub (o Render compila a partir dela).
2. Mantenha o Docker Desktop aberto no seu computador.

## Passo a passo
1. **Neon** (neon.com): crie a conta e um projeto. Copie o endereço de **conexão direta** (sem "pooler"), que começa com `postgresql://`.
2. **Escolha o nome do app** no Render. O endereço será `<nome>.onrender.com` (confira no painel: o Render pode acrescentar um sufixo).
3. No seu computador: `.\publicacao.ps1 -Acao Preparar`
4. `.\publicacao.ps1 -Acao Banco`
5. `.\publicacao.ps1 -Acao Admin` — use uma senha temporária **forte**, não `1010`.
6. **Render** (render.com): New > Blueprint, escolha o repositório. Quando pedir as variáveis, copie os valores de
   `%LOCALAPPDATA%\Waca\producao\render-variaveis.env`. Depois, faça o deploy manual.
7. Abra `https://<seu endereço>/`, entre com `admin` e troque a senha **imediatamente**.

Se o endereço final for diferente do informado no passo 3, corrija `AllowedHosts` no painel do Render.

## Manutenção
- Backup: `.\publicacao.ps1 -Acao Backup` (faça antes de cada atualização e periodicamente).
- Atualização: envie para `main`; se houver migration nova, rode `-Acao Banco`; depois faça o deploy no Render.
- **Nunca troque ou perca** a chave `Waca__Desafios__Chave__Chaves__1`: os logins por CPF dependem dela.

## Limitações do plano gratuito
- O app dorme sem uso e a primeira visita demora.
- O IP dos visitantes vem do cabeçalho `CF-Connecting-IP`, aceito só da rede interna `10.0.0.0/8`. Esse comportamento do
  Render não está confirmado em documentação oficial: depois de publicar, confira que o limite de entrada não é
  compartilhado entre pessoas de redes diferentes.
