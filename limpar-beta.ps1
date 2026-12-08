# Apaga TODOS os registros de um banco do Waca antes de um beta, mantendo estrutura, migrations e chaves de protecao.
# Faz backup completo antes e so apaga depois de voce digitar a confirmacao.
# Uso: .\limpar-beta.ps1 -Ambiente beta -Banco waca_dev
# Depois: .\definir-acesso.ps1 -AdminInicial -Banco waca_dev
param(
    [Parameter(Mandatory)][ValidateSet('beta')][string]$Ambiente,
    [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_]+$')][string]$Banco,
    [string]$Conteiner = 'waca-pg'
)
$ErrorActionPreference = 'Stop'

# Lista fechada: uma tabela nova ou desconhecida interrompe a operacao para ser avaliada antes.
$apagar = @(
    'identidade."AspNetUserClaims"', 'identidade."AspNetUserLogins"', 'identidade."AspNetUserTokens"', 'identidade."AspNetUsers"',
    'identidade.desafios_acesso', 'identidade.sessoes',
    'public.acertos', 'public.acertos_alteracoes', 'public.acertos_pagamentos', 'public.alteracoes_cota', 'public.chaves_pix', 'public.convites',
    'public.administradores_de_grupo', 'public.detalhes_rats', 'public.detalhes_vaquinha', 'public.edicoes_de_grupo', 'public.exclusoes_de_grupo',
    'public.idempotencia_vaquinhas', 'public.links_convite', 'public.notificacoes', 'public.notificacoes_preferencias', 'public.pagamentos', 'public.participacoes', 'public.pendencias',
    'public.pendencias_partes', 'public.perfis', 'public.rats', 'public.rats_convites', 'public.rats_lancamentos',
    'public.rats_membros', 'public.rats_operacoes', 'public.rats_parcelas', 'public.saidas', 'public.ultimos_acessos', 'public.vaquinhas'
)
$manter = @('identidade."DataProtectionKeys"', 'identidade."__EFMigrationsHistory"', 'public."__EFMigrationsHistory"')

# O SQL vai pela entrada padrao: assim as aspas dos nomes chegam intactas ao psql.
function Invoke-Sql([string]$sql) {
    $saida = $sql | docker exec -i $Conteiner psql -U postgres -d $Banco -v ON_ERROR_STOP=1 -q -tA
    if ($LASTEXITCODE -ne 0) { throw "Falha ao executar SQL no banco $Banco." }
    $saida
}

function Get-Contagens {
    $consulta = ($apagar | ForEach-Object { "SELECT '$($_ -replace '"', '')', count(*) FROM $_" }) -join ' UNION ALL '
    Invoke-Sql "$consulta;"
}

$existentes = Invoke-Sql "SELECT schemaname || '.' || CASE WHEN tablename ~ '^[a-z0-9_]+`$' THEN tablename ELSE '`"' || tablename || '`"' END FROM pg_tables WHERE schemaname NOT IN ('pg_catalog', 'information_schema');"
$desconhecidas = @($existentes | Where-Object { $apagar -cnotcontains $_ -and $manter -cnotcontains $_ })
if ($desconhecidas.Count) { throw "Tabelas fora do plano: $($desconhecidas -join ', '). Nada foi apagado." }

Write-Host "Ambiente: $Ambiente | Conteiner: $Conteiner | Banco: $Banco"
Write-Host 'Registros que serao apagados:'
$antes = Get-Contagens
$antes | ForEach-Object { Write-Host "  $($_ -replace '\|', ': ')" }

$pasta = Join-Path $env:LOCALAPPDATA 'Waca\backups'
New-Item -ItemType Directory -Force $pasta | Out-Null
$carimbo = Get-Date -Format 'yyyyMMdd-HHmmss'
$backup = Join-Path $pasta "$Banco-antes-limpeza-$carimbo.dump"
# Formato binario copiado com docker cp, sem passar pela codificacao do PowerShell.
docker exec $Conteiner pg_dump -U postgres -Fc -f /tmp/backup-beta.dump $Banco
if ($LASTEXITCODE -ne 0) { throw 'O backup falhou. Nada foi apagado.' }
docker exec $Conteiner pg_restore --list /tmp/backup-beta.dump | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'O backup nao pode ser lido. Nada foi apagado.' }
docker cp "${Conteiner}:/tmp/backup-beta.dump" $backup | Out-Null
if (-not (Test-Path $backup) -or (Get-Item $backup).Length -eq 0) { throw 'O backup nao foi gravado. Nada foi apagado.' }
docker exec $Conteiner rm /tmp/backup-beta.dump
Write-Host "Backup completo: $backup"

$frase = "APAGAR $Banco"
if ((Read-Host "Para apagar tudo, digite exatamente: $frase") -cne $frase) {
    Write-Host 'Confirmacao nao conferiu. Nada foi apagado.'
    exit 1
}

# Um unico TRUNCATE, sem CASCADE, em uma transacao: ou limpa tudo ou nada.
# O historico do Rats e imutavel por gatilho, inclusive contra TRUNCATE. A trava e suspensa apenas nesta transacao
# (uma falha desfaz tambem a suspensao) e religada antes do COMMIT.
$imutaveis = 'public.rats_lancamentos', 'public.rats_operacoes', 'public.rats_parcelas'
$desligar = ($imutaveis | ForEach-Object { "ALTER TABLE $_ DISABLE TRIGGER USER;" }) -join ' '
$religar = ($imutaveis | ForEach-Object { "ALTER TABLE $_ ENABLE TRIGGER USER;" }) -join ' '
Invoke-Sql "BEGIN; $desligar TRUNCATE TABLE $($apagar -join ', ') RESTART IDENTITY; $religar COMMIT;" | Out-Null
$desligados = Invoke-Sql "SELECT tgname FROM pg_trigger WHERE NOT tgisinternal AND tgenabled <> 'O';"
if ($desligados) { throw "Gatilhos ficaram desligados: $($desligados -join ', ')" }

$depois = Get-Contagens
$sobras = @($depois | Where-Object { $_ -notmatch '\|0$' })
$registro = Join-Path $pasta "$Banco-limpeza-$carimbo.log"
@("Limpeza de $Banco ($Ambiente) em $(Get-Date -Format o)", "Backup: $backup", 'Antes:') + $antes + 'Depois:' + $depois |
    Set-Content -Encoding utf8 $registro
if ($sobras.Count) { throw "Restaram registros: $($sobras -join ', ')" }
Write-Host "Base limpa. Registro: $registro"
