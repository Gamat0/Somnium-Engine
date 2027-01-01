# SPDX-License-Identifier: MIT
. "$PSScriptRoot/tools.ps1"
$prefix = $env:SOMNIUM_TOOLS
if (!$prefix -and (Test-Path -LiteralPath '.local/windows-tools.txt')) {
    $prefix = (Get-Content -LiteralPath '.local/windows-tools.txt' -Raw -Encoding UTF8).Trim()
}
if ($prefix) { $env:Path="$prefix/w64devkit/bin;$env:Path" }
if (!(Get-Command g++.exe -ErrorAction SilentlyContinue)) { throw 'Instale MinGW-w64 (gcc e g++).' }
$target = 'build/fbx'
[void][IO.Directory]::CreateDirectory("$pwd/$target")
$vendor = "native/vendor/ufbx"
$flags = @('-O2', '-finput-charset=UTF-8', '-DUFBX_NO_STDIO', '-DUFBX_NO_GEOMETRY_CACHE',
           '-DUFBX_NO_SUBDIVISION', '-DUFBX_NO_ASSERT')
$key = ((Get-SomniumDigest "$vendor/ufbx.c") + (Get-SomniumDigest "$vendor/ufbx.h") + (& gcc.exe -dumpfullversion) + ($flags -join ','))
if (!(Test-Path -LiteralPath "$target/ufbx.o") -or !(Test-Path -LiteralPath "$target/ufbx-key.txt") -or
    (Get-Content "$target/ufbx-key.txt" -Raw).Trim() -ne $key) {
    & gcc.exe -std=c99 @flags -c "$vendor/ufbx.c" -o "$target/ufbx.o"
    Test-SomniumExit
    Set-Content -LiteralPath "$target/ufbx-key.txt" -Value $key -Encoding Ascii
}
& g++.exe -std=c++20 @flags -Wall -Wextra -shared -static -s native/fbx/Import.cpp "$target/ufbx.o" -o "$target/Somnium.Fbx.dll"
Test-SomniumExit
Write-Output "Somnium.Fbx.dll pronto em $target"
