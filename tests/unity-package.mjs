// SPDX-License-Identifier: MIT
// Compila só o fluxo de importação. --web também verifica os materiais de tela no navegador.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'

const folder = fs.mkdtempSync(path.resolve('build/unity-package-check-'))
const dotnet = path.resolve('.deps/dotnet')
const run = (...args) => execFileSync(path.join(dotnet, 'dotnet.exe'), args, {
  cwd: folder, stdio: 'inherit', windowsHide: true, timeout: 180000,
  env: {
    ...process.env,
    DOTNET_ROOT: dotnet, DOTNET_CLI_HOME: path.resolve('.deps/dotnet_home'),
    NUGET_PACKAGES: path.resolve('.deps/nuget'), DOTNET_CLI_TELEMETRY_OPTOUT: '1',
    DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
  },
})
const read = (name) => fs.readFileSync(path.resolve('managed/windows', name), 'utf8')
const write = (name, contents) => fs.writeFileSync(path.join(folder, name), contents)
const part = (source, first, last) => {
  const begin = source.indexOf(first)
  const end = last ? source.indexOf(last, begin) : source.length
  if (begin < 0 || end < 0) throw Error('Atualize o harness do importador de pacotes. ' + first)
  return source.slice(begin, end)
}
write('Check.csproj', `<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0-windows</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms><AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
    <NuGetAudit>false</NuGetAudit><UseSharedCompilation>false</UseSharedCompilation>
    <StartupObject>Somnium.Windows.Studio</StartupObject>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="../../managed/windows/Ui.cs" />
    <Compile Include="../../managed/windows/Runtime/*.cs" />
    <Compile Include="../../managed/windows/Rendering/*.cs" />
    <Compile Include="../../managed/windows/ScriptWorkspace.cs" />
    <Compile Include="../../managed/windows/ScriptEvents.cs" />
    <Compile Include="../../managed/windows/AssetsFormats.cs" />
    <Compile Include="../../managed/windows/AssetsGltf*.cs" />
    <Compile Include="../../managed/windows/AssetsObj.cs" />
    <Compile Include="../../managed/windows/AssetsFbx*.cs" />
    <Compile Include="../../managed/windows/Panels/DockSurface.cs" />
    <Compile Include="../../managed/windows/Panels/Symbols.cs" />
    <Compile Include="../../managed/windows/Panels/SurfaceBake.cs" />
    <Compile Include="../../managed/windows/Import/*.cs" />
    <Compile Include="../../tests/UnityPackageChecks.cs" />
    <Compile Include="../../tests/UnityPhysicsChecks.cs" />
    <Compile Include="../../tests/UnityRenderSettingsChecks.cs" />
    <Compile Include="../../tests/UnityEventImportChecks.cs" />
    <Compile Include="../../tests/UnityPipelineChecks.cs" />
    <Compile Include="../../tests/UnityCameraChecks.cs" />
    <Compile Include="../../tests/UnityCameraStackChecks.cs" />
    <Compile Include="../../tests/UnityStackPixels.cs" />
    <Compile Include="../../tests/UnityScreenChecks.cs" />
    <Compile Include="../../tests/SkyboxChecks.cs" />
  </ItemGroup>
</Project>`)
write('Fields.cs', part(read('ScriptFields.cs'), 'using System.Text.RegularExpressions;', '    public static ScriptField From(') + '}')
write('Analysis.cs', part(read('ScriptAnalysis.cs'), 'using System.Text.RegularExpressions;', 'internal sealed partial class Studio'))
// Reutilizar os métodos originais e a janela real, sem compilar o restante do Studio.
write('Editor.cs', [
  'using System.Numerics;', 'namespace Somnium.Windows;', 'internal sealed partial class Studio : Form {',
  'public Studio(string[] args) { } public int ExitCode => 0;',
  part(read('Panels/ClickEvent.cs'), 'const string ClickClass', 'bool HasClickEvent('),
  part(read('Viewport.cs'), 'static JsonArray Coordinates(', 'static Vector3 AxisVector('),
  part(read('Viewport.cs'), 'static Vector3 Euler(', 'static Matrix4x4 ViewBasis('),
  part(read('ViewportTransform.cs'), 'static Matrix4x4 RotationMatrix(', 'IEnumerable<TransformTarget> ViewportRoots('),
  part(read('Panels/Materials.cs'), 'static readonly string[] SurfaceKeys', 'IEnumerable<JsonObject> LinkedMeshes('),
  part(read('Panels/UnityImport.cs'), 'static string[] AskTransfer(', 'void ImportTextScene('),
  part(read('Panels/UnityImport.cs'), 'sealed class TransferWindow'),
].join('\n'))
run('build', 'Check.csproj', '--nologo', '-v:q')
const modelLibrary = path.resolve('build/d3d12/Somnium.Fbx.dll')
const output = path.join(folder, 'bin/Debug/net10.0-windows')
fs.copyFileSync('build/d3d12/Somnium.Graphics.dll', path.join(output, 'Somnium.Graphics.dll'))
fs.mkdirSync(path.join(output, 'Shaders'), { recursive: true })
fs.copyFileSync('shaders/d3d12/Scene.hlsl', path.join(output, 'Shaders/Scene.hlsl'))
fs.mkdirSync(path.join(output, 'Library'), { recursive: true })
fs.copyFileSync('build/d3d12/Library/space.somnium', path.join(output, 'Library/space.somnium'))
console.log('Provas da importação em ' + folder)
if (fs.existsSync(modelLibrary)) fs.copyFileSync(modelLibrary, path.join(folder, 'bin/Debug/net10.0-windows/Somnium.Fbx.dll'))
const selected = process.argv.slice(2)
const subsets = ['--events-only', '--settings-only', '--physics-only']
const files = selected.filter((arg) => arg !== '--web')
run(
  path.join(folder, 'bin/Debug/net10.0-windows/Check.dll'),
  path.resolve('build/d3d12'),
  ...files.map((file) => (subsets.includes(file) ? file : path.resolve(file))),
)
const fullscreen = path.join(folder, 'Fullscreen-Importado.json')
if (selected.includes('--web')) execFileSync(process.execPath, ['tests/camera-stack.mjs', fullscreen], {
  stdio: 'inherit', windowsHide: true, timeout: 90000,
})
