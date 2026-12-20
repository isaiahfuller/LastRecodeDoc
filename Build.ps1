#!/usr/bin/pwsh
$ErrorActionPreference = 'Stop'
$mods = $env:RELOADEDIIMODS
$envFile = Join-Path $PSScriptRoot '.env'

if ([string]::IsNullOrWhiteSpace($mods) -and (Test-Path -LiteralPath $envFile -PathType Leaf)) {
    foreach ($line in Get-Content -LiteralPath $envFile -Encoding UTF8) {
        if ($line -match '^\s*RELOADEDIIMODS\s*=\s*(.*)$') {
            $mods = $Matches[1].Trim()
            if ($mods -match '^(["''])(.*)\1$') {
                $mods = $Matches[2]
            }
            break
        }
    }
}

if ([string]::IsNullOrWhiteSpace($mods)) {
    throw 'Set RELOADEDIIMODS in the environment or copy .env.example to .env and enter your Reloaded-II Mods directory.'
}

# Pass the path only to this build, leaving the caller's environment unchanged.
dotnet build "$PSScriptRoot/LastRecodeDoc.csproj" -c Release "-p:RELOADEDIIMODS=$mods"
exit $LASTEXITCODE
