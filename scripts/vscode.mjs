// SPDX-License-Identifier: MIT
// A extensão tem seu próprio runtime. Não toca no Player nem nos binários da engine.
import fs from 'node:fs'
import path from 'node:path'
import { execFileSync } from 'node:child_process'
import { Resvg } from '@resvg/resvg-js'
import { zipSync, unzipSync } from 'fflate'

const out = path.resolve('build/vscode')
const src = 'extensions/vscode'
const config = JSON.parse(fs.readFileSync(src + '/package.json', 'utf8'))
const root = path.resolve('.deps/dotnet')
const sdk = path.join(root, process.platform === 'win32' ? 'dotnet.exe' : 'dotnet')
const local = fs.existsSync(sdk)
const run = (...args) =>
  execFileSync(local ? sdk : 'dotnet', args, {
    env: {
      ...process.env,
      ...(local
        ? {
            DOTNET_ROOT: root,
            DOTNET_CLI_HOME: path.resolve('.deps/dotnet_home'),
            NUGET_PACKAGES: path.resolve('.deps/nuget'),
          }
        : {}),
      DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
      DOTNET_CLI_TELEMETRY_OPTOUT: '1',
      DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE: '1',
      DOTNET_NOLOGO: '1',
    },
    stdio: 'inherit',
    windowsHide: true,
  })
fs.mkdirSync(out, { recursive: true })
run('restore', 'managed/vscode', '--locked-mode')
run('publish', 'managed/vscode', '-c', 'Release', '--no-restore', '-o', path.join(out, 'publish'))
const framework = path.join(out, 'publish/wwwroot/_framework')
const entries = {}
const write = (name, bytes) => {
  entries[name] = [Buffer.from(bytes), { mtime: new Date(2000, 0, 1) }]
}
for (const file of [
  'extension.cjs',
  'providers.cjs',
  'session.cjs',
  'help.cjs',
  'fixes.cjs',
  'service.mjs',
  'package.json',
  'README.md',
])
  write('extension/' + file, fs.readFileSync(src + '/' + file))
write('extension/LICENSE.txt', fs.readFileSync('LICENSE'))
for (const file of ['DotNet.txt', 'DotNet-NOTICES.txt', 'Roslyn.txt'])
  write('extension/licenses/' + file, fs.readFileSync('licenses/' + file))
const icon = new Resvg(fs.readFileSync('art/mark-small.svg'), { fitTo: { mode: 'width', value: 256 } })
write('extension/somnium.png', icon.render().asPng())
write('extension/framework/package.json', '{"type":"module"}')
for (const file of fs.readdirSync(framework).sort()) {
  if (/\.(dll|wasm|js)$/.test(file))
    write('extension/framework/' + file, fs.readFileSync(path.join(framework, file)))
}

// VSIX é um pacote OPC. Uma lista explícita mantém o SDK, fontes de trabalho,
// preferências e projetos de teste fora do pacote entregue ao usuário.
const xml = (s) => s.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('"', '&quot;')
write(
  'extension.vsixmanifest',
  `<?xml version="1.0" encoding="utf-8"?>
<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011">
  <Metadata>
    <Identity Language="pt-BR" Id="${xml(config.name)}" Version="${xml(config.version)}" Publisher="${xml(config.publisher)}"/>
    <DisplayName>${xml(config.displayName)}</DisplayName>
    <Description xml:space="preserve">${xml(config.description)}</Description>
    <Tags>${config.keywords.join(',')}</Tags>
    <Categories>${config.categories.join(',')}</Categories>
    <Properties>
      <Property Id="Microsoft.VisualStudio.Code.Engine" Value="${xml(config.engines.vscode)}"/>
      <Property Id="Microsoft.VisualStudio.Code.ExtensionKind" Value="workspace"/>
    </Properties>
    <License>extension/LICENSE.txt</License>
    <Icon>extension/somnium.png</Icon>
  </Metadata>
  <Installation><InstallationTarget Id="Microsoft.VisualStudio.Code"/></Installation>
  <Dependencies/>
  <Assets>
    <Asset Type="Microsoft.VisualStudio.Code.Manifest" Path="extension/package.json" Addressable="true"/>
    <Asset Type="Microsoft.VisualStudio.Services.Content.Details" Path="extension/README.md" Addressable="true"/>
    <Asset Type="Microsoft.VisualStudio.Services.Content.License" Path="extension/LICENSE.txt" Addressable="true"/>
    <Asset Type="Microsoft.VisualStudio.Services.Icons.Default" Path="extension/somnium.png" Addressable="true"/>
  </Assets>
</PackageManifest>`,
)
const mime = {
  vsixmanifest: 'text/xml',
  md: 'text/markdown',
  txt: 'text/plain',
  png: 'image/png',
  json: 'application/json',
  js: 'application/javascript',
  mjs: 'application/javascript',
  cjs: 'application/javascript',
  wasm: 'application/wasm',
  dll: 'application/octet-stream',
}
write(
  '[Content_Types].xml',
  `<?xml version="1.0" encoding="utf-8"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
${Object.entries(mime)
  .map(([suffix, type]) => `  <Default Extension="${suffix}" ContentType="${type}"/>`)
  .join('\n')}
</Types>`,
)
const packed = zipSync(entries, { level: 6 })
const read = unzipSync(packed)
for (const [key, [bytes]] of Object.entries(entries)) {
  if (!bytes.equals(read[key])) throw Error('Entrada VSIX inválida em ' + key)
}
const file = path.join(out, config.name + '-' + config.version + '.vsix')
fs.writeFileSync(file, packed)
console.log(file, (packed.length / 1048576).toFixed(2), 'MiB')
