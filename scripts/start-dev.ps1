param([int]$Port = 5088)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'initialize-dev.ps1')
$dotnetPath = Join-Path $repoRoot 'work/tooling/dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnetPath)) { $dotnetPath = (Get-Command dotnet).Source }
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ROOT = Split-Path -Parent $dotnetPath
Push-Location (Join-Path $repoRoot 'backend/Expense.Api')
try {
    & $dotnetPath run --urls "http://127.0.0.1:$Port"
} finally {
    Pop-Location
}
