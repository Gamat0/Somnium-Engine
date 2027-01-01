// SPDX-License-Identifier: MIT
// Teste isolado do Pincel de objetos, após npm run native. Use --both para validar a GPU e o WARP.
import { Object3D } from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { existsSync, copyFileSync, mkdirSync, mkdtempSync, readFileSync, unlinkSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const work = mkdtempSync(resolve('build/scatter-check-'));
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
    '<ItemGroup><Compile Include="../../managed/windows/Ui.cs;../../managed/windows/Assets*.cs;../../managed/windows/Modeling*.cs;',
    '../../managed/windows/Runtime/*.cs;../../managed/windows/Rendering/*.cs;',
    '../../managed/windows/ScriptWorkspace.cs;../../tests/windows-assets/Host.cs;../../tests/windows-glb/GlbFixture.cs;../../managed/windows/Scatter*.cs;../../tests/windows-scatter/*.cs" /></ItemGroup></Project>'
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

const backend = process.argv.includes('--warp') ? 'warp' : 'gpu';
const read = (name, which = backend) => JSON.parse(readFileSync(join(work, which, name), 'utf8'));
const project = read('pintura.somnium');
const { marks, group } = read('resultado.json');
if (process.argv.includes('--both')) assert.deepEqual(read('resultado.json', 'warp').marks, marks);
const scene = project.scenes[0];
function object(entry) {
    const result = new Object3D();
    result.rotation.set(...entry.rotation.map(value => value * Math.PI / 180), 'YXZ');
    result.scale.fromArray(entry.scale);
    result.position.fromArray(entry.position);
    return result;
}
const root = object(scene.entities.find(item => item.id === group));
const entries = scene.entities.filter(item => item.parent === group);
assert.equal(entries.length, marks.length);
for (const item of entries) root.add(object(item));
root.updateMatrixWorld(true);
let error = 0;
for (const [index, { name, shape, matrix }] of marks.entries()) {
    const item = entries[index];
    assert.equal(item.name, name);
    assert.equal(item.mesh.shape, shape);
    assert.equal(item.behavior, undefined);
    assert.equal(item.collider, undefined);
    if (shape === 'model') {
        assert.equal(item.mesh.asset, 'tree');
        assert.equal(item.renderLayer, 2);
    }
    const actual = root.children[index].matrixWorld.elements;
    for (let j = 0; j < 16; ++j) error = Math.max(error, Math.abs(actual[j] - matrix[j]));
}
assert.ok(error < .00002, 'Transformações diferentes no Three.js');
const files = project.assets.filter(file => file.id === 'tree');
assert.equal(files.length, 1);
const raw = Buffer.from(files[0].data.split(',')[1], 'base64');
const glb = await new GLTFLoader().parseAsync(raw.buffer.slice(raw.byteOffset, raw.byteOffset + raw.length), '');
assert.ok(glb.scene.children[0].geometry.attributes.position.count > 40);
console.log('Three.js   ·  ', marks.length, 'matrizes de mundo e GLB compartilhado. Erro máximo', error.toExponential(3));
