// SPDX-License-Identifier: MIT
// Gera as amostras glTF em memória e compara o Direct3D 12 em GPU e WARP.
import { execFileSync } from 'node:child_process';
import { existsSync, copyFileSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { AnimationMixer, Vector3 } from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';

const work = mkdtempSync(resolve('build/glb-check-'));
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
    '<NuGetAudit>false</NuGetAudit><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup>',
    '<ItemGroup><Compile Include="../../managed/windows/Rendering/*.cs;../../tests/windows-glb/*.cs" /></ItemGroup></Project>'
].join(''));
run('build', 'Check.csproj', '--nologo', '-v:q');
const dir = join(work, 'bin/Debug/net10.0-windows');
copyFileSync(resolve('build/d3d12/Somnium.Graphics.dll'), join(dir, 'Somnium.Graphics.dll'));
mkdirSync(join(dir, 'Shaders'));
copyFileSync(resolve('shaders/d3d12/Scene.hlsl'), join(dir, 'Shaders/Scene.hlsl'));
console.log('GLBs e capturas em', work);
run(join(dir, 'Check.dll'), ...process.argv.slice(2));
if (!process.argv.includes('--warp')) {
    const data = readFileSync(join(work, 'bandeira.glb'));
    const bytes = data.buffer.slice(data.byteOffset, data.byteOffset + data.byteLength);
    const model = await new GLTFLoader().parseAsync(bytes, '');
    let mesh;
    model.scene.traverse(node => { if (node.isSkinnedMesh) mesh = node; });
    if (!mesh || model.animations.length !== 2) throw Error('Esqueleto ou clipes ausentes na amostra');
    const mixer = new AnimationMixer(model.scene);
    for (const clip of model.animations) {
        const native = JSON.parse(readFileSync(join(work, clip.name + '.json'), 'utf8'));
        mixer.stopAllAction();
        mixer.clipAction(clip).reset().play();
        mixer.setTime(.36);
        model.scene.updateMatrixWorld(true);
        mesh.skeleton.update();
        const point = new Vector3();
        let worst = 0;
        if (native.length !== mesh.geometry.attributes.position.count) throw Error('Contagem de vértices divergente');
        for (let i = 0; i < native.length; i++) {
            mesh.getVertexPosition(i, point).applyMatrix4(mesh.matrixWorld);
            const [x, y, z] = native[i];
            worst = Math.max(worst, Math.hypot(point.x - x, point.y - y, point.z - z));
        }
        if (!(worst < .0001)) throw Error('Pose divergente em ' + clip.name + ' por ' + worst);
        console.log('OK   ' + clip.name + '   ·   ' + native.length + ' vértices do cliente Web, erro máximo ' + worst.toExponential(2));
    }
}
