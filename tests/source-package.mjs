// SPDX-License-Identifier: MIT
// Compare a árvore preparada no Git com os bytes do pacote redistribuível.
// Não cria commits nem precisa de rede. Um caminho ignorado não passa por
// esta verificação se for incluído no índice à força.
import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { createHash } from 'node:crypto'
import { unzipSync } from 'fflate'

const { version } = JSON.parse(readFileSync('package.json'))
const root = 'Somnium-' + version + '-Fonte'
const filename = root + '.zip'
const archive = readFileSync(join('release', filename))
const digest = createHash('sha256').update(archive).digest('hex')
const sums = readFileSync(join('release', 'SHA256SUMS-' + version + '.txt'), 'utf8')
assert.ok(sums.split(/\r?\n/).includes(digest + '  ' + filename), 'Recrie o pacote para atualizar o SHA-256.')

const source = new Map()
for (const [name, bytes] of Object.entries(unzipSync(archive))) {
  assert.ok(name.startsWith(root + '/') && !name.includes('..') && !name.includes('\\'), name)
  const path = name.slice(root.length + 1)
  assert.ok(
    !/(?:^|\/)(?:\.local|\.git|\.deps|\.env|node_modules|reports|release|dist|build|\.Somnium-Lixeira)(?:\/|$)/i.test(
      path,
    ),
    path,
  )
  assert.ok(
    !/\.(?:lnk|somnium|pem|key|pfx|p12|exe|zip)$/i.test(path) && path !== 'art/brand/SOMNIUM.png',
    path,
  )
  source.set(path, bytes)
}
const git = (...args) =>
  execFileSync('git', args, { encoding: 'utf8', maxBuffer: 8 * 1024 * 1024, windowsHide: true })
const objectFormat = git('rev-parse', '--show-object-format').trim()
const index = new Map()
for (const item of git('ls-files', '--stage', '-z').split('\0').filter(Boolean)) {
  const entry = /^(100644|100755) ([a-f0-9]+) 0\t(.+)$/u.exec(item)
  assert.ok(entry, 'Entrada inesperada no índice do Git.')
  index.set(entry[3], entry[2])
}
const only = (a, b) => Array.from(a.keys()).filter((k) => !b.has(k))
assert.deepEqual(only(index, source), [], 'Arquivos do índice fora do pacote')
assert.deepEqual(only(source, index), [], 'Arquivos do pacote ausentes no índice')
const different = []
for (const [path, bytes] of source) {
  const id = createHash(objectFormat)
    .update('blob ' + bytes.length + '\0')
    .update(bytes)
    .digest('hex')
  if (id !== index.get(path)) different.push(path)
}
assert.deepEqual(different, [], 'Conteúdo diferente no índice e no pacote')
console.log(filename + ' • ' + source.size + ' arquivos idênticos ao índice do Git. SHA-256 ' + digest)
