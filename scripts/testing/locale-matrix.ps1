# SPDX-License-Identifier: GPL-2.0-or-later
# Run in a fresh checkout with the same pinned inputs as the gallery and satellite probes.
param(
    [Parameter(Mandatory)][string]$DataProfile,
    [Parameter(Mandatory)][string]$Godot,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string[]]$Languages
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'runner-paths.ps1')
if (-not $IsWindows) { throw 'The locale matrix needs the isolated Windows desktop runner.' }
$catalog = Join-Path $PSScriptRoot '../../src/SpaceTangent.Application/Localization/interface'
$codes = @(Get-ChildItem -LiteralPath $catalog -Filter '*.json' -File | Sort-Object Name | ForEach-Object BaseName)
if ($codes.Count -ne 25) { throw 'Incomplete release locale inventory.' }
if (-not $Languages) { $Languages = $codes }
if (@($Languages | Sort-Object -Unique).Count -ne $Languages.Count) { throw 'Duplicate locale.' }
foreach ($language in $Languages) {
    if ($language -cnotin $codes -or $language -cnotmatch '^[a-z]{2}(-[A-Za-z0-9]{2,4})?$') { throw 'Unknown locale.' }
}
$root = Resolve-Input $OutputDirectory
if (Test-Path -LiteralPath $root) { throw 'Use an empty destination that does not exist yet.' }
[IO.Directory]::CreateDirectory($root) | Out-Null
$results = @()
$built = $false
foreach ($language in $Languages) {
    $out = Join-Path $root $language
    $controls = Join-Path $root "$language.json"
    $shots = Join-Path $out 'captures'
    @{ SPACETANGENT_LANGUAGE_SMOKE=$language; SPACETANGENT_JOURNEY_CAPTURE=$shots } |
        ConvertTo-Json | Set-Content -LiteralPath $controls -Encoding utf8
    $parameters = @{
        Scene='res://tests/WorkspaceInputSmoke.tscn'; ProbeOptions=$controls; Language=$language
        SuccessMarker="SpaceTangent language input smoke passed $language ·"
        Godot=$Godot; DataProfile=$DataProfile; OutputDirectory=$out; TimeoutSeconds=600
        Render=$true; IsolatedDesktop=$true; SkipBuild=$built
    }
    try {
        & (Join-Path $PSScriptRoot 'godot-probe-coverage.ps1') @parameters *> (Join-Path $root "$language.log")
        $built = $true
        $log = Get-Content -LiteralPath (Join-Path $out 'godot.log') -Raw
        if ($log -match '(?m)^ERROR:|SCRIPT ERROR|SHADER ERROR') { throw 'Engine diagnostic.' }
        $routes = @([regex]::Matches($log, "(?m)^Localized route $language (\w+) rendered and sampled\.") |
            ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
        $sizes = @([regex]::Matches($log, "(?m)^Localized pages $language (\d+x\d+ \d+%): Search,Layers,Location,Time,Events,Eclipses,Bookmarks,AddOns,Settings,Help") |
            ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
        if ($routes.Count -ne 7 -or $sizes.Count -lt 3) { throw 'Incomplete page or journey evidence.' }
        foreach ($route in $routes) {
            if ((Get-Item -LiteralPath (Join-Path $shots "player-$route.png")).Length -eq 0) { throw "Missing $route." }
        }
        $results += @{ code=$language; status='passed'; routes=$routes; sizes=$sizes; pages=10
            coverage=(Get-FileHash -LiteralPath (Join-Path $out 'coverage.xml')).Hash }
        Write-Output "Passed $language with $($sizes.Count) sizes and seven midpoint samples."
    } catch {
        $results += @{ code=$language; status='failed'; reason=$_.Exception.Message }
        Write-Warning "Failed $language. $($_.Exception.Message)"
    }
    ConvertTo-Json -InputObject $results -Depth 6 | Set-Content -LiteralPath (Join-Path $root 'results.json')
}
if ($results | Where-Object status -ne 'passed') { throw 'Locale matrix failed. See results.json.' }
