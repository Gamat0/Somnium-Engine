// SPDX-License-Identifier: MIT
// Executa os mesmos quadros nos dois alvos e compara resultados observáveis.
import assert from 'node:assert/strict'
import { copyFileSync } from 'node:fs'
import { pathToFileURL } from 'node:url'
import { createRequire } from 'node:module'
import { build } from 'esbuild'
import path from 'node:path'

const addon = path.resolve('build/d3d12/Runtime/Somnium.Core.node')
copyFileSync(addon, 'build/Somnium.Core.node')
const raw = createRequire(import.meta.url)(addon).create()
assert.throws(() => raw.transfer(0, new Float64Array(10)), /tamanho/)
assert.throws(() => raw.transfer(2, new Float64Array(1)), /Tipo/)
assert.throws(() => raw.transfer(9, new Uint32Array([2])), /filtros/)
assert.throws(() => raw.transfer(9, new Uint32Array()), /filtros/)
assert.throws(() => raw.transfer(9, new Float32Array([1])), /filtros/)
const excessive = new Uint32Array(raw.filter_capacity() + 1)
excessive[0] = excessive.length
assert.throws(() => raw.transfer(9, excessive), /tamanho/)
raw.transfer(9, new Uint32Array([1]))
assert.equal(raw.physics(0, 2, 0, 0), -1)
assert.equal(raw.physics(0, 2, 0, 0), 0)
assert.throws(() => raw.forward(12, 32, new Float64Array(2)))
assert.throws(() => raw.control())
assert.throws(() => raw.route(1.2, 0, 0, 0))
assert.throws(() => raw.simulate(1, 0, 0, 2, 1, () => 10000))
async function backend(target) {
  const native = target === 'x64'
  const outfile = 'build/kernel-' + target + '.mjs'
  await build({
    entryPoints: ['engine/kernel.ts'],
    bundle: true,
    platform: 'node',
    format: 'esm',
    loader: { '.wasm': 'binary', '.lua': 'text' },
    outfile,
    inject: native ? ['windows/native-core.ts'] : [],
  })
  const { Kernel, kernelBackend } = await import(pathToFileURL(outfile).href)
  assert.equal(kernelBackend, native ? 'C++ x64' : 'C++ WebAssembly')
  return new Kernel()
}
const web = await backend('wasm'),
  native = await backend('x64')
const near = (a, b, tolerance = 1e-6) =>
  assert.ok(
    Number.isFinite(a) && Number.isFinite(b) && Math.abs(a - b) < tolerance,
    'Divergência numérica entre os dois núcleos, ' + a + ' e ' + b,
  )
