// SPDX-License-Identifier: MIT
// Testes isolados de importação, gerenciamento e prévias, após npm run native.
import { execFileSync } from 'node:child_process';
import { existsSync, copyFileSync, mkdirSync, mkdtempSync, readFileSync, unlinkSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const work = mkdtempSync(resolve('build/assets-check-'));
const sdk = resolve('.deps/dotnet/dotnet.exe');
const env = { ...process.env, DOTNET_CLI_TELEMETRY_OPTOUT: '1', DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false' };
if (existsSync(sdk)) {
    env.DOTNET_ROOT = resolve('.deps/dotnet');
    env.DOTNET_CLI_HOME = resolve('.deps/dotnet_home');
    env.NUGET_PACKAGES = resolve('.deps/nuget');
}
function run(...args) {
    execFileSync(existsSync(sdk) ? sdk : 'dotnet', args,
        { cwd: work, env, windowsHide: true, timeout: 150000, stdio: 'inherit' });
}
writeFileSync(join(work, 'Check.csproj'), [
    '<Project Sdk="Microsoft.NET.Sdk">',
    '<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0-windows</TargetFramework>',
    '<UseWindowsForms>true</UseWindowsForms><AllowUnsafeBlocks>true</AllowUnsafeBlocks>',
    '<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>',
    '<NuGetAudit>false</NuGetAudit><UseSharedCompilation>false</UseSharedCompilation>',
    '<StartupObject>Somnium.Windows.Studio</StartupObject></PropertyGroup>',
    '<ItemGroup><Compile Include="../../managed/windows/Ui.cs;../../managed/windows/Assets*.cs;',
    '../../managed/windows/Runtime/*.cs;../../managed/windows/Rendering/*.cs;',
    '../../managed/windows/ScriptWorkspace.cs;../../tests/windows-assets/*.cs" /></ItemGroup></Project>'
].join(''));
const analysis = readFileSync(resolve('managed/windows/ScriptAnalysis.cs'), 'utf8');
writeFileSync(join(work, 'ScriptSource.cs'), 'namespace Somnium.Windows;\n' +
    analysis.slice(analysis.indexOf('internal sealed record ScriptSource('), analysis.indexOf('internal sealed record ScriptAnalysis(')));
run('build', 'Check.csproj', '--nologo', '-v:q');
const dir = join(work, 'bin/Debug/net10.0-windows');
copyFileSync(resolve('build/d3d12/Somnium.Graphics.dll'), join(dir, 'Somnium.Graphics.dll'));
mkdirSync(join(dir, 'Shaders'));
copyFileSync(resolve('shaders/d3d12/Scene.hlsl'), join(dir, 'Shaders/Scene.hlsl'));
const runtime = ['node.exe', 'simulation.mjs', 'dotnet.mjs', 'compiler.bin', 'runtime.bin'];
if (existsSync(resolve('build/d3d12/Runtime/Somnium.Core.node'))) runtime.push('Somnium.Core.node');
mkdirSync(join(dir, 'Runtime'));
try {
    for (const file of runtime) copyFileSync(resolve('build/d3d12/Runtime', file), join(dir, 'Runtime', file));
    console.log('Capturas em', work);
    run(join(dir, 'Check.dll'), ...process.argv.slice(2));
    if (process.argv.includes('--both')) run(join(dir, 'Check.dll'), '--warp');
} finally {
    for (const file of runtime) {
        const temp = join(dir, 'Runtime', file);
        if (existsSync(temp)) unlinkSync(temp);
    }
}
