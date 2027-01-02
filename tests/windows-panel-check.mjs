// SPDX-License-Identifier: MIT
// Carrega somente a janela em teste e as dependências mínimas do editor nativo.
import fs from 'node:fs'
import path from 'node:path'
import { execFileSync } from 'node:child_process'
import { build } from 'esbuild'

export async function checkPanel(name) {
  if (!/^[A-Za-z]+$/.test(name)) throw Error('Nome de painel inválido')
  const root = process.cwd()
  const dotnet = path.resolve('.deps/dotnet')
  const work = fs.mkdtempSync(path.resolve('build/panel-check-'))
  const run = (...args) =>
    execFileSync(path.join(dotnet, 'dotnet.exe'), args, {
      cwd: work,
      stdio: 'inherit',
      windowsHide: true,
      timeout: 120000,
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
          <StartupObject>Somnium.Windows.${name}Checks</StartupObject>
          <UseSharedCompilation>false</UseSharedCompilation><NuGetAudit>false</NuGetAudit>
        </PropertyGroup>
        <ItemGroup>
          <Compile Include="../../managed/windows/Runtime/*.cs" />
          <Compile Include="../../managed/windows/Panels/DockSurface.cs" />
          <Compile Include="../../managed/windows/Panels/Symbols.cs" />
          ${name !== 'Settings' ? '<Compile Include="../../managed/windows/SettingsChoice.cs" />' : '<Compile Include="../../managed/windows/PhysicsScene.cs" />'}
          <Compile Include="../../managed/windows/${name}*.cs" />
          <Compile Include="../../managed/windows/Ui.cs" />
          <Compile Include="../../tests/PanelChecks.cs" />
          <Compile Include="../../tests/${name}Checks.cs" />
        </ItemGroup>
      </Project>`,
    )
    run('build', 'Check.csproj', '--nologo', '-v:q')
    const output = 'bin/Debug/net10.0-windows'
    const directory = path.join(work, output, 'Runtime')
    fs.mkdirSync(directory)
    fs.copyFileSync(path.resolve('build/d3d12/Runtime/node.exe'), path.join(directory, 'node.exe'))
    if (name === 'Packages') {
      for (const file of ['compiler.bin', 'runtime.bin', 'dotnet.mjs'])
        fs.copyFileSync(path.resolve('build/d3d12/Runtime', file), path.join(directory, file))
    }
    await build({
      entryPoints: ['windows/simulation.ts'],
      bundle: true,
      platform: 'node',
      target: 'node26',
      format: 'esm',
      outfile: path.join(directory, 'simulation.mjs'),
      loader: { '.wasm': 'binary', '.lua': 'text' },
    })
    run(path.join(output, 'Check.dll'), root)
  } finally {
    fs.rmSync(work, { recursive: true, force: true, maxRetries: 3 })
  }
}
