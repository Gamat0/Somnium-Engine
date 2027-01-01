// SPDX-License-Identifier: MIT
// Executa a prévia nativa e o histórico real do Studio em uma cópia privada dos fontes.
// node tests/unity-input-manager.mjs [caminho/ProjectSettings/InputManager.asset ...]
import fs from 'node:fs'
import path from 'node:path'
import { execFileSync } from 'node:child_process'

const folder = fs.mkdtempSync(path.resolve('build/unity-input-axes-'))
const dotnet = path.resolve('.deps/dotnet')
const library = path.resolve(process.env.SOMNIUM_INPUT_LIBRARY ?? 'build/d3d12/Library')
const run = (...args) => execFileSync(path.join(dotnet, 'dotnet.exe'), args, {
  cwd: folder, stdio: 'inherit', windowsHide: true, timeout: 180000,
  env: {
    ...process.env, DOTNET_ROOT: dotnet, DOTNET_CLI_HOME: folder, DOTNET_NOLOGO: '1',
    NUGET_PACKAGES: path.resolve('.deps/nuget'), DOTNET_CLI_TELEMETRY_OPTOUT: '1',
    DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE: 'true',
  },
})
console.log('Eixos da Unity · ' + folder)
for (const kind of ['windows', 'editor'])
  fs.cpSync(path.resolve('managed', kind), path.join(folder, kind), {
    recursive: true, filter: src => fs.statSync(src).isDirectory() ?
      !['obj', 'bin'].includes(path.basename(src)) : src.endsWith('.cs'),
  })
fs.copyFileSync('tests/UnityInputManagerChecks.cs', path.join(folder, 'Checks.cs'))
fs.mkdirSync(path.join(folder, 'ProjectSettings'))
const fixture = path.join(folder, 'ProjectSettings/InputManager.asset')
fs.copyFileSync('tests/fixtures/UnityInputManager.asset', fixture)
fs.writeFileSync(path.join(folder, 'Check.csproj'), `<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0-windows</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms><AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
    <RootNamespace>Somnium.Windows</RootNamespace><StartupObject>Somnium.Windows.Studio</StartupObject>
    <NuGetAudit>false</NuGetAudit><UseSharedCompilation>false</UseSharedCompilation>
  </PropertyGroup>
</Project>`)
run('build', 'Check.csproj', '--nologo', '-v:q')
const target = path.join(folder, 'bin/Debug/net10.0-windows')
fs.mkdirSync(path.join(target, 'Library'))
for (const name of ['catalog.json', 'space.somnium'])
  fs.copyFileSync(path.join(library, name), path.join(target, 'Library', name))
run(path.join(target, 'Check.dll'), fixture, ...process.argv.slice(2).map(f => path.resolve(f)))
