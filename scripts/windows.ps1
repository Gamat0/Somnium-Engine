. "$PSScriptRoot/tools.ps1"
# Aponte SOMNIUM_TOOLS para uma pasta com w64devkit, cmake e ninja,
# ou coloque os programas no PATH do terminal.
$prefix=$env:SOMNIUM_TOOLS
if (!$prefix -and (Test-Path -LiteralPath '.local/windows-tools.txt')) {
    $prefix=(Get-Content -LiteralPath '.local/windows-tools.txt' -Raw -Encoding UTF8).Trim()
}
if ($prefix -and (Test-Path -LiteralPath $prefix)) {
    $env:Path="$prefix/w64devkit/bin;$prefix/cmake/bin;$prefix/ninja;$env:Path"
}
foreach ($command in 'cmake.exe','ctest.exe','g++.exe','gcc.exe','windres.exe','ninja.exe') {
    if (!(Get-Command $command -ErrorAction SilentlyContinue)) {
        throw "Falta $command no PATH. Consulte docs/Compilacao.md."
    }
}
if (!(Test-Path -LiteralPath 'native/icon.ico')) {
    & node.exe art/studio.mjs
    Test-SomniumExit
}
$wv='.deps/build/native'
if (!(Test-Path "$wv/include/WebView2.h")){
    Get-SomniumDependency 'https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.4402.50/microsoft.web.webview2.1.0.4402.50.nupkg' '.deps/webview2.zip' 'CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B'
    & $SomniumTar -xf .deps/webview2.zip -C .deps build/native/include/WebView2.h build/native/x64/WebView2Loader.dll
    Test-SomniumExit
}
$include=(Resolve-Path -LiteralPath $wv).Path.Replace('\','/')
& cmake.exe -S . -B build/win -G Ninja "-DWEBVIEW2=$include" '-DCMAKE_BUILD_TYPE=Release'
Test-SomniumExit
& cmake.exe --build build/win
Test-SomniumExit
& ctest.exe --test-dir build/win --output-on-failure
Test-SomniumExit
[void][IO.Directory]::CreateDirectory("$pwd/dist")
Copy-Item -Path build/win/Somnium.exe,build/win/Player.exe,"$wv/x64/WebView2Loader.dll" -Destination dist -Force
