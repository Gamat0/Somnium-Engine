# SPDX-License-Identifier: MIT
# O ABI Node-API dispensa ferramentas npm nativas ou Visual Studio.
. "$PSScriptRoot/tools.ps1"
$prefix=$env:SOMNIUM_TOOLS
if (!$prefix -and (Test-Path -LiteralPath '.local/windows-tools.txt')) {
    $prefix=(Get-Content -LiteralPath '.local/windows-tools.txt' -Raw -Encoding UTF8).Trim()
}
if ($prefix) { $env:Path="$prefix/w64devkit/bin;$env:Path" }
if (!(Get-Command g++.exe -ErrorAction SilentlyContinue)) { throw 'MinGW-w64 (g++) ausente.' }
$abi='v26.15.1'
$hostSdk=".deps/node-$abi"
Get-SomniumDependency "https://nodejs.org/dist/$abi/node-$abi-headers.tar.gz" "$hostSdk-headers.tar.gz" '3f60c4c9207036010691b8506556dca58b8e7857958bdf0cb09e408692d206d2'
Get-SomniumDependency "https://nodejs.org/dist/$abi/win-x64/node.lib" "$hostSdk.lib" 'caad0090dc3add94c06abd01e395e8ec0f1586c10071bda1f99480445d695f6f'
if (!(Test-Path -LiteralPath "$hostSdk/include/node/node_api.h")) {
    & $SomniumTar -xf "$hostSdk-headers.tar.gz" -C .deps
    Test-SomniumExit
}
$target='build/d3d12/Runtime'
[void][IO.Directory]::CreateDirectory("$pwd/$target")
& g++.exe -std=c++20 -O3 -Wall -Wextra -static -shared -s -ffp-contract=off -DNAPI_VERSION=8 "-I$hostSdk/include/node" native/host/Node.cpp "$hostSdk.lib" -o "$target/Somnium.Core.node"
Test-SomniumExit
& node.exe -e 'require(process.argv[1])' './build/d3d12/Runtime/Somnium.Core.node'
Test-SomniumExit
Write-Output "C++ x64 - $target/Somnium.Core.node"
