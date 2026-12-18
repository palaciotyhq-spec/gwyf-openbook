param(
    [string]$GameDir = $env:GWYF_GAME_DIR,
    [string]$Dotnet = ''
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

function Resolve-GameDir([string]$hint) {
    $candidates = @()
    if ($hint) { $candidates += $hint }
    $default = 'Gamble With Your Friends'
    # 1) Steam libraries recorded in the registry and libraryfolders.vdf
    $steam = $null
    foreach ($k in @('HKCU:\Software\Valve\Steam','HKLM:\SOFTWARE\WOW6432Node\Valve\Steam','HKLM:\SOFTWARE\Valve\Steam')) {
        try { $steam = (Get-ItemProperty -Path $k -ErrorAction Stop).SteamPath; if ($steam) { break } } catch { }
    }
    if ($steam) {
        $candidates += (Join-Path $steam ('steamapps\common\' + $default))
        $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) {
            foreach ($m in [regex]::Matches((Get-Content -Raw -LiteralPath $vdf), '"path"\s+"([^"]+)"')) {
                $lib = $m.Groups[1].Value -replace '\\\\','\'
                $candidates += (Join-Path $lib ('steamapps\common\' + $default))
            }
        }
    }
    # 2) common drive letters
    foreach ($d in @('C','D','E','F','G')) { $candidates += ($d + ':\SteamLibrary\steamapps\common\' + $default) }
    $seen = @{}
    foreach ($c in $candidates) {
        if (-not $c) { continue }
        try { $full = [System.IO.Path]::GetFullPath($c) } catch { continue }
        if ($seen.ContainsKey($full)) { continue }
        $seen[$full] = $true
        if (Test-Path -LiteralPath (Join-Path $full 'Gamble With Your Friends_Data\Managed\Assembly-CSharp.dll')) { return $full }
    }
    return $null
}

$g = Resolve-GameDir $GameDir
if (-not $g) {
    Write-Error 'Game folder not found. Pass -GameDir "<path to Gamble With Your Friends>" or set GWYF_GAME_DIR.'
    exit 1
}
$m = Join-Path $g 'Gamble With Your Friends_Data\Managed'
$c = Join-Path $g 'BepInEx\core'
if (-not (Test-Path -LiteralPath (Join-Path $m 'Assembly-CSharp.dll'))) { Write-Error "Assembly-CSharp.dll not found under: $m"; exit 1 }
if (-not (Test-Path -LiteralPath (Join-Path $c 'BepInEx.dll'))) { Write-Error "BepInEx not found under: $c (install BepInEx 5 x64 first)"; exit 1 }

$refs = @('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.IMGUIModule.dll','UnityEngine.InputLegacyModule.dll','UnityEngine.TextRenderingModule.dll','UnityEngine.UI.dll','UnityEngine.UIModule.dll','Unity.InputSystem.dll','UnityEngine.JSONSerializeModule.dll','Assembly-CSharp.dll','Mirror.dll')

if (-not $Dotnet) {
    # Prefer a dotnet.exe that actually ships an SDK with Roslyn (x64 host first, then x86, then PATH).
    $probe = @(
        (Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'dotnet\dotnet.exe'),
        (Get-Command dotnet -ErrorAction SilentlyContinue).Source
    ) | Where-Object { $_ -and (Test-Path -LiteralPath $_) }
    $dotnetExe = $null
    foreach ($p in $probe) {
        $sdkDir = Join-Path (Split-Path -Parent $p) 'sdk'
        if (Test-Path -LiteralPath $sdkDir) {
            $hasCsc = Get-ChildItem -LiteralPath $sdkDir -Directory -ErrorAction SilentlyContinue | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'Roslyn\bincore\csc.dll') } | Select-Object -First 1
            if ($hasCsc) { $dotnetExe = $p; break }
        }
    }
    if (-not $dotnetExe) { $dotnetExe = $probe | Select-Object -First 1 }
    if (-not $dotnetExe) { Write-Error 'dotnet not found. Install the .NET SDK and pass -Dotnet <path to dotnet.exe> if needed.'; exit 1 }
} else { $dotnetExe = $Dotnet }

# csc.dll ships with the .NET SDK; choose the installed SDK version (prefer the one behind `dotnet --version`, else newest).
$csc = $null
$dotnetHome = Split-Path -Parent $dotnetExe
$sdkRoot = Join-Path $dotnetHome 'sdk'
$sdkCandidates = @()
try { $ver = (& $dotnetExe --version 2>$null | Select-Object -First 1); if ($ver) { $sdkCandidates += $ver.Trim() } } catch { }
if (Test-Path -LiteralPath $sdkRoot) {
    $sdkCandidates += (Get-ChildItem -LiteralPath $sdkRoot -Directory | Sort-Object Name -Descending | ForEach-Object { $_.Name })
}
foreach ($v in $sdkCandidates) {
    $p = Join-Path $sdkRoot (Join-Path $v 'Roslyn\bincore\csc.dll')
    if (Test-Path -LiteralPath $p) { $csc = $p; break }
}
if (-not $csc) { Write-Error "csc.dll not found under $sdkRoot (need a .NET SDK with Roslyn, e.g. 8.0+). Or set -Dotnet to a dotnet.exe from such an SDK."; exit 1 }

$out = Join-Path $root 'OpenBook.dll'
$args2 = @('-nologo','-target:library','-langversion:9','-nostdlib+','-nowarn:0618,0219,0169,0168,0649',('-out:' + $out))
foreach ($r in $refs) {
    $p = Join-Path $m $r
    if (-not (Test-Path -LiteralPath $p)) { Write-Output "MISSING $p"; continue }
    $args2 += ('-r:' + $p)
}
foreach ($r in @('BepInEx.dll','0Harmony.dll')) {
    $p = Join-Path $c $r
    if (-not (Test-Path -LiteralPath $p)) { Write-Error "Missing reference: $p"; exit 1 }
    $args2 += ('-r:' + $p)
}
$args2 += (Join-Path $root 'src\OpenBookPlugin.cs')
Write-Output "game: $g"
Write-Output "dotnet: $dotnetExe"
Write-Output "csc: $csc"
& $dotnetExe $csc @args2
$code = $LASTEXITCODE
Write-Output "csc exit=$code"
if ($code -ne 0) { exit $code }
if (Test-Path -LiteralPath $out) { (Get-Item -LiteralPath $out).Length; (Get-Item -LiteralPath $out).LastWriteTime }
