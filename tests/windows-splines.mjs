// SPDX-License-Identifier: MIT
// Teste isolado de Curvas 3D, após npm run native. Use --both para validar a GPU e o WARP.
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import assert from 'node:assert/strict';
import { build } from 'esbuild';
import { pathToFileURL } from 'node:url';
import { execFileSync } from 'node:child_process';
import { existsSync, copyFileSync, mkdirSync, mkdtempSync, readFileSync, unlinkSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const work = mkdtempSync(resolve('build/splines-check-'));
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
    '<TreatWarningsAsErrors>true</TreatWarningsAsErrors><NuGetAudit>false</NuGetAudit><UseSharedCompilation>false</UseSharedCompilation>',
    '<StartupObject>Somnium.Windows.Studio</StartupObject></PropertyGroup>',
    '<ItemGroup><Compile Include="../../managed/windows/Ui.cs;../../managed/windows/Assets*.cs;../../managed/windows/Modeling*.cs;../../managed/windows/Spline*.cs;../../managed/windows/AnimationClip.cs;',
    '../../managed/windows/Runtime/*.cs;../../managed/windows/Rendering/*.cs;',
    '../../managed/windows/ScriptWorkspace.cs;../../tests/windows-assets/Host.cs;../../tests/windows-splines/*.cs" /></ItemGroup></Project>'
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

const folder = process.argv.includes('--warp') ? 'warp' : 'gpu';
const raw = readFileSync(join(work, folder, 'estrada.glb'));
if (process.argv.includes('--both')) {
    for (const file of ['estrada.glb', 'textura.glb'])
        assert.deepEqual(readFileSync(join(work, 'gpu', file)), readFileSync(join(work, 'warp', file)));
}
const model = await new GLTFLoader().parseAsync(raw.buffer.slice(raw.byteOffset, raw.byteOffset + raw.length), '');
const mesh = model.scene.children[0];
const geo = mesh.geometry;
const expected = JSON.parse(readFileSync(join(work, folder, 'triangulos.json'), 'utf8'));
assert.equal(geo.index.count, expected.indices.length);
assert.deepEqual(Array.from(geo.index.array), expected.indices);
assert.equal(geo.attributes.position.count, expected.positions.length);
for (let i = 0; i < expected.positions.length; i++) {
    for (const [field, expectedName] of [['position', 'positions'], ['normal', 'normals'], ['color', 'colors'], ['uv', 'uv']]) {
        const attr = geo.attributes[field];
        for (let k = 0; k < attr.itemSize; k++)
            assert.ok(Math.abs(attr.getComponent(i, k) - expected[expectedName][i][k]) < 1e-6, field);
    }
}
console.log('Three.js GLTFLoader   ·  ', geo.attributes.position.count, 'vértices com normal, cor, UV e índices validados.');
const web = join(work, 'animation-web.mjs');
await build({
    entryPoints: ['engine/animation.ts'], bundle: true, platform: 'node', format: 'esm', outfile: web,
    loader: { '.wasm': 'binary', '.lua': 'text' }
});
const { sample } = await import(pathToFileURL(web).href);
const { entity, samples } = JSON.parse(readFileSync(join(work, folder, 'trajetoria.json'), 'utf8'));
let maximum = 0;
for (const frame of samples) {
    sample(entity, frame.time);
    for (const field of ['position', 'rotation', 'scale'])
        for (let j = 0; j < 3; j++) maximum = Math.max(maximum, Math.abs(entity[field][j] - frame[field][j]));
}
assert.ok(maximum < 1e-6, String(maximum));
console.log('Clipe Windows × WebAssembly   ·  ', samples.length, 'amostras de posição, rotação e escala. Erro máximo', maximum);
