// SPDX-License-Identifier: MIT
import { build } from 'esbuild'
import { zipSync, unzipSync } from 'fflate'
import { existsSync, mkdirSync, writeFileSync, readFileSync } from 'node:fs'
import { join, resolve, dirname, sep } from 'node:path'
import { pathToFileURL } from 'node:url'
import { spawnSync } from 'node:child_process'
import assert from 'node:assert/strict'

// Use somente os exemplos de teste gerados pelo navegador nesta execução.
export async function validateProjects(folder) {
  const local = resolve('.deps/dotnet', process.platform === 'win32' ? 'dotnet.exe' : 'dotnet')
  const sdk = existsSync(local) ? local : 'dotnet'
  const env = {
    ...process.env,
    DOTNET_NOLOGO: '1',
    DOTNET_CLI_TELEMETRY_OPTOUT: '1',
    DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE: 'true',
    DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
  }
  if (sdk === local) {
    env.DOTNET_ROOT = dirname(local)
    env.DOTNET_CLI_HOME = resolve('.deps/dotnet_home')
    env.NUGET_PACKAGES = resolve('.deps/nuget')
  }
  const importer = resolve(folder, 'importar.mjs')
  await build({
    entryPoints: ['engine/ide.ts'],
    outfile: importer,
    bundle: true,
    platform: 'node',
    format: 'esm',
  })
  const { readWorkspace } = await import(pathToFileURL(importer).href)
  const data = (name) => readFileSync(join(folder, name + '.zip'))
  const text = (b) =>
    Buffer.from(b)
      .toString('utf8')
      .replace(/^\uFEFF/, '')
      .replaceAll('\r\n', '\n')
  const read = (p) => text(readFileSync(p))
  const compile = (root) => {
    const r = spawnSync(
      sdk,
      [
        'build',
        'Projeto.csproj',
        '--disable-build-servers',
        '-c',
        'Release',
        '-p:NuGetAudit=false',
        '-warnaserror',
        '-v:q',
      ],
      { cwd: root, env, encoding: 'utf8', windowsHide: true, timeout: 90000 },
    )
    if (r.error) throw r.error
    assert.equal(r.status, 0, r.stdout + '\n' + r.stderr)
    assert.ok(existsSync(join(root, 'bin/Release/net10.0/Somnium.Game.dll')))
  }
  const changes = readWorkspace({ scripts: [] }, data('Scripts'))
  assert.equal(changes.length, 3)
  const files = unzipSync(data('Scripts'))
  for (const f of changes) assert.equal(f.code, text(files['Scripts/' + f.name]))
  for (const name of ['Projeto', 'Nativo']) {
    const root = resolve(folder, name)
    mkdirSync(root)
    const archive = data(name)
    const scripts = readWorkspace({ scripts: [] }, archive)
    const project = { scripts }
    assert.deepEqual(readWorkspace(project, archive), [])
    const extracted = unzipSync(archive)
    for (const [entry, bytes] of Object.entries(extracted)) {
      const out = resolve(root, entry)
      assert.ok(out.startsWith(root + sep))
      if (entry.endsWith('/')) continue
      mkdirSync(dirname(out), { recursive: true })
      writeFileSync(out, bytes, { flag: 'wx' })
    }
    writeFileSync(
      join(root, 'NuGet.Config'),
      '<configuration><packageSources><clear/></packageSources></configuration>',
    )
    compile(root)
    const generated = (f) =>
      read(join(root, 'Gerados/Somnium.Compiler/Somnium.Compiler.WorkspaceGenerator', f))
        .split('\n')
        .slice(2)
        .join('\n')
    if (name === 'Projeto') {
      assert.equal(scripts.length, 3)
      for (const f of scripts) {
        assert.equal(read(join(root, 'Scripts', f.name)), f.code)
        assert.equal(generated(f.name), text(files['Scripts/' + f.name]))
      }
      const edited = read(join(root, 'Scripts/Sonda.cs')).replace('8f);', '16f);')
      assert.match(edited, /16f\);/)
      writeFileSync(join(root, 'Scripts/Sonda.cs'), edited)
      compile(root)
      assert.match(generated('Sonda.cs'), /16f\);/)
      extracted['Scripts/Sonda.cs'] = Buffer.from(edited)
      const delta = readWorkspace(project, zipSync(extracted))
      assert.equal(delta.length, 1)
      assert.equal(delta[0].id, scripts.find((f) => f.name === 'Sonda.cs').id)
      assert.equal(delta[0].code, edited)
    } else {
      assert.equal(scripts.length, 1)
      assert.ok(!existsSync(join(root, 'Gerados')))
    }
    console.log(name + ' • .NET 10 compilado sem fontes NuGet e com avisos tratados como erros.')
  }
  console.log(
    'Código gerado conferido nos três componentes. Edição, recompilação e reimportação com ID preservado OK.',
  )
}