function body(id, x, y, z, fixed = false) {
  return {
    id: String(id),
    active: true,
    position: [x, y, z],
    rotation: [0, 0, 0],
    scale: [1, 1, 1],
    collider: {
      type: fixed ? 'static' : 'dynamic',
      shape: id % 3 === 1 ? 'sphere' : 'box',
      sensor: id === 4,
      size: fixed ? [80, 1, 80] : [0.8, 0.8, 0.8],
      offset: [0, 0, 0],
      velocity: [0, 0, 0],
      mass: 1,
      bounce: 0.31,
      gravity: 1,
      mask: 65535,
      layer: 1,
    },
  }
}
function step(kernel, entities, dim, frame) {
  const ground = new Set(),
    pairs = new Set(),
    phases = []
  kernel.simulate(true, false, frame, dim, -9.81, (id, f, t, n) => {
    phases.push([id, f, t, n])
    if (id === 7) return kernel.pack(entities, dim)
    if (id === 8) kernel.unpack(entities, dim, n, ground, pairs)
  })
  return { ground, pairs, phases }
}
let collisions = 0
for (const dim of [2, 3]) {
  const objects = [body(0, 0, -0.5, 0, true)]
  for (let i = 1; i < 17; i++) objects.push(body(i, (i % 8) * 1.7, 1 + i * 0.37, dim === 2 ? 0 : (i % 2) * 2))
  const copy = structuredClone(objects)
  for (let frame = 0; frame < 720; frame++) {
    if (frame % 91 === 63) {
      const i = 1 + (frame % 16)
      objects[i].collider.velocity[1] = copy[i].collider.velocity[1] = 3.25
    }
    const a = step(web, objects, dim, frame),
      b = step(native, copy, dim, frame)
    assert.deepEqual(a, b)
    collisions += a.pairs.size
    for (let i = 0; i < objects.length; i++) {
      for (let k = 0; k < 3; k++) {
        near(objects[i].position[k], copy[i].position[k])
        near(objects[i].collider.velocity[k], copy[i].collider.velocity[k])
      }
    }
  }
}
assert.ok(collisions > 2000)
assert.equal(raw.body_stride(), 110)
let sweeps = 0
for (const dim of [2, 3]) {
  function run(...objects) {
    const state = (kernel) => {
      const copy = structuredClone(objects)
      const pairs = new Set(),
        ground = new Set()
      kernel.step(copy, dim, 1 / 60, 0, ground, pairs)
      return { objects: copy, pairs, ground }
    }
    const result = state(web)
    assert.deepEqual(result, state(native))
    sweeps++
    return result
  }
  function object(id, x, props = {}, y = 0, z = 0) {
    const obj = body(id, x, y, z, true)
    Object.assign(obj.collider, { shape: 'box', size: [0.02, 0.02, 0.02], sensor: false, bounce: 0 }, props)
    return obj
  }
  const projectile = { type: 'dynamic', velocity: [1200, 0, 0], continuous: true }
  const shot = object(1, -5, projectile)
  const gate = object(2, -2, { sensor: true })
  const wall = object(3, 0)
  const far = object(4, 2, { sensor: true })
  const baseline = run(object(1, -5.1, { ...projectile, continuous: false }), wall)
  assert.equal(baseline.pairs.size, 0)
  near(baseline.objects[0].position[0], 14.9, 0.00001)
  for (const shape of ['box', 'sphere']) {
    for (const target of ['box', 'sphere']) {
      const bullet = object(1, -5.1, { ...projectile, shape })
      const solid = object(3, 0, { shape: target })
      const zone = object(2, -2, { shape: target, sensor: true })
      for (const order of [
        [bullet, solid, zone, far],
        [far, zone, solid, bullet],
      ]) {
        const { objects, pairs } = run(...order)
        const moving = objects.find((o) => o.id === '1')
        assert.deepEqual(pairs, new Set(['1:2', '1:3']))
        near(moving.position[0], -0.02)
        near(moving.collider.velocity[0], 0)
      }
    }
  }
  const pass = run(shot, gate, far)
  assert.deepEqual(pass.pairs, new Set(['1:2', '1:4']))
  near(pass.objects[0].position[0], 15, 0.00001)
  assert.equal(pass.objects[0].collider.velocity[0], 1200)
  assert.equal(run(shot, object(3, 0, { mask: 0 })).pairs.size, 0)
  assert.equal(run(shot, object(3, 0, {}, 0, 1)).pairs.size, dim === 2 ? 1 : 0)
  const opposed = run(shot, object(3, 5, { type: 'dynamic', velocity: [-1200, 0, 0], bounce: 1 }))
  near(opposed.objects[0].position[0], -15.02, 0.00001)
  near(opposed.objects[1].position[0], 15.02, 0.00001)
  assert.deepEqual(
    opposed.objects.map((o) => o.collider.velocity[0]),
    [-1200, 1200],
  )
  const movingWall = run(object(3, 0, { type: 'kinematic', velocity: [-60, 0, 0], continuous: true }), shot)
  near(movingWall.objects[1].position[0], -1.02)
  near(movingWall.objects[1].collider.velocity[0], -60)
  const locked = run(object(1, -5, { ...projectile, locks: 1 }), wall)
  assert.equal(locked.pairs.size, 0)
  near(locked.objects[0].position[0], -5)
  const floor = run(object(1, 0, { ...projectile, velocity: [0, -1200, 0] }, 5), wall)
  assert.ok(floor.ground.has('1'))
  near(floor.objects[0].position[1], 0.02)
  // O filtro precisa atuar antes do impulso e dos sensores contínuos.
  for (const kernel of [web, native]) {
    kernel.filters.pair('1', '3', 1)
    kernel.filters.pair('2', '1', 1)
  }
  const free = run(far, gate, wall, shot)
  assert.deepEqual(free.pairs, new Set(['1:4']))
  near(free.objects[3].position[0], 15, 1e-5)
  assert.equal(run(object(1, 0, { ...projectile, velocity: [0, -1200, 0] }, 5), wall).ground.size, 0)
  const overlap = object(1, -0.01, { type: 'dynamic' })
  const joint = {
    kind: 'fixed',
    target: '3',
    anchor: [0, 0, 0],
    distance: 0,
    stiffness: 0,
    damper: 0,
    connected: true,
  }
  const linked = object(1, -1, { type: 'dynamic', joint })
  near(run(overlap, wall).objects[0].position[0], -0.01)
  near(run(linked, wall).objects[0].position[0], 0)
  for (const kernel of [web, native]) {
    kernel.filters.pair('3', '1', 0)
    kernel.filters.layerMask(dim, 0, 0xfffb)
  }
  near(run(overlap, wall).objects[0].position[0], -0.02)
  assert.deepEqual(run(linked, wall).pairs, new Set(['1:3']))
  joint.connected = false
  assert.equal(run(linked, wall).pairs.size, 0)
  // Camadas 0 e 2 bloqueadas. Um corpo da camada 0 e 1 ainda pode
  // alcançar a camada 2 se a máscara da parede aceitar a camada 1.
  const mixed = object(1, -5, { ...projectile, layer: 3 })
  const tagged = object(3, 0, { layer: 4 })
  assert.equal(run(shot, gate, tagged).pairs.size, 0)
  assert.deepEqual(run(mixed, tagged).pairs, new Set(['1:3']))
  assert.equal(run(mixed, object(3, 0, { layer: 4, mask: 1 })).pairs.size, 0)
  for (const kernel of [web, native]) kernel.filters.clear()
  assert.deepEqual(run(shot, gate, tagged).pairs, new Set(['1:2', '1:3']))
  // Duas paredes a 1,00 de cada lado. O corpo conserva o deslocamento restante após dez rebotes.
  const ping = run(object(1, 0, { ...projectile, bounce: 1 }), object(2, 1.02), object(3, -1.02))
  assert.deepEqual(ping.pairs, new Set(['1:2', '1:3']))
  near(ping.objects[0].position[0], 0, 0.00001)
  near(ping.objects[0].collider.velocity[0], 1200)
  // Caminho diagonal que passa pelo canto da AABB expandida, mas fora do arredondamento.
  const diagonal = { ...projectile, velocity: [1200, 1200, 0], shape: 'sphere' }
  assert.equal(run(object(1, -5, diagonal, -4.962), wall).pairs.size, 0)
  assert.equal(run(object(1, -5, diagonal, -4.968), wall).pairs.size, 1)
  for (const [policy, value] of Object.entries({
    default: 0.8,
    average: 0.5,
    minimum: 0.2,
    multiply: 0.16,
    maximum: 0.8,
  })) {
    const { objects } = run(
      object(1, -5, { ...projectile, bounce: 0.8, bounceCombine: policy }),
      object(3, 0, { bounce: 0.2 }),
    )
    near(objects[0].collider.velocity[0], -1200 * value, 0.001)
  }
  const slide = run(
    // Isole o teste de combinação de atrito do torque e dos contatos subsequentes.
    object(1, -5, { ...projectile, rotationLocks: 7, friction: 0.05, frictionCombine: 'average', velocity: [1200, 200, 0] }),
    object(3, 0, { friction: 0.1, frictionCombine: 'minimum', size: [0.02, 10, 1] }),
  )
  near(slide.objects[0].collider.velocity[1], 140, 0.001)
  const vertical = object(3, 0, { shape: 'capsule', size: [0.02, 0.2, 0.02] })
  const horizontal = { shape: 'capsule', size: [0.12, 0.02, 0.02], capsuleAxis: 'x' }
  for (const form of [{ shape: 'box' }, { shape: 'sphere' }, horizontal]) {
    const contact = run(object(1, -5.1, { ...form, ...projectile }, 0.08), vertical)
    assert.equal(contact.pairs.size, 1)
    near(contact.objects[0].position[0], form === horizontal ? -0.07 : -0.02)
    const reverse = run(vertical, object(1, -5.1, { ...form, ...projectile }, 0.08))
    near(reverse.objects[1].position[0], contact.objects[0].position[0])
    const resting = run(object(1, 0, { ...form, type: 'dynamic' }, 0.105), vertical)
    assert.ok(resting.ground.has('1'))
    near(resting.objects[0].position[1], 0.11)
  }
  const capsule = (y, z) => object(1, -5.1, { ...projectile, ...horizontal, sensor: true }, y, z)
  assert.equal(run(capsule(0.12, 0), vertical).pairs.size, 0)
  assert.equal(run(capsule(0.109, 0), vertical).pairs.size, 1)
  if (dim === 3) {
    const depthCapsule = object(3, 0, { shape: 'capsule', capsuleAxis: 'z', size: [0.02, 0.02, 0.2] })
    assert.equal(run(capsule(0.015, 0.075), depthCapsule).pairs.size, 1)
    assert.equal(run(capsule(0.015, 0.109), depthCapsule).pairs.size, 0)
    const reversed = object(3, 0, { shape: 'capsule', capsuleAxis: 'x', size: [1, 1, 1] })
    reversed.scale = [-2, 0.2, 0.3]
    reversed.collider.offset = [0.4, 0, 0]
    near(run(shot, reversed).objects[0].position[0], -0.61)
  }
  function query(shape, origin, dir, size, distance, area = false) {
    function test({ queries: core }) {
      assert.equal(core.query_begin(dim, area ? 0 : 1, distance, ...origin, ...dir), 1)
      const hit = core.query_test(shape, 0, 0, 0, 0, 0, 0, 1, 1, 1, ...size)
      return area || !hit ? hit : [...new Float64Array(core.memory.buffer, core.query_buffer(), 7)]
    }
    const result = test(web)
    assert.deepEqual(result, test(native))
    return result
  }
  const alongY = (origin, direction, range = 10, area = false) =>
    query(3, origin, direction, [2, 6, 2], range, area)
  const x = [1, 0, 0],
    floorRay = [0, -1, 0]
  const shoulder = alongY([-5, 2.6, 0], x)
  near(shoulder[0], 4.2)
  near(shoulder[4], -0.8)
  near(shoulder[5], 0.6)
  near(alongY([-5, 1, 0], x)[0], 4)
  near(alongY([0, 5, 0], floorRay)[0], 2)
  near(alongY([0, 1, 0], x, 0)[0], 0)
  near(alongY([0, 3, 0], floorRay, 0)[5], 1)
  near(query(2, [2, 6, 0], floorRay, [6, 2, 2], 10)[0], 5)
  near(query(3, [-5, 0, 0], x, [2, 1, 2], 10)[0], 4)
  assert.equal(alongY([-5, 2.6, 0], x, 4.15), 0)
  assert.equal(alongY([1.5, 1, 0], x, 0.5, true), 1)
  assert.equal(alongY([1, 3, 0], x, 0.4, true), 0)
  assert.equal(alongY([1, 3, 0], x, 0.42, true), 1)
  if (dim === 3) {
    near(query(4, [-5, 0, 2.6], x, [2, 2, 6], 10)[0], 4.2)
    near(alongY([-5, 1.5, 0.6], x)[0], 4.2)
    assert.equal(alongY([0.9, 1, 0.9], floorRay), 0)
  }
  if (dim === 3) {
    const ball = { ...projectile, shape: 'sphere', sensor: true }
    assert.equal(run(object(1, -5, ball, 0.018, 0.018), wall).pairs.size, 0)
    assert.equal(run(object(1, -5, ball, 0.016, 0.016), wall).pairs.size, 1)
    const depth = run(object(1, 0, { ...projectile, velocity: [0, 0, 1200] }, 0, -5), wall)
    near(depth.objects[0].position[2], -0.02)
  }
}
console.log(sweeps + ' cenários de física e consultas de cápsulas idênticos nos dois núcleos.')
// Uma cápsula oblíqua não se reduz a dois SphereCast. Confira a entrada
// contra uma segunda operação do núcleo (sobreposição estática) antes e
// depois do instante encontrado, além da paridade dos dois builds.
{
  let seed = 12345,
    contacts = 0,
    trials = 0
  function random() {
    seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0
    return seed / 4294967296
  }
  for (const dim of [2, 3]) {
    for (let i = 0; i < 500; ++i) {
      const shape = i % (2 + dim)
      const target = [shape, 0, 0, 0, 0, 0, 0, 1, 1, 1, 0.2 + random(), 0.5 + 2 * random(), 0.2 + random()]
      const origin = [-5, -2 + 3 * random(), dim === 2 ? 0 : -1 + random()]
      const segment = [random(), 2 * random(), dim === 2 ? 0 : 2 * random()]
      const direction = [1, (random() - 0.5) * 0.2, dim === 2 ? 0 : (random() - 0.5) * 0.2]
      const radius = 0.1 + random()
      const rotation = [dim === 2 ? 0 : random(), dim === 2 ? 0 : random(), random(), random()]
      for (const box of [true, false]) {
        function run({ queries: core }) {
          assert.equal(core.query_begin(dim, box ? 1 : 6, 10, ...origin, ...direction), 1)
          assert.equal(
            box
              ? core.query_box(radius, 0.8, 0.2, ...rotation, 0)
              : core.query_capsule(...segment, radius, 0),
            1,
          )
          if (!core.query_test(...target)) return []
          return [...new Float64Array(core.memory.buffer, core.query_buffer(), 7)]
        }
        const a = run(web),
          b = run(native)
        ++trials
        assert.equal(a.length, b.length)
        if (!a.length) continue
        ++contacts
        a.forEach((x, j) => near(x, b[j], 1e-8))
        near(Math.hypot(...a.slice(4)), 1)
        assert.ok(a[0] > 0 && a[0] <= 10)
        function intersects(time) {
          const center = origin.map((v, k) => v + (time * direction[k]) / Math.hypot(...direction))
          const core = web.queries
          assert.equal(core.query_begin(dim, box ? 0 : 3, box ? 0 : radius, ...center, ...segment), 1)
          if (box) assert.equal(core.query_box(radius, 0.8, 0.2, ...rotation, 0), 1)
          return core.query_test(...target)
        }
        assert.equal(intersects(a[0] - 1e-6), 0)
        assert.equal(intersects(a[0] + 1e-6), 1)
      }
    }
  }
  assert.ok(contacts > 500)
  console.log(
    trials + ' varreduras com caixas e cápsulas nos dois destinos, ' + contacts + ' contatos validados.',
  )
}
let constrained = 0
for (const dim of [2, 3])
  for (const kind of ['fixed', 'distance', 'rope', 'spring']) {
    const dynamic = body(1, -1.3, 0.3, dim === 2 ? 0 : 1)
    const reference = body(2, 1, 2, 0)
    Object.assign(dynamic.collider, {
      friction: 0.65,
      drag: 0.5,
      locks: dim === 2 ? 0 : 4,
      velocity: [-0.3, 1, 0.4],
      joint: {
        kind,
        target: '2',
        anchor: [0, 1.5, 0],
        distance: 2.25,
        stiffness: 72,
        damper: 7,
        connected: false,
      },
    })
    Object.assign(reference.collider, { type: 'kinematic', velocity: [0.15, 0.2, 0] })
    const a = [dynamic, reference],
      b = structuredClone(a)
    for (let i = 0; i < 300; ++i) {
      if (i === 150) {
        a.reverse()
        b.reverse()
      }
      assert.deepEqual(step(web, a, dim, i), step(native, b, dim, i))
      for (let n = 0; n < 2; n++)
        for (let k = 0; k < 3; ++k) {
          near(a[n].position[k], b[n].position[k])
          near(a[n].collider.velocity[k], b[n].collider.velocity[k])
        }
      if (dim === 3) near(dynamic.position[2], 1)
      if (kind === 'fixed') near(dynamic.position[1], reference.position[1] + 1.5)
      if (kind === 'distance' || kind === 'rope') {
        const length = Math.hypot(
          ...dynamic.position.slice(0, dim).map((v, k) => v - reference.position[k] - (k === 1 ? 1.5 : 0)),
        )
        if (kind === 'distance') near(length, 2.25, 2e-4)
        else assert.ok(length < 2.2502)
      }
      constrained++
    }
  }
