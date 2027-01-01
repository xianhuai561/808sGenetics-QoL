param(
    [string]$GameDir = ''
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($GameDir)) {
    $candidates = @(
        'C:\Program Files (x86)\Steam\steamapps\common\808s&Genetics',
        'D:\SteamLibrary\steamapps\common\808s&Genetics',
        'E:\SteamLibrary\steamapps\common\808s&Genetics'
    )
    foreach ($c in $candidates) {
        if (Test-Path (Join-Path $c '808s&Genetics.exe')) {
            $GameDir = $c
            break
        }
    }
}

if ([string]::IsNullOrWhiteSpace($GameDir) -or -not (Test-Path $GameDir)) {
    throw "Game directory not found. Pass it explicitly: .\build.ps1 -GameDir 'D:\SteamLibrary\steamapps\common\808s&Genetics'"
}

$managed = Join-Path $GameDir '808s&Genetics_Data\Managed'
$bepCore = Join-Path $GameDir 'BepInEx\core'
$plugins = Join-Path $GameDir 'BepInEx\plugins'
$src = Join-Path $PSScriptRoot 'GeneticsQoLPlugin.cs'
$outDll = Join-Path $PSScriptRoot 'GeneticsQoL.dll'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path $bepCore)) {
    throw "BepInEx 5 core folder not found at $bepCore. Install BepInEx 5.4.x (win_x64) first."
}

$refs = @(
    (Join-Path $bepCore 'BepInEx.dll'),
    (Join-Path $bepCore '0Harmony.dll'),
    (Join-Path $managed 'Assembly-CSharp.dll'),
    (Join-Path $managed 'UnityEngine.dll'),
    (Join-Path $managed 'UnityEngine.CoreModule.dll'),
    (Join-Path $managed 'UnityEngine.UI.dll'),
    (Join-Path $managed 'UnityEngine.UIModule.dll'),
    (Join-Path $managed 'UnityEngine.AudioModule.dll'),
    (Join-Path $managed 'UnityEngine.InputLegacyModule.dll'),
    (Join-Path $managed 'UnityEngine.TextRenderingModule.dll'),
    (Join-Path $managed 'UnityEngine.IMGUIModule.dll'),
    (Join-Path $managed 'mscorlib.dll'),
    (Join-Path $managed 'netstandard.dll'),
    (Join-Path $managed 'System.dll'),
    (Join-Path $managed 'System.Core.dll')
)

$args = @(
    '/target:library',
    '/optimize+',
    '/nostdlib+',
    '/noconfig',
    '/utf8output',
    "/out:$outDll"
)
foreach ($r in $refs) {
    $args += "/r:$r"
}
$args += $src

Write-Output "Compiling $src ..."
& $csc @args
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}

New-Item -ItemType Directory -Force -Path $plugins | Out-Null
$dest = Join-Path $plugins 'GeneticsQoL.dll'
Copy-Item -Path $outDll -Destination $dest -Force
Write-Output ("Installed: $dest (" + (Get-Item $dest).Length + " bytes)")
