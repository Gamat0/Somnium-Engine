// SPDX-License-Identifier: MIT
// Processo e janela de teste locais, sem emitir entradas de teclado ou mouse no sistema.
import fs from 'node:fs'
import path from 'node:path'
import { execFileSync } from 'node:child_process'
import { build } from 'esbuild'

const root = process.cwd()
const source = path.resolve(import.meta.dirname, '..')
const work = fs.mkdtempSync(path.join(source, 'build/monitor-check-'))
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
        <StartupObject>Somnium.Windows.MonitorChecks</StartupObject>
        <UseSharedCompilation>false</UseSharedCompilation><NuGetAudit>false</NuGetAudit>
      </PropertyGroup>
      <ItemGroup>
        <Compile Include="../../managed/windows/Runtime/*.cs" />
        <Compile Include="../../managed/windows/Panels/DockSurface.cs" />
        <Compile Include="../../managed/windows/Panels/Symbols.cs" />
        <Compile Include="../../managed/windows/SettingsChoice.cs" />
        <Compile Include="../../managed/windows/Monitor*.cs" />
        <Compile Include="../../managed/windows/Ui.cs" />
        <Compile Include="../../tests/PanelChecks.cs" />
        <Compile Include="../../tests/MonitorChecks.cs" />
      </ItemGroup>
    </Project>`,
  )
  run('build', 'Check.csproj', '--nologo', '-v:q')
  const output = path.join(work, 'bin/Debug/net10.0-windows')
  const runtime = path.join(output, 'Runtime')
  fs.cpSync('build/d3d12/Runtime', runtime, { recursive: true })
  for (const key of ['runtime.bin', 'compiler.bin', 'dotnet.bin'])
    fs.copyFileSync(path.join(source, 'engine', key), path.join(runtime, key === 'dotnet.bin' ? 'dotnet.mjs' : key))
  await build({
    stdin: {
      contents: fs.readFileSync(path.join(source, 'windows/simulation.ts'), 'utf8'),
      sourcefile: 'simulation.ts',
      resolveDir: path.resolve('windows'),
      loader: 'ts',
    },
    inject: ['windows/native-core.ts'],
    bundle: true,
    platform: 'node',
    target: 'node26',
    format: 'esm',
    outfile: path.join(runtime, 'simulation.mjs'),
    loader: { '.wasm': 'binary', '.lua': 'text' },
  })
  run(path.join(output, 'Check.dll'), root, ...process.argv.slice(2))
} finally {
  fs.rmSync(work, { recursive: true, force: true, maxRetries: 4, retryDelay: 200 })
}
