# SPDX-License-Identifier: GPL-2.0-or-later
param(
    [ValidateSet('en', 'ru')][string]$Language = 'en',
    [string]$Godot,
    [string]$ResultsDirectory
)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../../src/SpaceTangent.Godot'
$checkout = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('SpaceTangent-CI-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch) | Out-Null
if ($Godot) {
    $engine = (Resolve-Path -LiteralPath $Godot).Path
    if ((& $engine --version) -notmatch '^4\.7\.2\.stable\.mono\.') { throw 'Expected Godot 4.7.2 .NET.' }
} else {
    $platform = if ($IsWindows) { 'win64' } else { 'linux_x86_64' }
    $expected = if ($IsWindows) { 'a2a48473a7414c5f19fab690518caebb738c09ef9601f6bd2388676a7f53b3c0' }
        else { '129f82db7bafd54ae14bb5bb284041c73860e8c7a009a3a026ca5e946cbff247' }
    $archive = Join-Path $scratch 'godot.zip'
    Invoke-WebRequest "https://github.com/godotengine/godot-builds/releases/download/4.7.2-stable/Godot_v4.7.2-stable_mono_$platform.zip" -OutFile $archive
    if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expected) {
        throw 'Godot archive SHA-256 mismatch.'
    }
    Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $scratch 'engine')
    $pattern = if ($IsWindows) { '*mono_win64_console.exe' } else { '*mono_linux.x86_64' }
    $executables = @(Get-ChildItem -LiteralPath (Join-Path $scratch 'engine') -Recurse -File -Filter $pattern)
    if ($executables.Count -ne 1) { throw 'Expected one Godot executable.' }
    $engine = $executables[0].FullName
    if (-not $IsWindows) { & chmod +x $engine; if ($LASTEXITCODE -ne 0) { throw 'Could not mark Godot executable.' } }
}
if ($env:GITHUB_OUTPUT) { "engine=$engine" | Add-Content -LiteralPath $env:GITHUB_OUTPUT -Encoding utf8 }
$data = Join-Path $checkout '.ci'
[IO.Directory]::CreateDirectory($data) | Out-Null
if (-not $ResultsDirectory) { $ResultsDirectory = $data }
$de440 = Join-Path $data 'de440.440'
if (-not (Test-Path -LiteralPath $de440)) {
    Invoke-WebRequest 'https://ssd.jpl.nasa.gov/ftp/eph/planets/Linux/de440/linux_p1550p2650.440' -OutFile $de440
}
if ((Get-FileHash -LiteralPath $de440 -Algorithm SHA256).Hash.ToLowerInvariant() -ne
    '29915576d0a6555766b99485ac3056ee415e86df4fce282611c31afb329ad062') { throw 'DE440 SHA-256 mismatch.' }
$env:SPACETANGENT_DE440 = $de440
$env:SPACETANGENT_REQUIRE_SIMULATION = '1'
$env:SPACETANGENT_HIPS_OFFLINE = '1'
$env:SPACETANGENT_SETTINGS_PATH = Join-Path $scratch 'settings.txt'
$env:SPACETANGENT_ADDONS_SETTINGS_PATH = Join-Path $scratch 'addons.json'
$env:SPACETANGENT_BOOKMARKS_PATH = Join-Path $scratch 'bookmarks.json'
$env:SPACETANGENT_STARTUP_WORKSPACE = ''
& $engine --headless --language $Language --path $project --editor --import --quit
if ($LASTEXITCODE -ne 0) { throw 'Godot import failed.' }
$log = Join-Path $scratch 'bootstrap.log'
$env:SPACETANGENT_LAYOUT_SMOKE = '1'
try {
    & $engine --headless --language $Language --path $project res://tests/BootstrapSmoke.tscn --log-file $log
    if ($LASTEXITCODE -ne 0) { throw 'Bootstrap smoke failed.' }
} finally { Remove-Item Env:SPACETANGENT_LAYOUT_SMOKE }
$output = Get-Content -LiteralPath $log -Raw
if ($output -notmatch 'SpaceTangent locale layouts and expanded help passed' -or
    $output -notmatch 'SpaceTangent world ready: DE440' -or $output -notmatch 'SpaceTangent bootstrap smoke passed' -or
    $output -match '(?m)^ERROR:|SCRIPT ERROR|SHADER ERROR') { throw 'The smoke did not prove a clean simulation startup.' }
Write-Output 'Public-data Godot startup passed.'
try {
    foreach ($case in @('missing', 'corrupt')) {
        $env:SPACETANGENT_DE440 = Join-Path $scratch "$case.440"
        if ($case -eq 'corrupt') { Set-Content -LiteralPath $env:SPACETANGENT_DE440 -Value 'invalid' }
        foreach ($mode in @('--startup-exit', '--smoke-startup')) {
            # A timeout returns zero and cannot be mistaken for an intentional refusal.
            $failure = & $engine --headless --language $Language --path $project --quit-after 600 -- $mode 2>&1
            if ($LASTEXITCODE -ne 1 -or ($failure -join " ") -notmatch 'SpaceTangent startup refused:') {
                throw "Expected an explicit launch failure for $mode with $case DE440."
            }
        }
    }
}
finally { $env:SPACETANGENT_DE440 = $de440 }
foreach ($duration in @('NaN', 'Infinity', '0.05', '601')) {
    $movieLog = Join-Path $scratch ('invalid-movie-' + $duration + '.log')
    & $engine --headless --language $Language --path $project res://tests/StartupCommandProbe.tscn --log-file $movieLog -- --startup-movie $duration --startup-exit
    if ($LASTEXITCODE -ne 1 -or (Get-Content -LiteralPath $movieLog -Raw) -notmatch 'Movie duration must be') {
        throw "The startup command did not reject invalid movie duration: $duration"
    }
}
Write-Output 'Public-data startup movie duration refusals passed.'
& python (Join-Path $checkout 'scripts/testing/startup_place_suite.py') --godot $engine --language $Language --project $project --de440 $de440 `
    --output (Join-Path $ResultsDirectory 'startup-places')
if ($LASTEXITCODE -ne 0) { throw 'Startup preference isolation suite failed.' }
& (Join-Path $PSScriptRoot 'godot-coverage.ps1') -Godot $engine -Language $Language -De440 $de440 `
    -OutputDirectory (Join-Path $ResultsDirectory 'godot-coverage') -SkipBuild
# Expected native refusals must not become the enclosing GitHub step's exit status.
exit 0
