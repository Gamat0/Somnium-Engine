// SPDX-License-Identifier: MIT
import { execFileSync } from 'node:child_process'
import { mkdtempSync, writeFileSync } from 'node:fs'
import { resolve } from 'node:path'
const root = process.cwd()
const cwd = mkdtempSync(resolve('build/multiplayer-'))
const dotnet = resolve('.deps/dotnet')
writeFileSync(
  resolve(cwd, 'Network.csproj'),
  `<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0-windows</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms><ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable><NuGetAudit>false</NuGetAudit><AllowUnsafeBlocks>true</AllowUnsafeBlocks>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="../../managed/windows/Runtime/*.cs" />
    <Compile Include="../../tests/multiplayer/NetworkTests.cs" />
  </ItemGroup>
</Project>`,
)
execFileSync(resolve(dotnet, 'dotnet.exe'), ['run', '-c', 'Release', '--', root], {
  cwd,
  windowsHide: true,
  timeout: 120000,
  stdio: 'inherit',
  env: {
    ...process.env,
    DOTNET_ROOT: dotnet,
    DOTNET_CLI_HOME: resolve('.deps/dotnet_home'),
    DOTNET_CLI_TELEMETRY_OPTOUT: '1',
    DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
    NUGET_PACKAGES: resolve('.deps/nuget'),
  },
})
