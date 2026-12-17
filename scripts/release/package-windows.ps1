# SPDX-License-Identifier: GPL-2.0-or-later
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Godot,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$Cache,
    [switch]$Offline
)
$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Use PowerShell 7 on Windows x64.' }
$engine = (Resolve-Path -LiteralPath $Godot).Path
if ($engine -notlike '*_console.exe' -or (& $engine --version) -notmatch '^4\.7\.2\.stable\.mono\.') {
    throw 'Select the Godot 4.7.2 .NET console executable.'
}
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$destination = [IO.Path]::GetFullPath($OutputDirectory, (Get-Location).Path)
if (!$Cache) { $Cache = Join-Path $root '.ci/public-cache' }
$Cache = [IO.Path]::GetFullPath($Cache, (Get-Location).Path)
function Assert-Step([string]$step) {
    if ($LASTEXITCODE -ne 0) { throw "$step failed ($LASTEXITCODE)." }
}
function Assert-CleanCheckout {
    $changed = git status --porcelain --ignore-submodules=none
    Assert-Step 'Reading source status'
    if ($changed) { throw "Package a clean checkout. Changed files: $changed" }
}
Push-Location $root
try {
    Assert-CleanCheckout
    $app = git rev-parse HEAD
    Assert-Step 'Application revision'
    $core = git rev-parse HEAD:deps/space-tangent-core
    Assert-Step 'Pinned core revision'
    if ((git -C deps/space-tangent-core rev-parse HEAD) -ne $core) { throw 'Initialize the pinned core submodule.' }

    $project = Join-Path $root 'src/SpaceTangent.Godot'
    $csproj = Join-Path $project 'SpaceTangent.Godot.csproj'
    [xml]$props = Get-Content -Raw 'Directory.Build.props'
    $version = $props.Project.PropertyGroup.Version
    $numeric = $props.Project.PropertyGroup.FileVersion
    if ($version -notmatch '^\d+\.\d+\.\d+(-rc\.\d+)?$' -or
        (Get-Content "$project/project.godot") -cnotcontains "config/version=`"$version`"") {
        throw 'Godot and .NET versions must match.'
    }
    # New directories prevent unrelated data, development scripts or old DLLs from leaking into the archive.
    $null = New-Item -ItemType Directory -Path $destination
    $stage = (New-Item -ItemType Directory -Path "$destination/Windows").FullName
    $zip = Join-Path $destination "SpaceTangent-$version-win-x64.zip"
    $exe = Join-Path $stage 'SpaceTangent.exe'

    dotnet restore $csproj --locked-mode
    Assert-Step 'Editor restore'
    dotnet build $csproj --no-restore
    Assert-Step 'Editor build'
    & $engine --headless --path $project --editor --import --quit
    Assert-Step 'Resource import'
    dotnet restore $csproj -p:Configuration=ExportRelease -r win-x64 --locked-mode
    Assert-Step 'Windows restore'
    dotnet build $csproj -c ExportRelease -r win-x64 --no-restore
    Assert-Step 'Windows build'
    $log = Join-Path $destination 'export.log'
    & $engine --headless --path $project --export-release 'Windows Desktop' $exe --quit 2>&1 | Tee-Object -FilePath $log
    Assert-Step 'Windows export'
    if (Select-String -Quiet -LiteralPath $log -Pattern '(?i)\b(ERROR|WARNING):') {
        throw 'The Windows export reported errors or warnings.'
    }
    $info = (Get-Item -LiteralPath $exe).VersionInfo
    if ($info.FileVersion -ne $numeric -or $info.ProductVersion -ne $numeric) {
        throw "Unexpected Windows versions: $($info.FileVersion) / $($info.ProductVersion)."
    }
    $options = @('--cache', $Cache, '--output', "$stage/data")
    if ($Offline) { $options += '--offline' }
    python -B scripts/data/public_data.py @options
    Assert-Step 'Verified public data'
    Assert-CleanCheckout
    if ((git rev-parse HEAD) -ne $app) { throw 'Source revision changed during export.' }
    # The assembler writes COPYING.txt, THIRD_PARTY_NOTICES.txt and licenses/ from release/credits.json.
    python -B scripts/release/pack_windows.py --stage $stage --archive $zip --version $version --app $app --core $core
    Assert-Step 'Archive verification'
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
    "$hash  $([IO.Path]::GetFileName($zip))" | Set-Content -Encoding ascii "$zip.sha256"
} finally {
    Pop-Location
}
