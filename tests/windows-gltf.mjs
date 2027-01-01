// SPDX-License-Identifier: MIT
// Importação local de glTF, materiais e animação, após npm run native. Use --both para validar a GPU e o WARP.
import { AnimationMixer, Vector3 } from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { existsSync, copyFileSync, linkSync, mkdirSync, mkdtempSync, readFileSync, symlinkSync, unlinkSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const work = mkdtempSync(resolve('build/gltf-check-'));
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
    '../../managed/windows/ScriptWorkspace.cs;../../tests/windows-assets/Host.cs;../../tests/windows-glb/GlbFixture.cs;../../tests/windows-gltf/*.cs" /></ItemGroup></Project>'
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
const junctions = [];
try {
    for (const renderer of ['gpu', 'warp']) {
        const parent = join(work, renderer);
        mkdirSync(join(parent, 'fonte'), { recursive: true });
        mkdirSync(join(parent, 'externa'));
        const link = join(parent, 'fonte', 'atalho');
        symlinkSync(join(parent, 'externa'), link, 'junction');
        junctions.push(link);
        const original = join(parent, 'externa', 'outro.bin');
        writeFileSync(original, Buffer.alloc(39));
        linkSync(original, join(parent, 'fonte', 'duplo.bin'));
    }
    for (const file of runtime) copyFileSync(resolve('build/d3d12/Runtime', file), join(dir, 'Runtime', file));
    console.log('Capturas em', work);
    run(join(dir, 'Check.dll'), ...process.argv.slice(2));
    if (process.argv.includes('--both')) run(join(dir, 'Check.dll'), '--warp');
} finally {
    for (const link of junctions) unlinkSync(link);
    for (const file of runtime) {
        const temp = join(dir, 'Runtime', file);
        if (existsSync(temp)) unlinkSync(temp);
    }
}

// O Web lê o arquivo incorporado após a conversão dos três buffers.
const folder = join(work, process.argv.includes('--warp') ? 'warp' : 'gpu');
const raw = readFileSync(join(folder, 'geometria.glb'));
const model = await new GLTFLoader().parseAsync(raw.buffer.slice(raw.byteOffset, raw.byteOffset + raw.length), '');
let cloth;
model.scene.traverse(node => { if (node.isSkinnedMesh) cloth = node; });
assert.ok(cloth && cloth.skeleton.bones.length === 7);
assert.deepEqual(model.animations.map(clip => clip.name), ['Vento', 'Retorno']);
const mixer = new AnimationMixer(model.scene);
for (const clip of model.animations) {
    const native = JSON.parse(readFileSync(join(folder, clip.name + '.json'), 'utf8'));
    assert.equal(native.length, cloth.geometry.attributes.position.count);
    mixer.stopAllAction();
    mixer.clipAction(clip).reset().play();
    mixer.setTime(.36);
    model.scene.updateMatrixWorld(true);
    cloth.skeleton.update();
    const point = new Vector3();
    let worst = 0;
    for (let i = 0; i < native.length; i++) {
        cloth.getVertexPosition(i, point).applyMatrix4(cloth.matrixWorld);
        const [x, y, z] = native[i];
        worst = Math.max(worst, Math.hypot(point.x - x, point.y - y, point.z - z));
    }
    assert.ok(worst < .0001);
    console.log('Three.js GLTFLoader   ·  ', clip.name, '  ·  ', native.length, 'vértices. Erro máximo', worst.toExponential(3));
}


