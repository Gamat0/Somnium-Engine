// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import { copyFileSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync, existsSync } from 'node:fs'
import { join, resolve, parse } from 'node:path'
import { AnimationMixer, Vector3 } from 'three'
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js'
const work = mkdtempSync(resolve('build/fbx-check-'))
console.log('Capturas e modelos em', work)
const env = {
  ...process.env,
  DOTNET_ROOT: resolve('.deps/dotnet'),
  DOTNET_CLI_HOME: resolve('.deps/dotnet_home'),
  NUGET_PACKAGES: resolve('.deps/nuget'),
  DOTNET_CLI_TELEMETRY_OPTOUT: '1',
  DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
}
const sdk = join(env.DOTNET_ROOT, 'dotnet.exe')
const run = (...args) =>
  execFileSync(existsSync(sdk) ? sdk : 'dotnet', args, {
    cwd: work,
    env,
    windowsHide: true,
    timeout: 150000,
    stdio: 'inherit',
  })
writeFileSync(
  join(work, 'Check.csproj'),
  `<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup>
 <OutputType>Exe</OutputType><TargetFramework>net10.0-windows</TargetFramework>
 <UseWindowsForms>true</UseWindowsForms><AllowUnsafeBlocks>true</AllowUnsafeBlocks>
 <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
 <NuGetAudit>false</NuGetAudit><UseSharedCompilation>false</UseSharedCompilation>
 <TreatWarningsAsErrors>true</TreatWarningsAsErrors><StartupObject>Somnium.Windows.Studio</StartupObject>
</PropertyGroup>
<ItemGroup>
 <Compile Include="../../managed/windows/Ui.cs;../../managed/windows/Rendering/*.cs;../../managed/windows/ScriptWorkspace.cs" />
 <Compile Include="../../managed/windows/AssetsFormats.cs;../../managed/windows/AssetsFbx.cs;../../managed/windows/AssetsGltf*.cs;../../managed/windows/AssetsObj.cs" />
 <Compile Include="../../tests/FbxChecks.cs"/>
</ItemGroup></Project>`,
)
const analysis = readFileSync('managed/windows/ScriptAnalysis.cs', 'utf8')
writeFileSync(
  join(work, 'ScriptSource.cs'),
  'namespace Somnium.Windows;\n' +
    analysis.slice(
      analysis.indexOf('internal sealed record ScriptSource('),
      analysis.indexOf('internal sealed record ScriptAnalysis('),
    ),
)
run('build', 'Check.csproj', '--nologo', '-v:q')
const dir = join(work, 'bin/Debug/net10.0-windows')
for (const [folder, dll] of [
  ['d3d12', 'Somnium.Graphics.dll'],
  ['fbx', 'Somnium.Fbx.dll'],
])
  copyFileSync(resolve('build', folder, dll), join(dir, dll))
mkdirSync(join(dir, 'Shaders'))
copyFileSync(resolve('shaders/d3d12/Scene.hlsl'), join(dir, 'Shaders/Scene.hlsl'))
const paths =
  process.argv.length > 2
    ? process.argv.slice(2).filter((a) => a !== '--ascii')
    : ['art/guide/Guia.fbx', 'art/guide/Braco.fbx']
run(join(dir, 'Check.dll'), ...paths.map((p) => resolve(p)))
for (const file of paths) {
  const id = parse(file).name
  const glb = readFileSync(join(work, id + '.glb'))
  const fixture = resolve(file) === resolve('art/guide/Guia.fbx')
  if (fixture)
    assert.deepEqual(
      glb,
      readFileSync('art/guide/Guia.glb'),
      'O GLB do Hangar deve corresponder ao FBX fornecido.',
    )
  const model = await new GLTFLoader().parseAsync(
    glb.buffer.slice(glb.byteOffset, glb.byteOffset + glb.length),
    '',
  )
  const mixer = new AnimationMixer(model.scene)
  const original = mixer.clipAction(model.animations[0]).play()
  let firstPose
  if (fixture)
    assert.deepEqual(
      model.animations.map((c) => c.name),
      ['VOAR', 'ACENAR'],
    )
  for (const blend of model.animations.length > 1 ? [false, true] : [false]) {
    if (blend) {
      original.setEffectiveWeight(0.5)
      mixer.clipAction(model.animations[1]).play().setEffectiveWeight(0.5)
    }
    mixer.setTime(0.37)
    model.scene.updateMatrixWorld(true)
    const expected = JSON.parse(readFileSync(join(work, id + (blend ? '-blend' : '') + '.json'), 'utf8'))
    if (!blend) firstPose = expected
    else if (fixture) {
      const moved = expected.filter((p, i) => p.some((v, k) => Math.abs(v - firstPose[i][k]) > 1e-5)).length
      assert.ok(
        moved > 4000 && moved < expected.length,
        'A saudação deve mover parte do robô, preservando o restante da pose.',
      )
      console.log(moved, 'vértices mudaram durante a transição.')
    }
    let n = 0,
      worst = 0
    model.scene.traverse((node) => {
      if (!node.isMesh) return
      node.skeleton?.update()
      const pos = new Vector3()
      for (let k = 0; k < node.geometry.attributes.position.count; k++) {
        node.getVertexPosition(k, pos).applyMatrix4(node.matrixWorld)
        const [x, y, z] = expected[n++]
        worst = Math.max(worst, Math.hypot(pos.x - x, pos.y - y, pos.z - z))
      }
    })
    assert.equal(n, expected.length)
    assert.ok(worst < 0.00015, 'Erro de pose em ' + id + ' = ' + worst)
    console.log(id, blend ? 'mistura 50%' : 'voo', n, 'vértices aos 370 ms, desvio máximo em metros', worst)
  }
}
