# Cria o administrador ou associa CPF e senha a uma conta existente do ambiente local.
# Uso: .\definir-acesso.ps1            (pergunta os dados no terminal; a senha nao aparece)
#      .\definir-acesso.ps1 -AdminInicial   (base vazia: cria o usuario 'admin' com senha temporaria)
#      .\definir-acesso.ps1 -Listar    (mostra as contas que ainda nao tem CPF)
param([switch]$Listar, [switch]$AdminInicial, [string]$Banco = 'waca_dev')

foreach ($n in 'Waca__Desafios__Chave__VersaoAtual', 'Waca__Desafios__Chave__Chaves__1', 'WACA_DEV_PG_PASSWORD') {
    $v = [Environment]::GetEnvironmentVariable($n, 'User')
    if (-not $v) { throw "Variavel $n ausente. Rode a configuracao inicial do ambiente." }
    Set-Item "env:$n" $v
}
$env:ConnectionStrings__Identidade = "Host=host.docker.internal;Port=5432;Database=$Banco;Username=postgres;Password=$env:WACA_DEV_PG_PASSWORD"
$comando = if ($AdminInicial) { 'provisionar-admin' } elseif ($Listar) { 'listar-sem-cpf' } else { 'definir-acesso' }
# As variaveis sao repassadas pelo nome, para os valores nao aparecerem na linha de comando.
docker run --rm -it -e ASPNETCORE_ENVIRONMENT=Development -e Logging__LogLevel__Default=Warning -e ConnectionStrings__Identidade `
    -e Waca__Desafios__Chave__VersaoAtual -e Waca__Desafios__Chave__Chaves__1 `
    -v "${PSScriptRoot}:/src:ro" mcr.microsoft.com/dotnet/sdk:10.0 bash /src/scripts/acesso-no-conteiner.sh $comando
