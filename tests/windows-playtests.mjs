// SPDX-License-Identifier: MIT
// Testes isolados do gravador. Toda a entrada vem de objetos GameInput em memória.
import fs from 'node:fs'
import path from 'node:path'
import { execFileSync } from 'node:child_process'

const root = process.cwd()
const work = fs.mkdtempSync(path.resolve('build/playtest-check-'))
const dotnet = path.resolve('.deps/dotnet')
const run = (...args) =>
  execFileSync(path.join(dotnet, 'dotnet.exe'), args, {
    cwd: work,
    stdio: 'inherit',
    windowsHide: true,
    timeout: 240000,
    env: {
      ...process.env,
      DOTNET_ROOT: dotnet,
      DOTNET_CLI_HOME: path.resolve('.deps/dotnet_home'),
      NUGET_PACKAGES: path.resolve('.deps/nuget'),
      DOTNET_CLI_TELEMETRY_OPTOUT: '1',
      DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
    },
  })

try {
  fs.writeFileSync(
    path.join(work, 'Check.csproj'),
    `<Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <OutputType>Exe</OutputType><TargetFramework>net10.0-windows</TargetFramework>
        <UseWindowsForms>true</UseWindowsForms><AllowUnsafeBlocks>true</AllowUnsafeBlocks>
        <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
        <StartupObject>Somnium.Windows.PlayTestChecks</StartupObject>
        <UseSharedCompilation>false</UseSharedCompilation><NuGetAudit>false</NuGetAudit>
      </PropertyGroup>
      <ItemGroup>
        <Compile Include="../../managed/windows/Runtime/*.cs" />
        <Compile Include="../../managed/windows/Rendering/*.cs" />
        <Compile Include="../../managed/windows/HudLayer.cs" />
        <Compile Include="../../managed/windows/Panels/DockSurface.cs" />
        <Compile Include="../../managed/windows/Panels/Symbols.cs" />
        <Compile Include="../../managed/windows/SettingsChoice.cs" />
        <Compile Include="../../managed/windows/PlayTest*.cs" />
        <Compile Include="../../managed/windows/Ui.cs" />
        <Compile Include="../../tests/PanelChecks.cs" />
        <Compile Include="../../tests/PlayTestChecks.cs" />
      </ItemGroup>
    </Project>`,
  )
  run('build', 'Check.csproj', '--nologo', '-v:q')
  const output = path.join(work, 'bin/Debug/net10.0-windows')
  const runtime = path.join(output, 'Runtime')
  fs.cpSync('build/d3d12/Runtime', runtime, { recursive: true })
  for (const key of ['runtime.bin', 'compiler.bin', 'dotnet.bin'])
    fs.copyFileSync(path.join('engine', key), path.join(runtime, key === 'dotnet.bin' ? 'dotnet.mjs' : key))
  fs.mkdirSync(path.join(output, 'Shaders'))
  fs.copyFileSync('shaders/d3d12/Scene.hlsl', path.join(output, 'Shaders/Scene.hlsl'))
  fs.copyFileSync('build/d3d12/Somnium.Graphics.dll', path.join(output, 'Somnium.Graphics.dll'))
  run(path.join(output, 'Check.dll'), root, ...process.argv.slice(2))
} finally {
  fs.rmSync(work, { recursive: true, force: true, maxRetries: 4, retryDelay: 200 })
}
