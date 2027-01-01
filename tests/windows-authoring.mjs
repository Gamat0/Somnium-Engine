// SPDX-License-Identifier: MIT
// Testes isolados do editor nativo. Executar após npm run native no Windows.
import { execFileSync } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, writeFileSync } from 'node:fs';
import { resolve, join } from 'node:path';

const root = resolve('.');
const sdk = resolve('.deps/dotnet/dotnet.exe');
const binary = resolve(process.argv.slice(2).find(arg => !arg.startsWith('--')) ?? 'build/d3d12/Somnium.Graphics.dll');
const work = mkdtempSync(resolve('build/authoring-'));
const env = { ...process.env, DOTNET_ROOT: resolve('.deps/dotnet'), DOTNET_CLI_HOME: resolve('.deps/dotnet_home'),
    NUGET_PACKAGES: resolve('.deps/nuget'), DOTNET_CLI_TELEMETRY_OPTOUT:'1', DOTNET_GENERATE_ASPNET_CERTIFICATE:'false' };
function run(...args) {
    // A suíte completa inicializa todos os painéis e a prévia por software em um processo.
    const fullSuite = args[0].endsWith('Check.dll') && !args.some(arg => arg.endsWith('-only'));
    execFileSync(existsSync(sdk) ? sdk : 'dotnet', args,
        { cwd:work, env, windowsHide:true, timeout:fullSuite ? 360000 : 120000, stdio:'inherit' });
}
writeFileSync(join(work,'Check.csproj'), '<Project Sdk="Microsoft.NET.Sdk">'+
    '<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0-windows</TargetFramework>'+
    '<UseWindowsForms>true</UseWindowsForms><AllowUnsafeBlocks>true</AllowUnsafeBlocks>'+
    '<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><UseSharedCompilation>false</UseSharedCompilation>'+
    '<NuGetAudit>false</NuGetAudit><StartupObject>Somnium.Windows.AuthoringChecks</StartupObject></PropertyGroup>'+
    '<ItemGroup><Compile Include="../../managed/windows/Ui.cs;../../managed/windows/Prefab*.cs;'+
    '../../managed/windows/HudLayer.cs;../../managed/windows/ScriptFields.cs;../../managed/windows/ScriptEvents.cs;'+
    '../../managed/windows/Animation*.cs;../../managed/windows/Rules*.cs;../../managed/windows/Sprite*.cs;../../managed/windows/Effects*.cs;'+
    '../../managed/windows/Physics*.cs;../../managed/windows/Director*.cs;../../managed/windows/StateMachine*.cs;../../managed/windows/Logic*.cs;'+
    '../../managed/windows/Runtime/*.cs;../../managed/windows/Rendering/*.cs;'+
    '../../tests/windows-authoring/*.cs" /></ItemGroup></Project>');
run('build','Check.csproj','--nologo','-v:q');
const dir=join(work,'bin/Debug/net10.0-windows');
copyFileSync(binary,join(dir,'Somnium.Graphics.dll'));
mkdirSync(join(dir,'Shaders'));
copyFileSync(resolve('shaders/d3d12/Scene.hlsl'),join(dir,'Shaders/Scene.hlsl'));
run(join(dir,'Check.dll'),root,...process.argv.slice(2).filter(arg => arg.startsWith('--')));
