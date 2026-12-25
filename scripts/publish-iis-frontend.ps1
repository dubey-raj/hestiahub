[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$OutputPath,

    [switch]$SkipNpmInstall
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$frontend = Join-Path $root 'front-end'
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)

if (Test-Path -LiteralPath $output) {
    throw 'The output path already exists. Choose a new frontend package path.'
}

foreach ($name in @('.env', '.env.local', '.env.production', '.env.production.local')) {
    if (Test-Path -LiteralPath (Join-Path $frontend $name)) {
        throw "The frontend contains $name. Build from a clean workspace without environment files."
    }
}

$viteVariables = @(Get-ChildItem Env: | Where-Object { $_.Name -like 'VITE_*' })
$previousLocation = Get-Location

try {
    New-Item -ItemType Directory -Path $output | Out-Null
    foreach ($variable in $viteVariables) {
        Remove-Item -LiteralPath "Env:$($variable.Name)"
    }

    Set-Location $frontend
    if (-not $SkipNpmInstall) {
        & npm.cmd ci
        if ($LASTEXITCODE -ne 0) {
            throw 'Frontend dependency restore failed.'
        }
    }

    & npm.cmd run build -- --outDir $output --emptyOutDir
    if ($LASTEXITCODE -ne 0) {
        throw 'Frontend build failed.'
    }

    $required = @('index.html', 'assets')
    foreach ($item in $required) {
        if (-not (Test-Path -LiteralPath (Join-Path $output $item))) {
            throw "The frontend package is missing: $item"
        }
    }
    if (Test-Path -LiteralPath (Join-Path $output 'Web.config')) {
        throw 'The frontend package must not contain Web.config because the IIS API owns it.'
    }

    Write-Output "Published frontend package: $output"
    Write-Output 'Copy the package contents into the already-published API root without deleting Web.config or bin.'
}
finally {
    Set-Location $previousLocation
    foreach ($variable in $viteVariables) {
        Set-Item -LiteralPath "Env:$($variable.Name)" -Value $variable.Value
    }
}
