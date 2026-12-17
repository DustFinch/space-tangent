# SPDX-License-Identifier: GPL-2.0-or-later
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Godot)
$ErrorActionPreference = 'Stop'
if (!$IsWindows -or $env:GITHUB_ACTIONS -ne 'true') { throw 'Use this installer on a Windows GitHub runner.' }

# Only unpack the two official x86-64 Windows templates into the disposable runner profile.
$templates = Join-Path $env:APPDATA 'Godot/export_templates/4.7.2.stable.mono'
$null = New-Item -ItemType Directory -Path $templates
$archive = Join-Path $env:RUNNER_TEMP 'godot-templates.tpz'
$url = 'https://github.com/godotengine/godot-builds/releases/download/4.7.2-stable/Godot_v4.7.2-stable_mono_export_templates.tpz'
curl.exe --fail --location --retry 3 --silent --show-error --output $archive $url
if ($LASTEXITCODE -ne 0 -or (Get-FileHash $archive -Algorithm SHA512).Hash -ne
    'bb5c41d72370ed743660361f6228006f808ab04ca33abdc545d740b044f3fe057f32ae8cb7873a1bc86ddcd82ae683b9f6dfdfe4179852f2c0f1acde2ff6bd5a') {
    throw 'Windows template download or SHA-512 verification failed.'
}
$zip = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    foreach ($name in 'windows_release_x86_64.exe', 'windows_release_x86_64_console.exe', 'version.txt') {
        $entry = $zip.GetEntry("templates/$name")
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $templates $name))
    }
} finally {
    $zip.Dispose()
}

$dest = Join-Path $env:RUNNER_TEMP 'windows-rc'
& "$PSScriptRoot/../release/package-windows.ps1" -Godot $Godot -OutputDirectory $dest
$package = @(Get-ChildItem -LiteralPath $dest -Filter '*.zip')
if ($package.Count -ne 1) { throw 'Expected a single release archive.' }
$test = Join-Path $env:RUNNER_TEMP 'extracted-rc'
[IO.Compression.ZipFile]::ExtractToDirectory($package[0].FullName, $test)
Get-ChildItem Env:SPACETANGENT_* | Remove-Item
$env:SPACETANGENT_HIPS_OFFLINE = '1'
foreach ($language in 'en', 'ru') {
    $log = Join-Path $dest "package-$language.log"
    & "$test/SpaceTangent.console.exe" --headless --language $language --log-file $log --quit-after 900 -- --smoke-startup
    if ($LASTEXITCODE -ne 0 -or !(Select-String -Quiet -LiteralPath $log -Pattern 'SpaceTangent world ready: DE440') -or
        (Select-String -Quiet -LiteralPath $log -Pattern '^ERROR:|SCRIPT ERROR|SHADER ERROR')) {
        throw "Exported $language startup failed."
    }
}
