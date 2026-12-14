# Inicia todo o ambiente local do Waca: Docker, PostgreSQL, migrations, API e frontend.
# Uso: .\iniciar-waca.ps1             (API em contêiner Linux: padrao; Ctrl+C so deixa de acompanhar os logs)
#      .\iniciar-waca.ps1 -ApiLocal   (API direto no Windows; exige que o Windows permita executar o build)
#      .\iniciar-waca.ps1 -Parar      (para API, frontend e PostgreSQL)
param([switch]$Parar, [switch]$ApiLocal)

$ErrorActionPreference = 'Continue'  # comandos nativos escrevem em stderr; os erros sao checados por $LASTEXITCODE
$raiz = $PSScriptRoot
Set-Location $raiz
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

function Stop-Vite {
    Get-CimInstance Win32_Process -Filter "Name='node.exe'" | Where-Object { $_.CommandLine -like '*Waca.Web*vite*' } |
        ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
}

if ($Parar) {
    Get-Process -Name Waca.Api -ErrorAction SilentlyContinue | Stop-Process -Force
    docker rm -f waca-api 2>$null | Out-Null
    Stop-Vite
    docker stop waca-pg 2>$null | Out-Null
    Write-Host 'Waca parado.'
    return
}

# 1. Variaveis de ambiente (gravadas uma vez no usuario Windows)
foreach ($n in 'ConnectionStrings__Identidade', 'Waca__Desafios__Chave__VersaoAtual', 'Waca__Desafios__Chave__Chaves__1', 'WACA_DEV_PG_PASSWORD') {
    $v = [Environment]::GetEnvironmentVariable($n, 'User')
    if (-not $v) { throw "Variavel $n ausente. Rode a configuracao inicial do ambiente." }
    Set-Item "env:$n" $v
}

# 2. Docker Desktop
docker info *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Iniciando Docker Desktop...'
    Start-Process "$env:LOCALAPPDATA\Programs\DockerDesktop\Docker Desktop.exe"
    $limite = (Get-Date).AddMinutes(3)
    do { Start-Sleep 5; docker info *> $null } while ($LASTEXITCODE -ne 0 -and (Get-Date) -lt $limite)
    if ($LASTEXITCODE -ne 0) { throw 'Docker nao respondeu em 3 minutos.' }
}

# 3. PostgreSQL
$existe = docker ps -a --filter 'name=^waca-pg$' --format '{{.Names}}'
if ($existe) {
    docker start waca-pg | Out-Null
} else {
    docker run --name waca-pg -e POSTGRES_PASSWORD=$env:WACA_DEV_PG_PASSWORD -e POSTGRES_DB=waca_dev -p 127.0.0.1:5432:5432 -d postgres:16.13 | Out-Null
}
Write-Host 'Aguardando PostgreSQL...'
do { Start-Sleep 2; docker exec waca-pg pg_isready -U postgres -d waca_dev *> $null } while ($LASTEXITCODE -ne 0)

# 4. dotnet-ef e migrations (idempotente)
if (-not (Test-Path "$raiz\.ferramentas\dotnet-ef.exe")) {
    dotnet tool install dotnet-ef --version 10.0.15 --tool-path "$raiz\.ferramentas" | Out-Null
}
$migrado = $true
foreach ($ctx in 'WacaIdentidadeDbContext', 'WacaDbContext') {
    & "$raiz\.ferramentas\dotnet-ef.exe" database update --project Waca.Infrastructure/Waca.Infrastructure.csproj --context $ctx --connection $env:ConnectionStrings__Identidade 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) { $migrado = $false; break }
}
if (-not $migrado) {
    # O Windows pode bloquear a execucao do build (Controle de Aplicativo): aplica as migrations por um conteiner Linux.
    Write-Host 'dotnet-ef no Windows indisponivel; aplicando as migrations por um conteiner Linux...'
    $connConteiner = "Host=host.docker.internal;Port=5432;Database=waca_dev;Username=postgres;Password=$env:WACA_DEV_PG_PASSWORD"
    docker run --rm -e "ConnectionStrings__Identidade=$connConteiner" -v "${raiz}:/src:ro" mcr.microsoft.com/dotnet/sdk:10.0 bash /src/scripts/migrar-no-conteiner.sh | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao aplicar as migrations.' }
}

