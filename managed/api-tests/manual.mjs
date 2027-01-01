// SPDX-License-Identifier: MIT
// Executa os quatro blocos C# do manual no mesmo runtime WebAssembly do editor.
import { readFileSync } from 'node:fs'
import assert from 'node:assert/strict'
import { net, vm } from './environment.mjs'

const docs = readFileSync(new URL('../../docs/CSharp.md', import.meta.url), 'utf8')
const samples = Array.from(docs.matchAll(/^```csharp\r?\n([\s\S]*?)^```/gm), ([, code]) => {
  const id = /public class (\w+)/.exec(code)[1]
  return { name: id + '.cs', id, code }
})
assert.equal(samples.length, 4)
const result = JSON.parse(vm.Compile(JSON.stringify(samples)))
assert.deepEqual(result.diagnostics, [])
assert(result.ok)
assert.equal(result.types.length, samples.length)
const spin = result.types.find((t) => t.name === 'Spin')
assert.equal(spin.fields[0].initial, 90)
assert.equal(spin.fields[0].max, 360)
assert.deepEqual(spin.fields[1].initial, [0, 1, 0])

// O mundo simulado devolve somente os dados usados pelos exemplos.
const errors = [],
  ops = [],
  rotation = new Map(),
  at = new Map()
let score = 0,
  reversed = false
net.setModuleImports('somnium', {
  command(op, id, text, x, y, z) {
    ops.push(op)
    switch (op) {
      case 'has':
      case 'exists':
      case 'active':
      case 'activeInHierarchy':
        return '1'
      case 'name':
        return id
      case 'children':
        return ''
      case 'find':
        return text === '$player' ? 'player' : text
      case 'pressed':
        return text === 'use' && reversed ? '1' : '0'
      case 'score':
        return String((score += x))
      case 'rotate':
        rotation.set(id, (rotation.get(id) || 0) + y)
        break
      case 'position':
        return (at.get(id) || [0, 0, 0]).join(',')
      case 'setPosition':
        at.set(id, [x, y, z])
        break
      case 'error':
      case 'warn':
        errors.push([id, text])
        break
    }
    return ''
  },
})
vm.Load(result.assembly)
const entity = (id, className, values = {}) => ({
  id,
  components: [{ id: '1', enabled: true, className, values }],
})
const scene = [
  entity('a', 'Spin'),
  entity('b', 'Spin', { speed: 180 }),
  entity('door', 'Door'),
  entity('panel', 'Switch', { target: 'door' }),
  ...['1', '2', '3'].map((n) => entity('coin' + n, 'Coin')),
]
vm.Sync(JSON.stringify(scene))
vm.Event('panel', 'OnClick', '')
for (let frame = 1; frame <= 120; frame++) {
  vm.Tick(1 / 60, frame / 60, frame)
  vm.Late()
}
assert.deepEqual(errors, [])
assert(Math.abs(rotation.get('a') - 180) < 1e-4)
assert(Math.abs(rotation.get('b') - 360) < 1e-4)
assert.deepEqual(at.get('door'), [0, 3, 0])
reversed = true
vm.Tick(1 / 60, 121 / 60, 121)
vm.Late()
assert(Math.abs(rotation.get('a') - 178.5) < 1e-4)
assert(Math.abs(rotation.get('b') - 357) < 1e-4)
for (const key of ['coin1', 'coin2', 'coin3']) {
  vm.Event(key, 'OnTriggerEnter', 'player')
  vm.Event(key, 'OnTriggerEnter', 'player')
  vm.Remove(key)
}
assert.equal(score, 3)
assert.equal(ops.filter((op) => op === 'win').length, 1)
for (const name of ['sound', 'destroy', 'setColor']) assert.equal(ops.filter((op) => op === name).length, 3)
vm.Reset()
assert.deepEqual(errors, [])
console.log('Quatro exemplos de docs/CSharp.md compilados e executados em .NET WebAssembly.')
