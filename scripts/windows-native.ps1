# SPDX-License-Identifier: MIT
param([switch]$SkipCovers)
. "$PSScriptRoot/tools.ps1"

if (!(Get-Command node.exe -ErrorAction SilentlyContinue) -or
    ([version](& node.exe -p 'process.versions.node')).Major -lt 26 -or
    (& node.exe -p 'process.arch') -ne 'x64') {
    throw 'Instale Node.js 26 ou superior para Windows x64, com npm.'
}
if (!(Test-Path -LiteralPath 'node_modules')) {
    & npm.cmd ci --include=dev
    Test-SomniumExit
}

# Mesmo SDK e cache de scripts/managed.ps1. Preserve os binarios do
# simulador quando o pacote de fontes incluir a VM e o nucleo.
$sdkRoot="$pwd/.deps/dotnet"
$env:DOTNET_ROOT=$sdkRoot
$env:DOTNET_CLI_HOME="$pwd/.deps/dotnet_home"
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
$env:NUGET_PACKAGES="$pwd/.deps/nuget"
$version='10.0.405'
if (!(Test-Path -LiteralPath "$sdkRoot/sdk/$version/dotnet.dll")) {
    Get-SomniumDependency "https://builds.dotnet.microsoft.com/dotnet/Sdk/$version/dotnet-sdk-$version-win-x64.zip" '.deps/dotnet-sdk.zip' '0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282'
    [void][IO.Directory]::CreateDirectory($sdkRoot)
    & $SomniumTar -xf .deps/dotnet-sdk.zip -C $sdkRoot
    Test-SomniumExit
}
if (!(Test-Path -LiteralPath 'engine/core.wasm')) {
    & "$PSScriptRoot/core.ps1"
}
if ('runtime','compiler','dotnet' | Where-Object { !(Test-Path -LiteralPath "engine/$_.bin") }) {
    & "$PSScriptRoot/managed.ps1"
}

& node.exe scripts/windows-assets.mjs
Test-SomniumExit
& node.exe scripts/vscode.mjs
Test-SomniumExit
& node.exe scripts/build.mjs --player-template
Test-SomniumExit
& "$PSScriptRoot/core-windows.ps1"
& node.exe scripts/simulation.mjs
Test-SomniumExit
& "$PSScriptRoot/d3d12.ps1"
& "$PSScriptRoot/fbx.ps1"
$dotnet="$sdkRoot/dotnet.exe"
& $dotnet restore managed/windows --locked-mode
Test-SomniumExit
& $dotnet publish managed/windows -c Release --no-restore -o build/windows-app
Test-SomniumExit

$productVersion=(Get-Content -Raw -LiteralPath package.json -Encoding UTF8 | ConvertFrom-Json).version
$out=Join-Path $pwd "dist\Windows-$productVersion"
[void][IO.Directory]::CreateDirectory("$out\Shaders")
[void][IO.Directory]::CreateDirectory("$out\VSCode")
$codeVersion=(Get-Content -Raw -LiteralPath extensions/vscode/package.json -Encoding UTF8 | ConvertFrom-Json).version
Copy-Item -LiteralPath "build/vscode/somnium-csharp-$codeVersion.vsix" -Destination "$out\VSCode\Somnium-CSharp.vsix" -Force
Copy-Item -Path 'build/windows-app/*' -Destination $out -Recurse -Force
# O Hub e o editor compartilham o runtime. Apenas o host original vai para Jogar.exe.
foreach ($hostName in 'Somnium.Hub.exe','Somnium.Editor.exe') {
    Copy-Item -LiteralPath 'build/windows-app/Somnium.exe' -Destination (Join-Path $out $hostName) -Force
}
Copy-Item -LiteralPath 'build/d3d12/Somnium.Graphics.dll','build/d3d12/Runtime','build/d3d12/Library' -Destination $out -Recurse -Force
Copy-Item -LiteralPath 'shaders/d3d12/Scene.hlsl' -Destination "$out\Shaders" -Force
Copy-Item -LiteralPath 'build/fbx/Somnium.Fbx.dll' -Destination $out -Force
Copy-Item -LiteralPath 'native/vendor/ufbx/LICENSE.txt' -Destination "$out/ufbx-LICENSE.txt" -Force
if (Test-Path -LiteralPath 'docs/Windows.md') {
    Copy-Item -LiteralPath 'docs/Windows.md' -Destination $out -Force
}
& node.exe scripts/windows-guide.mjs
Test-SomniumExit
& node.exe scripts/windows-files.mjs
Test-SomniumExit
if (!$SkipCovers) {
    $covers=Start-Process -FilePath "$out\Somnium.exe" -ArgumentList '--covers' -WorkingDirectory $out -WindowStyle Hidden -Wait -PassThru
    if ($covers.ExitCode -ne 0) {
        throw "Falha ao gerar capas ($($covers.ExitCode)). Confira $out\Library\covers-error.txt."
    }
}
Write-Output "Somnium Hub - $out\Somnium.Hub.exe"
Write-Output "Somnium Editor Direct3D 12 - $out\Somnium.Editor.exe"
