# Cadastra e autoriza uma conta no banco local (beta: nao ha cadastro publico).
# Uso: .\scripts\cadastrar-usuario.ps1 -Email pessoa@exemplo.com
# Desativar uma conta: .\scripts\cadastrar-usuario.ps1 -Email pessoa@exemplo.com -Desativar
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}$')][string]$Email,
    [switch]$Desativar
)

$id = [guid]::NewGuid()
if ($Desativar) {
    $sql = @"
UPDATE identidade."AspNetUsers" SET "Estado" = 'Desativada', "SecurityStamp" = '$([guid]::NewGuid().ToString('N'))'
WHERE "NormalizedEmail" = upper(:'email');
"@
} else {
    $sql = @"
INSERT INTO identidade."AspNetUsers"
  ("Id", "Estado", "UserName", "NormalizedUserName", "Email", "NormalizedEmail", "EmailConfirmed",
   "SecurityStamp", "ConcurrencyStamp", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
VALUES
  ('$id', 'Ativa', '$($id.ToString('N'))', '$($id.ToString('N').ToUpperInvariant())', lower(:'email'), upper(:'email'), true,
   '$([guid]::NewGuid().ToString('N').ToUpperInvariant())', '$([guid]::NewGuid())', false, false, true, 0)
ON CONFLICT ("NormalizedEmail") DO UPDATE SET "Estado" = 'Ativa';
"@
}

# O e-mail vai como variavel do psql (:'email'), que faz o escape; o formato tambem e validado acima.
$sql | docker exec -i waca-pg psql -U postgres -d waca_dev -v ON_ERROR_STOP=1 -v "email=$Email"
if ($LASTEXITCODE -ne 0) { throw 'Nao foi possivel atualizar a conta. O banco esta no ar? (.\iniciar-waca.ps1)' }
