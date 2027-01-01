// SPDX-License-Identifier: MIT
// Exercita o editor e o compilador em um diretório descartável, sem GPU ou janela visível.
import fs from 'node:fs'
import path from 'node:path'
import { execFileSync } from 'node:child_process'
import { build } from 'esbuild'
import assert from 'node:assert/strict'

const root = process.cwd()
const runtime = path.resolve('build/d3d12/Runtime')
const work = fs.mkdtempSync(path.resolve('build/script-check-'))
const dotnet = path.resolve('.deps/dotnet')
const run = (...args) =>
  execFileSync(path.join(dotnet, 'dotnet.exe'), args, {
    cwd: work,
    stdio: 'inherit',
    windowsHide: true,
    timeout: 180000,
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
  const output = 'bin/Debug/net10.0-windows'
  const directory = path.join(work, output, 'Runtime')
  fs.cpSync(runtime, directory, { recursive: true })
  await build({
    entryPoints: ['windows/simulation.ts'],
    bundle: true,
    platform: 'node',
    target: 'node26',
    format: 'esm',
    outfile: path.join(directory, 'simulation.mjs'),
    loader: { '.wasm': 'binary', '.lua': 'text' },
  })
  fs.writeFileSync(
    path.join(work, 'Check.csproj'),
    `<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
      <OutputType>Exe</OutputType><TargetFramework>net10.0-windows</TargetFramework>
      <UseWindowsForms>true</UseWindowsForms><AllowUnsafeBlocks>true</AllowUnsafeBlocks>
      <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
      <StartupObject>Somnium.Windows.ScriptChecks</StartupObject>
      <UseSharedCompilation>false</UseSharedCompilation><NuGetAudit>false</NuGetAudit>
    </PropertyGroup>
    <ItemGroup>
      <Compile Include="../../managed/windows/Runtime/*.cs" />
      <Compile Include="../../managed/windows/Rendering/*.cs" />
      <Compile Include="../../managed/windows/Script*.cs" />
      <Compile Include="../../managed/windows/Ui.cs" />
      <Compile Include="../../tests/ScriptChecks.cs" />
    </ItemGroup>
  </Project>`,
  )
  run('build', 'Check.csproj', '--nologo', '-v:q')
  run(path.join(output, 'Check.dll'), root)
  const folder = fs.readFileSync(path.join(work, 'export.txt'), 'utf8')
  run('build', path.join(folder, 'Projeto.csproj'), '--nologo', '-v:q', '-p:NuGetAudit=false')
  for (const key of ['pipelines', 'impact']) {
    const raw = fs.readFileSync(path.join(work, 'ide-' + key + '.txt'), 'utf8')
    const dir = path.dirname(path.dirname(raw))
    const copy = path.join(
      dir,
      'Gerados',
      'Somnium.Compiler',
      'Somnium.Compiler.WorkspaceGenerator',
      path.basename(raw),
    )
    const original = fs.readFileSync(raw, 'utf8')
    assert.match(original, /using UnityEngine;/)
    for (const value of [41, 42]) {
      const edited = original.replace('revisaoExterna = 41', 'revisaoExterna = ' + value)
      fs.writeFileSync(raw, edited)
      run(
        'build',
        path.join(dir, 'Projeto.csproj'),
        '--nologo',
        '-v:q',
        '-p:NuGetAudit=false',
        '-p:UseSharedCompilation=false',
      )
      assert.equal(fs.readFileSync(raw, 'utf8'), edited)
      const result = fs.readFileSync(copy, 'utf8')
      assert.match(result, /: SomniumBehaviour/)
      assert.ok(result.includes('revisaoExterna = ' + value))
    }
  }
  console.log('Scripts C# • editor, campos, análise, conflitos e projeto .NET 10 verificados.')
} finally {
  fs.rmSync(work, { recursive: true, force: true, maxRetries: 3 })
}
