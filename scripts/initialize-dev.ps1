$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$local = Join-Path $repoRoot 'backend/Expense.Api/appsettings.Development.local.json'
if (-not (Test-Path -LiteralPath $local)) {
    $key = [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
    @{ Jwt = @{ Key = $key } } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $local -Encoding utf8
    Write-Host 'Created local development JWT configuration.'
}
