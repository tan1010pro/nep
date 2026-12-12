$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$dotnetPath = Join-Path $repoRoot 'work/tooling/dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnetPath)) { $dotnetPath = (Get-Command dotnet).Source }
& $dotnetPath build (Join-Path $repoRoot 'backend/Expense.sln') --nologo
if ($LASTEXITCODE -ne 0) { throw 'Backend build failed.' }
