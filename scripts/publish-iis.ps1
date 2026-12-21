[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $OutputPath
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$frontend = Join-Path $root 'front-end'
$project = Join-Path $root 'backend\SmartSociety.Api\SmartSociety.Api.csproj'
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)

if (Test-Path -LiteralPath $output) {
    throw 'The output path already exists. Choose a new, empty release path.'
}

foreach ($name in @('.env', '.env.local', '.env.production', '.env.production.local')) {
    if (Test-Path -LiteralPath (Join-Path $frontend $name)) {
        throw "The frontend contains $name. Build from a clean workspace without environment files."
    }
}

$stage = Join-Path ([System.IO.Path]::GetTempPath()) "smartsociety-publish-$([guid]::NewGuid().ToString('N'))"
$viteVariables = @(Get-ChildItem Env: | Where-Object { $_.Name -like 'VITE_*' })
$previousLocation = Get-Location

try {
    New-Item -ItemType Directory -Path $stage | Out-Null
    foreach ($variable in $viteVariables) {
        Remove-Item -LiteralPath "Env:$($variable.Name)"
    }

    Set-Location $frontend
    & npm.cmd run build -- --outDir (Join-Path $stage 'frontend') --emptyOutDir
    if ($LASTEXITCODE -ne 0) {
        throw 'Frontend build failed. Restore dependencies from the lockfile in a clean build workspace.'
    }

    & dotnet publish $project --configuration Release --no-restore --output $output
    if ($LASTEXITCODE -ne 0) {
        throw 'Backend publish failed. The incomplete output must not be deployed.'
    }

    if (Get-ChildItem -LiteralPath $output -Filter 'appsettings*.json' -File -Recurse) {
        throw 'The publish output contains application settings and must not be deployed.'
    }

    $webRoot = Join-Path $output 'wwwroot'
    if (Test-Path -LiteralPath $webRoot) {
        throw 'The publish output already contains a web root. Review it before combining frontend assets.'
    }
    Move-Item -LiteralPath (Join-Path $stage 'frontend') -Destination $webRoot
    Write-Output "Published application: $output"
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
