[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$OutputPath,

    [switch]$SkipNpmInstall
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$frontend = Join-Path $root 'front-end'
$project = Join-Path $root 'backend\SmartSocietynet48.Api\SmartSocietynet48.Api.csproj'
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)

if (Test-Path -LiteralPath $output) {
    throw 'The output path already exists. Choose a new release path.'
}

foreach ($name in @('.env', '.env.local', '.env.production', '.env.production.local')) {
    if (Test-Path -LiteralPath (Join-Path $frontend $name)) {
        throw "The frontend contains $name. Build from a clean workspace without environment files."
    }
}

$stage = Join-Path ([System.IO.Path]::GetTempPath()) "smartsociety-net48-publish-$([guid]::NewGuid().ToString('N'))"
$frontendBuild = Join-Path $stage 'frontend'
$viteVariables = @(Get-ChildItem Env: | Where-Object { $_.Name -like 'VITE_*' })
$previousLocation = Get-Location

try {
    New-Item -ItemType Directory -Path $stage | Out-Null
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

    & npm.cmd run build -- --outDir $frontendBuild --emptyOutDir
    if ($LASTEXITCODE -ne 0) {
        throw 'Frontend build failed.'
    }

    & msbuild.exe $project `
        -restore `
        -p:Configuration=Release `
        -p:DeployOnBuild=true `
        -p:PublishProfile=Compatibility `
        "-p:PublishUrl=$output\" `
        "-p:PublishDir=$output\" `
        -p:DeleteExistingFiles=true
    if ($LASTEXITCODE -ne 0) {
        throw 'net48 API publish failed. The incomplete output must not be deployed.'
    }

    $webConfig = Join-Path $output 'Web.config'
    $apiAssembly = Join-Path $output 'bin\SmartSocietynet48.Api.dll'
    if (-not (Test-Path -LiteralPath $webConfig) -or
        -not (Test-Path -LiteralPath $apiAssembly)) {
        throw 'The net48 API publish output is incomplete.'
    }

    if (Test-Path -LiteralPath (Join-Path $output 'index.html')) {
        throw 'The API publish unexpectedly contains index.html. Review the output before combining frontend assets.'
    }

    Get-ChildItem -LiteralPath $frontendBuild -Force |
        Copy-Item -Destination $output -Recurse -Force

    $required = @(
        (Join-Path $output 'index.html'),
        (Join-Path $output 'Web.config'),
        (Join-Path $output 'Global.asax'),
        (Join-Path $output 'bin\SmartSocietynet48.Api.dll')
    )
    foreach ($path in $required) {
        if (-not (Test-Path -LiteralPath $path)) {
            throw "The combined IIS release is missing: $path"
        }
    }

    Write-Output "Published combined IIS application: $output"
}
finally {
    Set-Location $previousLocation
    foreach ($variable in $viteVariables) {
        Set-Item -LiteralPath "Env:$($variable.Name)" -Value $variable.Value
    }
    if (Test-Path -LiteralPath $stage) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
