param([string]$ApiUrl = 'http://10.0.2.2:5088')
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$bundledNode = Join-Path $env:USERPROFILE '.cache/codex-runtimes/codex-primary-runtime/dependencies/node/bin/node.exe'
$nodePath = if (Test-Path -LiteralPath $bundledNode) { $bundledNode } else { (Get-Command node).Source }
$nodeMajor = [int]((& $nodePath --version).TrimStart('v').Split('.')[0])
if ($nodeMajor -lt 22) { throw 'Mobile requires Node 22.13+ or 24.3+.' }
$npmCommand = (Get-Command npm.cmd -ErrorAction SilentlyContinue).Source
if (-not $npmCommand) { throw 'npm.cmd not found.' }
$npmCli = Join-Path (Split-Path -Parent $npmCommand) 'node_modules/npm/bin/npm-cli.js'
if (-not (Test-Path -LiteralPath $npmCli)) { throw 'npm CLI not found.' }
$env:PATH = (Split-Path -Parent $nodePath) + ';' + $env:PATH
$env:EXPO_PUBLIC_API_URL = $ApiUrl
Push-Location (Join-Path $repoRoot 'mobile')
try {
    if (-not (Test-Path -LiteralPath 'node_modules/expo/package.json')) {
        & $nodePath $npmCli ci
        if ($LASTEXITCODE -ne 0) { throw 'npm ci failed.' }
    }
    & $nodePath $npmCli run android
    if ($LASTEXITCODE -ne 0) { throw 'Expo failed.' }
} finally { Pop-Location }