# 5. Encerra instancias anteriores da API
Get-Process -Name Waca.Api -ErrorAction SilentlyContinue | Stop-Process -Force
docker rm -f waca-api 2>$null | Out-Null

# 6. Frontend (Vite, porta 5173; faz proxy de /api para https://localhost:7036 na mesma origem)
$web = Join-Path $raiz 'Waca.Web'
if (-not (Test-Path "$web\node_modules")) {
    Write-Host 'Instalando dependencias do frontend...'
    Push-Location $web; npm install | Out-Null; Pop-Location
}
Stop-Vite
Start-Process -FilePath 'cmd.exe' -ArgumentList '/c', 'npm run dev' -WorkingDirectory $web -WindowStyle Hidden | Out-Null

# 7. API
Write-Host ''
Write-Host 'Frontend:   http://localhost:5173'
Write-Host 'API:        https://localhost:7036'
Write-Host 'Emails dev: %LOCALAPPDATA%\Waca\emails-desenvolvimento'
# Teste local de cadastro, confirmação e recuperação de senha: o e-mail é gravado em arquivo (só em Development).
if ($ApiLocal) {
    $env:Waca__Acesso__CadastroPublico = 'true'
    $env:Waca__Acesso__RecuperacaoDeSenha = 'true'
    $env:Waca__Email__Provedor = 'Arquivo'
    $env:Waca__Email__UrlPublica = 'http://localhost:5173'
    Start-Process 'http://localhost:5173'
    Write-Host 'Ctrl+C para encerrar a API (o frontend continua; use -Parar para encerrar tudo).'
    dotnet run --project Waca.Api --launch-profile https
} else {
    $emails = Join-Path $env:LOCALAPPDATA 'Waca\emails-desenvolvimento'
    New-Item -ItemType Directory -Force $emails | Out-Null
    $conn = "Host=host.docker.internal;Port=5432;Database=waca_dev;Username=postgres;Password=$env:WACA_DEV_PG_PASSWORD"
    docker run -d --name waca-api -p 127.0.0.1:7036:7036 `
        -e ASPNETCORE_ENVIRONMENT=Development -e 'ASPNETCORE_URLS=https://+:7036' `
        -e "ConnectionStrings__Identidade=$conn" `
        -e Waca__Desafios__Chave__VersaoAtual=$env:Waca__Desafios__Chave__VersaoAtual `
        -e "Waca__Desafios__Chave__Chaves__1=$env:Waca__Desafios__Chave__Chaves__1" `
        -e Waca__Desenvolvimento__DiretorioDeEmails=/emails `
        -e Waca__Acesso__CadastroPublico=true -e Waca__Acesso__RecuperacaoDeSenha=true `
        -e Waca__Email__Provedor=Arquivo -e Waca__Email__UrlPublica=http://localhost:5173 -e Waca__Email__Diretorio=/emails `
        -v "${raiz}:/src:ro" -v "${emails}:/emails" `
        mcr.microsoft.com/dotnet/sdk:10.0 bash /src/scripts/api-no-conteiner.sh | Out-Null
    Write-Host 'Compilando e iniciando a API no contêiner (cerca de 1 minuto)...'
    do { Start-Sleep 5; curl.exe -sk -o NUL -w '%{http_code}' https://localhost:7036/api/autenticacao/antiforgery | Set-Variable codigo } while ($codigo -ne '204')
    Start-Process 'http://localhost:5173'
    Write-Host 'Pronto. Acompanhando os logs da API (Ctrl+C sai dos logs; use -Parar para encerrar tudo).'
    docker logs -f --tail 5 waca-api
}