console.log(constrained + ' passos com quatro juntas, âncoras móveis, travas e reordenação dos corpos OK.')
function animation(kernel, t) {
  const clip = kernel.animations
  const keys = new Float64Array(clip.memory.buffer, clip.animation_keys() + 96, 16)
  keys.set([0, 3, 1, 1, 2, 13, 1, 0, 0, 40, 7, 0, 2, 45, 7, 2])
  const mask = clip.animation_sample(3, 4, t, 2, 1, 1)
  assert.equal(mask, 130)
  const data = new Float64Array(clip.memory.buffer, clip.animation_result(), 14)
  return [data[0], data[1], data[2], data[4], data[10]]
}
for (let i = 0; i < 960; i++) {
  const x = animation(web, i / 60),
    y = animation(native, i / 60)
  x.forEach((v, j) => near(v, y[j], 1e-11))
  const vector = (q) => new Float64Array(q.memory.buffer, q.query_forward(Math.sin(i) * 80, i), 3)
  const a = vector(web.queries),
    b = vector(native.queries)
  for (let k = 0; k < 3; k++) near(a[k], b[k], 1e-12)
}
web.dispose()
native.dispose()
console.log(
  'C++ x64 e WebAssembly · 1.440 passos em 2D/3D · ' +
    collisions +
    ' contatos · 960 amostras de animação e câmera · tipos e limites da ponte OK.',
)
