// Os recursos são arrays binários locais. Não há servidor, CDN ou instalações no computador do jogador.
import { unzipSync } from 'fflate'
const decode = (text) => {
  if (Uint8Array.fromBase64) return Uint8Array.fromBase64(text)
  const raw = atob(text)
  const data = new Uint8Array(raw.length)
  for (let i = 0; i < raw.length; ++i) data[i] = raw.charCodeAt(i)
  return data
}
globalThis.somniumNet = async (runtime, compiler, command) => {
  // Informa ao carregador .NET que este Worker abriga sua própria instância principal.
  globalThis.dotnetSidecar = true
  globalThis.somniumEditor = !!compiler
  const files = unzipSync(decode(runtime))
  if (compiler) Object.assign(files, unzipSync(decode(compiler)))
  const { dotnet } = await import('./dotnet.js')
  const net = await dotnet
    .withConfig({ maxParallelDownloads: 256 })
    .withResourceLoader((type, name) => {
      if (name.endsWith('.js')) return name
      if (!Object.hasOwn(files, name)) throw Error('Recurso .NET ausente — ' + name)
      return Promise.resolve(
        new Response(files[name], {
          headers: {
            'Content-Type': name.endsWith('.wasm') ? 'application/wasm' : 'application/octet-stream',
          },
        }),
      )
    })
    .create()
  net.setModuleImports('somnium', { command })
  const api = (await net.getAssemblyExports('Somnium.VM.dll')).Somnium.VM.Bridge
  if (compiler) {
    const references = [
      'System.Private.CoreLib',
      'System.Runtime',
      'System.Collections',
      'System.Linq',
      'System.Console',
      'System.Numerics.Vectors',
      'System.ObjectModel',
      'System.Runtime.Extensions',
      'System.Text.Json',
      'System.Text.RegularExpressions',
      'netstandard',
      'Somnium',
    ]
    for (const name of references) api.AddReference(files[name + '.dll'])
    api.AddToolReference(files['Somnium.Editor.dll'])
  }
  for (const name of Object.keys(files)) delete files[name]
  return api
}
