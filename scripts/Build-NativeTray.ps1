[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputDirectory)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = [IO.Path]::GetFullPath($OutputDirectory)
$native = Join-Path $root 'src/Morphflex.Tray'
New-Item -ItemType Directory -Path $out -Force | Out-Null

$tools = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
$locator = Join-Path $tools 'Microsoft Visual Studio/Installer/vswhere.exe'
$vs = & $locator -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'The Visual Studio x64 C++ toolchain is required for Morphflex.Tray.' }
$msvc = Get-ChildItem -LiteralPath (Join-Path $vs 'VC/Tools/MSVC') -Directory |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
$sdk = Join-Path $tools 'Windows Kits/10'
$version = Get-ChildItem -LiteralPath (Join-Path $sdk 'Lib') -Directory |
    Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'um/x64/shcore.lib') } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (!$version) { throw 'The Windows SDK x64 libraries are unavailable.' }
$cl = Join-Path $msvc.FullName 'bin/Hostx64/x64/cl.exe'
$rc = Join-Path $sdk "bin/$($version.Name)/x64/rc.exe"
$include = Join-Path $sdk "Include/$($version.Name)"
$resource = Join-Path $out 'Tray.res'
$exe = Join-Path $out 'Morphflex.Tray.exe'
Push-Location -LiteralPath $native
try {
    & $rc /nologo "/fo$resource" Tray.rc
    if ($LASTEXITCODE -ne 0) { throw 'Native tray resources failed to compile.' }
    $objects = "$out\"
    $options = @('/nologo','/std:c++20','/utf-8','/EHsc','/W4','/WX','/O1','/MT','/DUNICODE','/D_UNICODE',
        '/DNOMINMAX','/DWIN32_LEAN_AND_MEAN','/D_CRT_SECURE_NO_WARNINGS','/D_WIN32_WINNT=0x0A00',
        "/I$($msvc.FullName)/include","/I$include/um","/I$include/shared","/I$include/ucrt",
        "/Fo$objects","/Fe$exe",'Bridge.cpp','Tray.cpp',$resource,
        '/link','/SUBSYSTEM:WINDOWS','/MANIFEST:NO',
        "/LIBPATH:$($msvc.FullName)/lib/x64","/LIBPATH:$($version.FullName)/um/x64","/LIBPATH:$($version.FullName)/ucrt/x64",
        'user32.lib','shell32.lib','gdi32.lib','shcore.lib','bcrypt.lib','psapi.lib')
    & $cl @options
    if ($LASTEXITCODE -ne 0) { throw 'Native tray compilation failed.' }
    Get-Item -LiteralPath $exe
} finally {
    Pop-Location
}
