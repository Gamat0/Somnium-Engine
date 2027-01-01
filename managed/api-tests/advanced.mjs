// SPDX-License-Identifier: MIT
// Compila e executa os blocos completos do manual de tempo e espaço no runtime do editor.
import { readFileSync } from 'node:fs'
import assert from 'node:assert/strict'
import { net, vm } from './environment.mjs'

const docs = readFileSync(new URL('../../docs/CSharp-Runtime.md', import.meta.url), 'utf8')
const samples = Array.from(docs.matchAll(/^```csharp\r?\n([\s\S]*?)^```/gm), ([, code]) => {
  const id = /public class (\w+)/.exec(code)[1]
  return { name: id + '.cs', id, code }
})
assert.deepEqual(samples.map((s) => s.id), ['AimAt', 'Pulse', 'Beacon', 'Lift'])
const result = JSON.parse(vm.Compile(JSON.stringify(samples)))
assert.deepEqual(result.diagnostics, [])
assert(result.ok)
assert.equal(result.types.length, samples.length)
const aim = result.types.find((type) => type.name === 'AimAt')
assert.equal(aim.fields.find((field) => field.name === 'speed').max, 720)

const errors = []
const colors = []
let liftColor = ''
let targetVisible = true
const rotation = { mount: [0, 45, 0] }
const scale = { light: [2, 4, 8] }
const positions = { target: [9, 3, 0] }
const zero = [0, 0, 0]
const one = [1, 1, 1]
net.setModuleImports('somnium', {
  command(op, id, text, x, y, z) {
    switch (op) {
      case 'find':
        return text
      case 'has':
        return text === 'mesh' ? '1' : '0'
      case 'query':
        assert.equal(id, 'ray3')
        assert.equal(text, '65535,1,8,0,0,-1')
        // Mesmo identificador e tipo de forma que managedQuery envia ao C#.
        return targetVisible ? 'target@box|2|0,0,-2|0,0,1' : ''
      case 'setColor':
        if (id === 'lift') liftColor = text
        else colors.push([id, text])
        break
      case 'exists':
      case 'active':
      case 'activeInHierarchy':
        return '1'
      case 'parent':
        return id === 'turret' ? 'mount' : ''
      case 'rotation':
        return (rotation[id] || zero).join(',')
      case 'setRotation':
        rotation[id] = [x, y, z]
        break
      case 'scale':
        return (scale[id] || one).join(',')
      case 'setScale':
        scale[id] = [x, y, z]
        break
      case 'position':
        return (positions[id] || zero).join(',')
      case 'setPosition':
        positions[id] = [x, y, z]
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
const turret = entity('turret', 'AimAt', { target: 'target', speed: 90 })
const light = entity('light', 'Pulse')
const sensor = entity('sensor', 'Beacon')
const lift = entity('lift', 'Lift')
vm.Sync(JSON.stringify([turret, light, sensor, lift]))
let frame = 0
function step(until) {
  while (frame < until) {
    frame++
    vm.Tick(1 / 60, frame / 60, frame)
    vm.Late()
  }
  assert.deepEqual(errors, [])
}
step(30)
assert.deepEqual(positions.lift, [0, 1, 0])
assert.equal(liftColor, '#800080')
assert.equal(colors.length, 5)
assert.deepEqual(colors[0], ['sensor', '#ff8000'])
vm.Event('sensor', 'OnClick', '')
assert.deepEqual(scale.light, [2, 4, 8])
assert(Math.abs(rotation.turret[1] - 315) < 0.001)
step(31)
assert.deepEqual(scale.light, [2.5, 5, 10])
step(42)
assert.deepEqual(scale.light, [2.5, 5, 10])
step(43)
assert.deepEqual(scale.light, [2, 4, 8])
vm.Event('light', 'OnClick', '')
step(48)
vm.Event('light', 'OnClick', '')
step(59)
assert.deepEqual(scale.light, [2.5, 5, 10])
step(60)
assert.deepEqual(positions.lift, [0, 2, 0])
assert.equal(liftColor, '#ff0000')
assert.equal(colors.length, 5)
targetVisible = false
vm.Event('sensor', 'OnClick', '')
step(61)
assert.equal(colors.length, 6)
assert.deepEqual(colors.at(-1), ['sensor', '#808080'])
assert.deepEqual(scale.light, [2, 4, 8])
step(100)
assert(Math.abs(rotation.turret[1] - 225) < 0.001)
vm.Event('light', 'OnClick', '')
assert.deepEqual(scale.light, [2.5, 5, 10])
vm.Sync(JSON.stringify([turret, lift]))
assert.deepEqual(scale.light, [2, 4, 8])
const total = colors.length
step(120)
assert.deepEqual(positions.lift, [0, 0, 0])
assert.equal(liftColor, '#0000ff')
assert.equal(colors.length, total)
vm.Reset()
assert.deepEqual(errors, [])
console.log('Quatro exemplos de docs/CSharp-Runtime.md compilados e executados em .NET WebAssembly.')
