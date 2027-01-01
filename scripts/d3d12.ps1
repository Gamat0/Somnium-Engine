# SPDX-License-Identifier: MIT
param([switch]$Test)
. "$PSScriptRoot/tools.ps1"
$prefix=$env:SOMNIUM_TOOLS
if (!$prefix -and (Test-Path -LiteralPath '.local/windows-tools.txt')) {
    $prefix=(Get-Content -LiteralPath '.local/windows-tools.txt' -Raw -Encoding UTF8).Trim()
}
if ($prefix) { $env:Path="$prefix/w64devkit/bin;$env:Path" }
if (!(Get-Command g++.exe -ErrorAction SilentlyContinue)) { throw 'MinGW-w64 (g++) ausente.' }
$target='build/d3d12'
[void][IO.Directory]::CreateDirectory("$pwd/$target")
$flags=@('-std=c++20', '-O2', '-Wall', '-Wextra', '-static', '-s', '-DUNICODE', '-D_UNICODE', '-finput-charset=UTF-8')
& g++.exe @flags -shared -DSOMNIUM_GRAPHICS_BUILD native/d3d12/Renderer.cpp native/d3d12/Animation.cpp -o "$target/Somnium.Graphics.dll" "-Wl,--out-implib,$target/libgraphics.a" -ld3d12 -ldxgi -ld3dcompiler_47 -luser32
Test-SomniumExit
if ($Test) {
    & g++.exe @flags native/d3d12/Smoke.cpp "$target/libgraphics.a" -o "$target/Smoke.exe" -luser32
    Test-SomniumExit
    & "$target/Smoke.exe"
    Test-SomniumExit
}
