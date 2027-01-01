. "$PSScriptRoot/tools.ps1"
$root="$pwd/.deps/dotnet"
$env:DOTNET_ROOT=$root
$env:DOTNET_CLI_HOME="$pwd/.deps/dotnet_home"
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
$env:NUGET_PACKAGES="$pwd/.deps/nuget"
$version='10.0.405'
if (!(Test-Path -LiteralPath "$root/sdk/$version/dotnet.dll")) {
    Get-SomniumDependency "https://builds.dotnet.microsoft.com/dotnet/Sdk/$version/dotnet-sdk-$version-win-x64.zip" '.deps/dotnet-sdk.zip' '0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282'
    [void][IO.Directory]::CreateDirectory($root)
    & $SomniumTar -xf .deps/dotnet-sdk.zip -C $root
    Test-SomniumExit
}
$dotnet="$root/dotnet.exe"
& $dotnet restore managed/vm --locked-mode
Test-SomniumExit
& $dotnet run --project managed/api-tests/Somnium.ApiTests.csproj -c Debug
Test-SomniumExit
& $dotnet publish managed/vm -c Release -o build/net10 --no-restore
Test-SomniumExit
& node.exe scripts/netbundle.mjs
Test-SomniumExit
