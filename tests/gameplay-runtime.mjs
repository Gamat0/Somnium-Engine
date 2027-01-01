// SPDX-License-Identifier: MIT
// Testa a mesma cena nos dois núcleos sem alterar os pacotes do editor.
import { execFileSync } from 'node:child_process'
import { copyFileSync, existsSync, mkdirSync, mkdtempSync } from 'node:fs'
import { join } from 'node:path'
import { build } from 'esbuild'

export async function runGameplayTests(suite) {
  mkdirSync('build', { recursive: true })
  const dir = mkdtempSync('build/' + suite + '-')
  const library = 'build/d3d12/Runtime/Somnium.Core.node'
  const nativeReady = process.platform === 'win32' && process.arch === 'x64' && existsSync(library)
  if (process.argv.includes('--x64') && !nativeReady) throw Error('Compile o núcleo x64 do Windows primeiro.')
  for (const native of nativeReady ? [false, true] : [false]) {
    const entry = join(dir, native ? 'test-x64.mjs' : 'test-wasm.mjs')
    if (native) copyFileSync(library, join(dir, 'Somnium.Core.node'))
    await build({
      entryPoints: ['tests/' + suite + '.ts'],
      outfile: entry,
      inject: native ? ['windows/native-core.ts'] : [],
      bundle: true,
      platform: 'node',
      format: 'esm',
      loader: { '.wasm': 'binary', '.lua': 'text' },
    })
    execFileSync(process.execPath, ['--test', entry], { stdio: 'inherit', timeout: 60000, windowsHide: true })
  }
}
