// SPDX-License-Identifier: MIT
// Executar no Windows após npm run native. Acrescente --warp para renderização por software.
import { execFileSync } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';
import assert from 'node:assert/strict';
import { build } from 'esbuild';
import { cais } from '../scripts/cais.mjs';

const work = mkdtempSync(resolve('build/viewport-'));
const sdk = resolve('.deps/dotnet/dotnet.exe');
const env = { ...process.env, DOTNET_CLI_TELEMETRY_OPTOUT: '1', DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false' };
if (existsSync(sdk)) {
    env.DOTNET_ROOT = resolve('.deps/dotnet');
    env.DOTNET_CLI_HOME = resolve('.deps/dotnet_home');
    env.NUGET_PACKAGES = resolve('.deps/nuget');
}
function run(...args) {
    execFileSync(existsSync(sdk) ? sdk : 'dotnet', args,
        { cwd: work, env, stdio: 'inherit', windowsHide: true, timeout: 180000 });
}
writeFileSync(join(work, 'Check.csproj'), `<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <StartupObject>Somnium.Windows.Studio</StartupObject>
    <UseWindowsForms>true</UseWindowsForms>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <UseSharedCompilation>false</UseSharedCompilation>
    <NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="../../managed/windows/Ui.cs" />
    <Compile Include="../../managed/windows/Viewport*.cs" />
    <Compile Include="../../managed/windows/Panels/CameraPreview.cs" />
    <Compile Include="../../managed/windows/Panels/DockSurface.cs" />
    <Compile Include="../../managed/windows/Panels/Symbols.cs" />
    <Compile Include="../../managed/windows/Landscape*.cs" />
    <Compile Include="../../managed/windows/Canvas*.cs" />
    <Compile Include="../../managed/windows/HudLayer.cs" />
    <Compile Include="../../managed/windows/Rendering/*.cs" />
    <Compile Include="../../tests/windows-viewport/*.cs" />
  </ItemGroup>
</Project>`);
run('build', 'Check.csproj', '--nologo', '-v:q');
const dir = join(work, 'bin/Debug/net10.0-windows');
const runtime = resolve('build/d3d12');
copyFileSync(join(runtime, 'Somnium.Graphics.dll'), join(dir, 'Somnium.Graphics.dll'));
mkdirSync(join(dir, 'Shaders'));
copyFileSync(resolve('shaders/d3d12/Scene.hlsl'), join(dir, 'Shaders', 'Scene.hlsl'));
mkdirSync(join(dir, 'Library'));
const model = join(work, 'model.mjs');
await build({ entryPoints: ['engine/model.ts'], outfile: model, platform: 'node', bundle: true, format: 'esm' });
writeFileSync(join(work, 'cais.somnium'), JSON.stringify(cais(await import(pathToFileURL(model).href))));
copyFileSync(join(runtime, 'Library/catalog.json'), join(dir, 'Library/catalog.json'));
for (const key of ['prism', 'flat', 'space', 'archipelago', 'boreal', 'doors', 'orbit', 'stars']) {
    const file = join('Library', key + '.somnium');
    copyFileSync(join(runtime, file), join(dir, file));
}
console.log('Capturas em', work);
run(join(dir, 'Check.dll'), ...process.argv.slice(2));

// Verifique os dados criados no Windows com o validador do projeto e a malha do WebView.
const web = join(work, 'terrain-web.mjs');
await build({
    stdin: {
        resolveDir: resolve('.'),
        contents: "export { componentSchemas, validate } from './engine/model'; export { terrain } from './engine/stage';",
    },
    loader: { '.hlsl': 'text' },
    bundle: true, platform: 'node', format: 'esm', outfile: web
});
const { componentSchemas, terrain, validate } = await import(pathToFileURL(web));
const read = file => JSON.parse(readFileSync(join(work, file), 'utf8'));
if (!process.argv.includes('--landscape-only')) {
    const project = validate(read('canvas.json'));
    assert.equal(project.scenes[0].entities.filter(e => e.ui).length, 5);
    console.log('OK   Projeto com camadas de interface validado no esquema .somnium');
}
if (process.argv.includes('--canvas-only')) process.exit(0);
const elevation = componentSchemas.terrain.parse(read('terreno.json'));
const generated = componentSchemas.terrain.parse(read('terreno-gerado.json'));
assert.equal(generated.generator.preset, 'mountains');
assert.equal(generated.solid, true);
assert.equal(generated.group, 'leste');
const extended = terrain({ mesh: { color: '#387c50' }, terrain: generated });
assert.equal(extended.index.count, 6 * (generated.detail ** 2 - generated.holes.length));
const tinted = extended.getAttribute('color');
const painted = 12 + 18 * 65;
const green = ((0x84 / 255 + 0.055) / 1.055) ** 2.4;
assert.ok(Math.abs(tinted.getY(painted) - green) < 1e-5);
for (let k = 0; k < extended.index.count; k += 6) {
    const a = extended.index.getX(k);
    const cell = Math.floor(a / 65) * 64 + a % 65;
    assert.ok(!generated.holes.includes(cell));
    assert.equal(extended.index.getX(k + 2), a + 66);
}
assert.ok(!componentSchemas.terrain.safeParse({ ...generated, paint: 'A'.repeat(48) }).success);
assert.ok(!componentSchemas.terrain.safeParse({ ...generated, holes: [0, 0] }).success);
assert.ok(!componentSchemas.terrain.safeParse({ ...generated, holes: [64 ** 2] }).success);
extended.dispose();
console.log('OK   Relevo gerado, pesos, recortes e diagonal do colisor nas duas plataformas');
const cells = componentSchemas.tiles.parse(read('mapa.json'));
assert.equal(Object.keys(cells.data).length, 83);
assert.equal(elevation.heights.length, 2401);
for (const count of [1, 8, 10, 16642]) {
    assert.equal(componentSchemas.terrain.safeParse({ ...elevation, heights: Array(count).fill(0) }).success, false);
}
const native = read('vertices.json');
const geometry = terrain({ mesh: { color: '#579464' }, terrain: elevation });
const vertices = geometry.getAttribute('position');
const side = elevation.detail + 1;
assert.equal(vertices.count, native.length);
for (let i = 0; i < vertices.count; i++) {
    const row = Math.floor(i / side);
    const [x, y, z] = native[(side - 1 - row) * side + i % side];
    assert.ok(Math.abs(x - vertices.getX(i)) < 1e-5 && Math.abs(y - vertices.getY(i)) < 1e-5 &&
        Math.abs(z - vertices.getZ(i)) < 1e-5, 'Vértice divergente entre plataformas em ' + i);
}
geometry.dispose();
console.log('OK   Validação .somnium e paridade dos ' + vertices.count + ' vértices no Windows e no WebView');
