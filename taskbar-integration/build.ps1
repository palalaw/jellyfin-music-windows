# Builds the taskbar DLL without installing Windhawk.
#
# The mod is compiled with the same compiler, headers, import library and
# arguments that the Windhawk 1.7.3 editor uses. They are taken from the
# official offline release package, which is downloaded once, checked against
# a pinned SHA-256 and unpacked with 7-Zip. Nothing from the package is run
# except its clang++ compiler, and nothing is loaded into Explorer.
#
#   ./build.ps1                      # output: ../work/taskbar/out/*.dll
#   ./build.ps1 -Output C:\some\dir
param(
    [string]$Work = (Join-Path (Split-Path $PSScriptRoot -Parent) 'work/taskbar'),
    [string]$Output,
    [string]$SevenZip
)
$ErrorActionPreference = 'Stop'

$WindhawkVersion = '1.7.3'
$PackageUrl = "https://github.com/ramensoftware/windhawk/releases/download/v$WindhawkVersion/windhawk_setup_offline.exe"
$PackageSha256 = '4D93016570F982326EEBDFC9068E924FF21F6448534EA32672BB4C1D52A8193B'
$Target = 'x86_64-w64-mingw32'

$source = Join-Path $PSScriptRoot 'taskbar-player.wh.cpp'
$header = Get-Content -LiteralPath $source -TotalCount 40
function Get-ModField([string]$name) {
    foreach ($line in $header) {
        if ($line -match "^//\s*@$name\s+(.+?)\s*$") { return $Matches[1] }
    }
    throw "The mod header has no @$name line."
}
$modId = Get-ModField 'id'
$modVersion = Get-ModField 'version'
$modOptions = (Get-ModField 'compilerOptions') -split '\s+' | Where-Object { $_ }

if (-not $Output) { $Output = Join-Path $Work 'out' }
New-Item -ItemType Directory -Force -Path $Work, $Output | Out-Null
$Work = (Resolve-Path -LiteralPath $Work).Path
$Output = (Resolve-Path -LiteralPath $Output).Path

# 1. Fetch and verify the pinned package.
$package = Join-Path $Work "windhawk_setup_offline-$WindhawkVersion.exe"
if (-not (Test-Path -LiteralPath $package)) {
    Write-Host "Downloading Windhawk $WindhawkVersion offline package..."
    $partial = "$package.partial"
    Invoke-WebRequest -Uri $PackageUrl -OutFile $partial -UseBasicParsing
    Move-Item -LiteralPath $partial -Destination $package
}
$actual = (Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash
if ($actual -ne $PackageSha256) {
    throw "Package hash mismatch. Expected $PackageSha256, got $actual. Delete $package and retry."
}

# 2. Unpack the compiler and the engine import library. The package is not run.
$toolchain = Join-Path $Work "windhawk-$WindhawkVersion"
$clang = Join-Path $toolchain 'Compiler/bin/clang++.exe'
if (-not (Test-Path -LiteralPath $clang)) {
    if (-not $SevenZip) {
        $found = Get-Command 7z -ErrorAction SilentlyContinue
        if ($found) { $SevenZip = $found.Source }
        else { $SevenZip = Join-Path $env:ProgramFiles '7-Zip/7z.exe' }
    }
    if (-not (Test-Path -LiteralPath $SevenZip)) {
        throw '7-Zip is required to unpack the package. Install it or pass -SevenZip <path to 7z.exe>.'
    }
    Write-Host 'Unpacking compiler...'
    & $SevenZip x -y "-o$toolchain" $package 'Compiler' 'Engine' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw '7-Zip could not unpack the package.' }
}
$engineLib = Get-ChildItem -LiteralPath (Join-Path $toolchain 'Engine') -Recurse -Filter 'windhawk.lib' |
    Where-Object { $_.Directory.Name -eq '64' } | Select-Object -First 1
if (-not $engineLib) { throw 'windhawk.lib (x64) was not found in the package.' }

# 3. Compile. Arguments mirror Windhawk's own compileModInternal; they are
#    passed in a response file so the quoted wide-string defines survive.
$dll = Join-Path $Output "jellyfin-taskbar-$modVersion.dll"
function ConvertTo-Arg([string]$value) { '"' + ($value -replace '\\', '/' -replace '"', '\"') + '"' }
$arguments = @(
    '-std=c++23', '-O2', '-shared', '-DUNICODE', '-D_UNICODE',
    '-DWINVER=0x0A00', '-D_WIN32_WINNT=0x0A00', '-D_WIN32_IE=0x0A00', '-DNTDDI_VERSION=0x0A000008',
    '-D__USE_MINGW_ANSI_STDIO=0', '-DWH_MOD',
    (ConvertTo-Arg "-DWH_MOD_ID=L`"$modId`""),
    (ConvertTo-Arg "-DWH_MOD_VERSION=L`"$modVersion`""),
    (ConvertTo-Arg $engineLib.FullName),
    '-x', 'c++', (ConvertTo-Arg $source),
    '-include', 'windhawk_api.h',
    '-target', $Target,
    '-Wl,--export-all-symbols',
    '-o', (ConvertTo-Arg $dll)
) + $modOptions
$response = Join-Path $Work 'compile.rsp'
[IO.File]::WriteAllLines($response, $arguments, (New-Object Text.UTF8Encoding $false))

Write-Host "Compiling $modId $modVersion..."
Push-Location (Join-Path $toolchain 'Compiler')
try {
    & $clang "@$response"
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
}
finally { Pop-Location }

$hash = (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash
Write-Host "Built $dll"
Write-Host "SHA-256 $hash"
