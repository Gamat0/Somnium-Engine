// SPDX-License-Identifier: MIT
// Ensaio direto da biblioteca, sem montar o editor, o simulador ou as distribuições.
import { execFileSync } from 'node:child_process'
import { mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs'
import { join, resolve } from 'node:path'

const home = resolve('.deps/dotnet')
mkdirSync(resolve('build'), { recursive: true })
const work = mkdtempSync(resolve('build/api-random-'))
const example = readFileSync(resolve('docs/Aleatoriedade-Windows.md'), 'utf8').split('```csharp')[1]?.split('```')[0]
if (!example) throw new Error('O exemplo Pedra.cs está ausente da documentação.')
writeFileSync(join(work, 'Pedra.cs'), example)
const env = {
  ...process.env, DOTNET_ROOT: home, DOTNET_CLI_HOME: resolve('.deps/dotnet_home'),
  NUGET_PACKAGES: resolve('.deps/nuget'), DOTNET_CLI_TELEMETRY_OPTOUT: '1', DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
}
function run(...args) {
  execFileSync(join(home, process.platform === 'win32' ? 'dotnet.exe' : 'dotnet'), args,
    { env, cwd: work, timeout: 120000, windowsHide: true, stdio: 'inherit' })
}
writeFileSync(join(work, 'ApiRandom.csproj'), '<Project Sdk="Microsoft.NET.Sdk">' +
  '<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>' +
  '<Nullable>enable</Nullable><ImplicitUsings>disable</ImplicitUsings><InvariantGlobalization>true</InvariantGlobalization>' +
  '</PropertyGroup><ItemGroup><ProjectReference Include="../../managed/api/Somnium.csproj" />' +
  '<Compile Include="../../tests/api-random/Checks.cs"/></ItemGroup></Project>')
run('build', 'ApiRandom.csproj', '-c', 'Release', '--artifacts-path', join(work, 'out'), '--nologo', '-v:q',
  '-p:UseSharedCompilation=false', '-p:NuGetAudit=false', '-p:RestoreLockedMode=true')
run(join(work, 'out/bin/ApiRandom/release/ApiRandom.dll'))
