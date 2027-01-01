// SPDX-License-Identifier: MIT
// Ensaio isolado do empacotador. Execute depois de gerar o runtime nativo.
import { execFileSync } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { resolve, join } from 'node:path';

const root = resolve('.');
const sdk = resolve('.deps/dotnet/dotnet.exe');
const work = mkdtempSync(resolve('build/atlas-'));
const env = {
    ...process.env,
    DOTNET_ROOT: resolve('.deps/dotnet'),
    DOTNET_CLI_HOME: resolve('.deps/dotnet_home'),
    NUGET_PACKAGES: resolve('.deps/nuget'),
    DOTNET_CLI_TELEMETRY_OPTOUT: '1',
    DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
};
function run(...args) {
    execFileSync(existsSync(sdk) ? sdk : 'dotnet', args,
        { cwd:work, env, windowsHide:true, timeout:120000, stdio:'inherit' });
}

// As operações de histórico vêm do próprio Studio para verificar a transação
// de importação sem abrir o editor do usuário nem acionar a compilação global.
const studio = readFileSync(resolve('managed/windows/Projects.cs'), 'utf8');
const hierarchy = readFileSync(resolve('managed/windows/Panels/Hierarchy.cs'), 'utf8');
const snapshots = studio.indexOf('    sealed record EditSnapshot(');
const afterSnapshots = studio.indexOf('    string selected =', snapshots);
const ordered = hierarchy.indexOf('    sealed class OrderedSelection ');
const afterOrdered = hierarchy.indexOf('    readonly OrderedSelection selection', ordered);
const selection = hierarchy.indexOf('    void SetSelectionOnly(');
const afterSelection = hierarchy.indexOf('    void FinishSelecting(', selection);
if (snapshots < 0 || afterSnapshots <= snapshots || ordered < 0 || afterOrdered <= ordered ||
    selection < 0 || afterSelection <= selection)
    throw new Error('A captura da seleção do Studio mudou. Atualize o ensaio de atlas.');
const start = studio.indexOf('    static void PushHistory(');
const end = studio.indexOf('    async Task PublishGame', start);
if (start < 0 || end <= start) throw new Error('O histórico do Studio mudou de arquivo. Atualize o ensaio de atlas.');
writeFileSync(join(work, 'History.cs'),
    'namespace Somnium.Windows;\ninternal sealed partial class Studio {\n' +
    studio.slice(snapshots, afterSnapshots) + hierarchy.slice(ordered, afterOrdered) +
    hierarchy.slice(selection, afterSelection) + studio.slice(start, end) + '\n}\n');
writeFileSync(join(work,'Check.csproj'), '<Project Sdk="Microsoft.NET.Sdk">'+
    '<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0-windows</TargetFramework>'+
    '<UseWindowsForms>true</UseWindowsForms><AllowUnsafeBlocks>true</AllowUnsafeBlocks>'+
    '<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><UseSharedCompilation>false</UseSharedCompilation>'+
    '<NuGetAudit>false</NuGetAudit><StartupObject>Somnium.Windows.AtlasChecks</StartupObject></PropertyGroup>'+
    '<ItemGroup><Compile Include="../../managed/windows/Ui.cs;../../managed/windows/Animation*.cs;'+
    '../../managed/windows/SpriteLayout.cs;../../managed/windows/SpriteCanvas.cs;../../managed/windows/Panels/Atlas*.cs;'+
    '../../managed/windows/Runtime/*.cs;../../managed/windows/Rendering/*.cs;'+
    '../../tests/windows-atlas/*.cs" /></ItemGroup></Project>');
run('build','Check.csproj','--nologo','-v:q');
const output = join(work,'bin/Debug/net10.0-windows');
mkdirSync(join(output,'Shaders'));
copyFileSync(resolve('build/d3d12/Somnium.Graphics.dll'),join(output,'Somnium.Graphics.dll'));
copyFileSync(resolve('shaders/d3d12/Scene.hlsl'),join(output,'Shaders/Scene.hlsl'));
run(join(output,'Check.dll'),join(root,'build/d3d12'));
