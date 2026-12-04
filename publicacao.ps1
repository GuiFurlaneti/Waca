# Prepara e mantem a publicacao do beta (Render + Neon). Os segredos ficam FORA do repositorio.
#   .\publicacao.ps1 -Acao Preparar   gera chave e certificado e pergunta o endereco do banco do Neon
#   .\publicacao.ps1 -Acao Banco      cria ou atualiza as tabelas no banco publicado
#   .\publicacao.ps1 -Acao Admin      cria o usuario 'admin' no banco publicado (base vazia)
#   .\publicacao.ps1 -Acao Backup     grava uma copia completa do banco publicado
param(
    [Parameter(Mandatory)][ValidateSet('Preparar', 'Banco', 'Admin', 'Backup')][string]$Acao,
    [string]$Pasta = (Join-Path $env:LOCALAPPDATA 'Waca\producao')
)
$ErrorActionPreference = 'Stop'
$arquivo = Join-Path $Pasta 'render-variaveis.env'

function New-Segredo([int]$bytes) {
    $dados = New-Object byte[] $bytes
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($dados)
    [Convert]::ToBase64String($dados)
}

function Read-Oculto([string]$pergunta) {
    $seguro = Read-Host $pergunta -AsSecureString
    [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($seguro))
}

# O Neon entrega um endereco postgresql://; a aplicacao usa o formato chave=valor.
function ConvertTo-Conexao([string]$endereco) {
    if ($endereco -notmatch '^postgres(ql)?://([^:]+):([^@]+)@([^/:?]+)(:(\d+))?/([^?]+)') { throw 'Endereco invalido. Copie o que comeca com postgresql://' }
    $porta = if ($Matches[6]) { $Matches[6] } else { '5432' }
    $usuario = [Uri]::UnescapeDataString($Matches[2]); $senha = [Uri]::UnescapeDataString($Matches[3])
    $modo = if ($Matches[4] -in 'localhost', 'host.docker.internal') { 'Prefer' } else { 'Require' }
    "Host=$($Matches[4]);Port=$porta;Database=$($Matches[7]);Username=$usuario;Password=$senha;SSL Mode=$modo"
}

if ($Acao -eq 'Preparar') {
    if (Test-Path $arquivo) { throw "$arquivo ja existe. Trocar a chave impediria todos os logins; nada foi alterado." }
    $conexao = ConvertTo-Conexao (Read-Oculto 'Cole o endereco do Neon (postgresql://..., conexao direta, sem pooler)')
    $host_ = Read-Host 'Endereco publico do app no Render, sem https:// (ex.: waca-beta.onrender.com)'
    New-Item -ItemType Directory -Force $Pasta | Out-Null
    $senhaDoCertificado = New-Segredo 24
    $rsa = [Security.Cryptography.RSA]::Create(3072)
    $pedido = New-Object Security.Cryptography.X509Certificates.CertificateRequest('CN=waca-protecao', $rsa, [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $certificado = $pedido.CreateSelfSigned([DateTimeOffset]::UtcNow.AddDays(-1), [DateTimeOffset]::UtcNow.AddYears(10))
    $pfx = [Convert]::ToBase64String($certificado.Export([Security.Cryptography.X509Certificates.X509ContentType]::Pfx, $senhaDoCertificado))
    @(
        "ConnectionStrings__Identidade=$conexao"
        'Waca__Desafios__Chave__VersaoAtual=1'
        "Waca__Desafios__Chave__Chaves__1=$(New-Segredo 32)"
        "Waca__DataProtection__CertificadoBase64=$pfx"
        "Waca__DataProtection__SenhaDoCertificado=$senhaDoCertificado"
        "AllowedHosts=$host_"
    ) | Set-Content -Encoding ascii $arquivo
    Write-Host "Segredos gravados em $arquivo"
    Write-Host 'Guarde uma copia em local seguro: sem eles ninguem consegue entrar. Nao envie para o Git nem por mensagem.'
    exit 0
}

if (-not (Test-Path $arquivo)) { throw "Rode antes: .\publicacao.ps1 -Acao Preparar" }
$nomes = foreach ($linha in Get-Content $arquivo) {
    $nome, $valor = $linha -split '=', 2
    Set-Item "env:$nome" $valor
    $nome
}
# So os nomes vao para a linha de comando do docker; os valores ficam no ambiente.
$variaveis = $nomes | ForEach-Object { '-e'; $_ }

switch ($Acao) {
    'Banco' {
        docker run --rm @variaveis -v "${PSScriptRoot}:/src:ro" mcr.microsoft.com/dotnet/sdk:10.0 bash /src/scripts/migrar-no-conteiner.sh
    }
    'Admin' {
        # Ambiente de producao: assim a chave gerada no banco ja fica protegida pelo certificado.
        $terminal = if ([Console]::IsInputRedirected) { '-i' } else { '-it' }
        docker run --rm $terminal @variaveis -e ASPNETCORE_ENVIRONMENT=Production -e Logging__LogLevel__Default=Warning `
            -v "${PSScriptRoot}:/src:ro" mcr.microsoft.com/dotnet/sdk:10.0 bash /src/scripts/acesso-no-conteiner.sh provisionar-admin
    }
    'Backup' {
        $partes = @{}
        $env:ConnectionStrings__Identidade -split ';' | ForEach-Object { $c, $v = $_ -split '=', 2; $partes[$c] = $v }
        $env:PGHOST = $partes['Host']; $env:PGPORT = $partes['Port']; $env:PGDATABASE = $partes['Database']
        $env:PGUSER = $partes['Username']; $env:PGPASSWORD = $partes['Password']; $env:PGSSLMODE = $partes['SSL Mode'].ToLower()
        $destino = Join-Path $Pasta 'backups'
        New-Item -ItemType Directory -Force $destino | Out-Null
        $nomeDoBackup = "waca-$(Get-Date -Format 'yyyyMMdd-HHmmss').dump"
        docker run --rm -e PGHOST -e PGPORT -e PGDATABASE -e PGUSER -e PGPASSWORD -e PGSSLMODE -v "${destino}:/out" postgres:18 pg_dump -Fc -f "/out/$nomeDoBackup"
        if ($LASTEXITCODE -eq 0) { Write-Host "Backup: $(Join-Path $destino $nomeDoBackup)" }
    }
}
if ($LASTEXITCODE -ne 0) { throw "A acao $Acao falhou." }
