// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { ContactFrame } from '../engine/contact-frame'
import { STEP } from '../engine/input'
import { Kernel } from '../engine/kernel'
import { MeshContacts } from '../engine/mesh-contact'
import { entity, part, project, vec, type Entity } from '../engine/model'
import { TerrainContacts } from '../engine/terrain-contact'
import { World } from '../engine/world'

function near(value: number, reference: number, tolerance = 2e-5) {
  assert.ok(Math.abs(value - reference) < tolerance, `${value} em vez de ${reference}`)
}

function floor(kind: 'terrain' | 'mesh', height: number, score: number, sensor = false) {
  const e = entity(kind, {
    position: vec(0, height, 0),
    rules: [{ when: 'enter', test: 'Corpo', action: 'add', value: String(score), once: false, target: '' }],
  })
  if (kind === 'terrain') {
    e.scale = vec(16, 1, 16)
    e.terrain = part('terrain', { detail: 2, heights: Array(9).fill(0), solid: true })
    if (sensor) e.collider = part('collider', { sensor })
  } else {
    e.collider = part('collider', {
      sensor,
      triangleMesh: {
        vertices: [vec(-8, 0, -8), vec(8, 0, -8), vec(8, 0, 8), vec(-8, 0, 8)],
        indices: [0, 1, 2, 0, 2, 3],
      },
    })
  }
  return e
}

function simulate(surfaces: Entity[], init: (body: Entity, w: World) => void) {
  const p = project('Superfícies concorrentes', '3D')
  const ball = entity('Corpo', {
    position: vec(1, 4, 1),
    collider: part('collider', { type: 'dynamic', velocity: vec(0, -600, 0), continuous: true }),
  })
  p.scenes[0].entities.push(...surfaces, ball)
  const w = new World(p)
  try {
    const body = w.find(ball.id)!
    init(body, w)
    w.step()
    return { body, score: w.score, grounded: w.managedCall('grounded', body.id, '', 0, 0, 0) === '1' }
  } finally {
    w.dispose()
  }
}

test('Terreno e malha · o primeiro piso bloqueia o posterior em qualquer ordem', () => {
  for (const kind of ['mesh', 'terrain'] as const)
    for (const reverse of [false, true]) {
      for (const shape of ['box', 'sphere', 'capsule'] as const) {
        const first = floor(kind, 1, 1)
        first.collider ??= part('collider')
        first.collider.bounce = 0.25
        const next = floor(kind === 'mesh' ? 'terrain' : 'mesh', 0, 10)
        next.collider ??= part('collider')
        next.collider.bounce = 0.75
        const { body, score, grounded } = simulate(reverse ? [next, first] : [first, next], (e) => {
          e.collider!.shape = shape
        })
        assert.equal(score, 1, kind)
        near(body.position[1], 1.5)
        near(body.collider!.velocity[1], 150, 0.001)
        assert.ok(grounded)
      }
    }
})

test('Terreno e malha · sensores antes do obstáculo conservam o evento, os posteriores não', () => {
  for (const kind of ['mesh', 'terrain'] as const) {
    const sensor = kind === 'mesh' ? 'terrain' : 'mesh'
    const result = simulate(
      [floor(sensor, 0, 100, true), floor(kind, 1, 10), floor(sensor, 2, 1, true)],
      () => {},
    )
    assert.equal(result.score, 11)
    near(result.body.position[1], 1.5)
  }
})

test('Terreno e malha · excluir a malha não libera gatilhos atrás do terreno', () => {
  for (const exclusion of ['none', 'inactive', 'detection', 'layer', 'mask', 'pair', 'far'])
    for (const reverse of [false, true]) {
      const mesh = floor('mesh', 3, 10000)
      mesh.collider!.layer = 2
      if (exclusion === 'inactive') mesh.active = false
      if (exclusion === 'far') mesh.position[0] = 100
      const surfaces = [
        floor('terrain', 0, 1000, true),
        floor('terrain', 1, 100, true),
        floor('terrain', 1, 10),
        floor('terrain', 2, 1, true),
      ]
      if (exclusion !== 'none') surfaces.push(mesh)
      const { score, body, grounded } = simulate(reverse ? surfaces.reverse() : surfaces, (e, w) => {
        if (exclusion === 'detection') w.managedCall('detectCollisions', mesh.id, '', 0, 0, 0)
        if (exclusion === 'layer') w.managedCall('collisionMask', '', '', 3, 0, 1)
        if (exclusion === 'mask') e.collider!.mask = 1
        if (exclusion === 'pair') w.managedCall('ignoreCollision', e.id, mesh.id, 3, 1, 0)
      })
      assert.equal(score, 111, exclusion)
      near(body.position[1], 1.5)
      assert.ok(grounded)
    }
})

test('Terreno e malha · cristas de mesma altura bloqueiam na ordem do percurso', () => {
  for (const reverse of [false, true]) {
    const ridges = [-2.5, 2.5].map((x, i) => {
      const ridge = floor('terrain', 0, i ? 10 : 1)
      ridge.position[0] = x
      ridge.scale[0] = 4
      ridge.terrain!.height = 3
      ridge.terrain!.heights = [0, 1, 0, 0, 1, 0, 0, 1, 0]
      return ridge
    })
    const { body, score } = simulate(reverse ? ridges.reverse() : ridges, (e) => {
      e.position = vec(-5, 1.5, 1)
      e.collider!.velocity = vec(600, 0, 0)
      e.collider!.rotationLocks = 7
    })
    assert.equal(score, 1)
    assert.ok(body.position[0] < -2.5)
  }
})

test('Terreno e malha · o raio na borda do recorte decide se o gatilho é alcançado', () => {
  for (const shape of ['sphere', 'capsule'] as const)
    for (const vx of [0, 0.6, -0.6]) {
      const before = floor('terrain', 1.15, 1, true)
      const behind = floor('terrain', 1.05, 100, true)
      before.terrain!.holes = behind.terrain!.holes = [3]
      const { body, score } = simulate([behind, floor('terrain', 1, 10), before], (e) => {
        e.position[0] = 0.3
        e.collider!.velocity[0] = vx
        e.collider!.shape = shape
        if (shape === 'capsule') e.collider!.size[1] = 2
      })
      // A 0,3 da borda, a projeção vertical do raio de 0,5 mede 0,4.
      assert.equal(score, 11)
      near(body.position[1], shape === 'capsule' ? 2 : 1.5)
    }
})

test('Terreno e malha · um apoio inicial permite gatilhos durante o deslizamento', () => {
  const sensor = floor('terrain', 0, 1, true)
  sensor.position[0] = 4
  sensor.scale[0] = 2
  const { score, body } = simulate([sensor, floor('terrain', 0, 10)], (e) => {
    e.position = vec(-2, 0.5, 1)
    e.collider!.velocity = vec(360, 0, 0)
  })
  assert.equal(score, 11)
  near(body.position[0], 4)
  near(body.position[1], 0.5)
})

function timedStep(
  kind: 'terrain' | 'mesh' | 'tiles' | 'box',
  action: 'disable' | 'destroy' | 'move',
  targetBody: boolean,
  late: boolean,
) {
  const p = project('Alteração no passo de física', '3D')
  const surface =
    kind === 'tiles'
      ? entity('Mapa', { tiles: part('tiles', { solid: true, cell: 1, data: { '0,0': '#ffffff' } }) })
      : kind === 'box'
        ? entity('Caixa', { collider: part('collider') })
        : floor(kind, 0, 1)
  const body = entity('Corpo', {
    position: vec(0, 4, 0),
    collider: part('collider', { type: 'dynamic', velocity: vec(0, -600, 0), continuous: true }),
  })
  surface.rules = []
  const observer = targetBody ? surface : body
  observer.rules = [{ when: 'enter', test: '', action: 'add', value: '1', once: false, target: '' }]
  const target = targetBody ? body.id : surface.id
  const timer = entity('Temporizador', {
    rules: [{ when: 'timer', test: String(STEP), action, value: '0,2,0', once: true, target }],
  })
  p.scenes[0].entities.push(...(late ? [surface, body, timer] : [timer, surface, body]))
  const w = new World(p)
  try {
    const moving = w.find(body.id)!
    w.step()
    if (action === 'disable') assert.equal(w.find(target)?.active, false)
    if (action === 'destroy') assert.ok(!w.find(target))
    return {
      y: moving.position[1],
      score: w.score,
      grounded: w.managedCall('grounded', body.id, '', 0, 0, 0) === '1',
    }
  } finally {
    w.dispose()
  }
}

test('Terreno e malha · desativação e destruição no mesmo passo cancelam a colisão', () => {
  for (const kind of ['terrain', 'mesh', 'tiles', 'box'] as const)
    for (const action of ['disable', 'destroy'] as const)
      for (const targetBody of [true, false])
        for (const late of [false, true]) {
          const { y, score, grounded } = timedStep(kind, action, targetBody, late)
          assert.equal(score, 0, [kind, action, targetBody, late].join(' '))
          assert.ok(!grounded)
          near(y, targetBody ? 4 : 4 - 600 * STEP)
        }
})

test('Terreno e malha · mover o piso no mesmo passo atualiza a geometria antes do CCD', () => {
  for (const kind of ['terrain', 'mesh', 'tiles', 'box'] as const)
    for (const late of [false, true]) {
      const { y, score, grounded } = timedStep(kind, 'move', false, late)
      assert.equal(score, 1, kind)
      assert.ok(grounded)
      near(y, kind === 'terrain' || kind === 'mesh' ? 2.5 : 3)
    }
})

test('Terreno e malha · varredura angular usa o arco original até o primeiro impacto', () => {
  for (const kind of ['terrain', 'mesh'] as const)
    for (const turns of [1, -2, 23]) {
      const floors = [floor(kind, 0.4, 1), floor(kind === 'mesh' ? 'terrain' : 'mesh', 0, 10)]
      const { body, score } = simulate(floors, (e) => {
        e.position = vec(0, 1, 1)
        Object.assign(e.collider!, {
          velocity: vec(),
          size: vec(4, 0.2, 0.2),
          angularDamping: 0,
          maxAngularVelocity: 10000,
          angularVelocity: vec(0, 0, (turns * 2 * Math.PI) / STEP),
        })
      })
      const angle = Math.asin(0.6 / Math.hypot(2, 0.1)) - Math.atan2(0.1, 2)
      near(body.rotation[2], (Math.sign(turns) * angle * 180) / Math.PI)
      assert.equal(score, 1)
    }
})

test('Terreno e malha · gatilhos no arco de uma esfera excêntrica com o centro travado', () => {
  for (const kind of ['mesh', 'terrain'] as const)
    for (const sign of [-1, 1]) {
      const other = kind === 'mesh' ? 'terrain' : 'mesh'
      const surfaces = [floor(other, 0, 100, true), floor(kind, 0.4, 10), floor(other, 0.7, 1, true)]
      const { body, score } = simulate(surfaces, (e) => {
        e.position = vec(0, 1, 1)
        Object.assign(e.collider!, {
          shape: 'sphere',
          size: vec(0.2, 0.2, 0.2),
          centerOfMass: vec(),
          offset: vec(-2 * sign, 0, 0),
          locks: 7,
          angularDamping: 0,
          velocity: vec(),
          angularVelocity: vec(0, 0, (sign * 6 * Math.PI) / STEP),
          maxAngularVelocity: 10000,
        })
      })
      assert.equal(score, 11)
      near(body.rotation[2], (sign * Math.asin(0.25) * 180) / Math.PI)
      near(body.position[1], 1)
      near(Math.hypot(...body.collider!.velocity), 0)
      near(Math.hypot(...body.collider!.angularVelocity!), 0, 0.002)
    }
})

test('Terreno e malha · camadas filtram sólidos e gatilhos antes da varredura angular', () => {
  for (const kind of ['mesh', 'terrain'] as const)
    for (const reverse of [false, true]) {
      const other = kind === 'mesh' ? 'terrain' : 'mesh'
      const blocked = floor(kind, 0.7, 100)
      blocked.collider ??= part('collider')
      blocked.collider.layer = 2
      const sensor = floor(other, 0.8, 1000, true)
      sensor.collider!.layer = 4
      const surfaces = [blocked, sensor, floor(kind, 0.6, 1, true), floor(other, 0.4, 10)]
      const { score, body } = simulate(reverse ? surfaces.reverse() : surfaces, (e, w) => {
        w.managedCall('collisionMask', '', '', 3, 0, 1)
        e.position = vec(0, 1, 1)
        Object.assign(e.collider!, {
          velocity: vec(),
          size: vec(4, 0.2, 0.2),
          angularDamping: 0,
          maxAngularVelocity: 10000,
          angularVelocity: vec(0, 0, (2 * Math.PI) / STEP),
        })
      })
      const angle = Math.asin(0.6 / Math.hypot(2, 0.1)) - Math.atan2(0.1, 2)
      assert.equal(score, 11, kind)
      near(body.rotation[2], (angle * 180) / Math.PI)
    }
})

test('Terreno e malha · sem CCD angular o terreno conserva a translação com orientação final', () => {
  const wall = floor('mesh', 0, 10)
  wall.rotation[2] = 90
  wall.position[0] = 1
  const { body, score } = simulate([wall, floor('terrain', 1, 1)], (e) => {
    Object.assign(e.collider!, {
      shape: 'sphere',
      continuous: false,
      angularDamping: 0,
      angularVelocity: vec(0, 0, 1),
    })
  })
  assert.equal(score, 1)
  near(body.position[1], 1.5)
  near(body.rotation[2], (STEP * 180) / Math.PI)
})

test('Terreno e malha · face de cima e parede com o mesmo instante de impacto', () => {
  const wall = floor('mesh', 0, 10)
  wall.rotation[2] = 90
  const { body, score, grounded } = simulate([wall, floor('terrain', 0, 1)], (e) => {
    e.position = vec(3, 3, 1)
    e.collider!.velocity = vec(-600, -600, 0)
    e.collider!.rotationLocks = 7
  })
  assert.equal(score, 11)
  near(body.position[0], 0.5)
  near(body.position[1], 0.5)
  near(Math.hypot(...body.collider!.velocity), 0)
  assert.ok(grounded)
})

test('Terreno e malha · máscara, par ignorado e recorte fazem o próximo piso receber o contato', () => {
  for (const rule of ['mask', 'pair', 'hole']) {
    const first = floor('terrain', 1, 10)
    first.collider = part('collider', { layer: 2, bounce: 0.8 })
    if (rule === 'hole') first.terrain!.holes = [3]
    const { body, score, grounded } = simulate([floor('mesh', 0, 1), first], (e, w) => {
      if (rule === 'mask') e.collider!.mask = 1
      if (rule === 'pair') w.managedCall('ignoreCollision', e.id, first.id, 3, 1, 0)
      e.collider!.shape = 'sphere'
    })
    assert.equal(score, 1, rule)
    near(body.position[1], 0.5)
    near(body.collider!.velocity[1], 0)
    assert.ok(grounded)
  }
})

test('Terreno e malha · passagem por baixo do relevo até o teto de duas faces', () => {
  const { body, score, grounded } = simulate([floor('terrain', 0, 10), floor('mesh', 2, 1)], (e) => {
    e.position = vec(1, -4, 1)
    e.collider!.velocity[1] = 600
  })
  assert.equal(score, 1)
  near(body.position[1], 1.5)
  near(body.collider!.velocity[1], 0)
  assert.equal(grounded, false)
})

test('Terreno e malha · deslizamento no terreno atinge a parede após o impulso de apoio', () => {
  for (const size of [16, 1]) {
    const wall = floor('mesh', 0.5, 10)
    wall.rotation[2] = 90
    wall.scale[0] = size / 16
    const { body, score, grounded } = simulate([wall, floor('terrain', 0, 1)], (e) => {
      e.position = vec(3, 0.5, 1)
      e.collider!.shape = 'sphere'
      e.collider!.velocity = vec(-600, -600, 0)
      e.collider!.rotationLocks = 7
    })
    assert.equal(score, 11, 'altura ' + size)
    near(body.position[0], 0.5)
    near(body.position[1], 0.5)
    near(Math.hypot(...body.collider!.velocity), 0)
    assert.ok(grounded)
  }
})

test('Terreno e malha · corpo gatilho observa as duas superfícies sem ser bloqueado', () => {
  const { body, score, grounded } = simulate([floor('terrain', 0, 1), floor('mesh', 1, 10)], (e) => {
    e.collider!.sensor = true
  })
  assert.equal(score, 11)
  near(body.position[1], 4 - 600 * STEP)
  near(body.collider!.velocity[1], -600)
  assert.equal(grounded, false)
})

test('Terreno e malha · rebote em apoio inicial pode alcançar uma parede acima da trajetória livre', () => {
  const base = floor('terrain', 0, 1)
  base.collider = part('collider', { bounce: 1 })
  const wall = floor('mesh', 3, 10)
  wall.rotation[2] = 90
  wall.scale[0] = 1 / 16
  const { body, score } = simulate([wall, base], (e) => {
    e.position = vec(3, 0.5, 1)
    e.collider!.shape = 'sphere'
    e.collider!.velocity = vec(-600, -600, 0)
    e.collider!.rotationLocks = 7
  })
  assert.equal(score, 11)
  near(body.position[0], 0.5)
  near(body.position[1], 3)
  near(body.collider!.velocity[0], 0)
  near(body.collider!.velocity[1], 600)
})

test('Terreno e malha · impulso, normal e material publicados pertencem ao primeiro impacto', (t) => {
  const k = new Kernel()
  t.after(() => k.dispose())
  for (const upper of ['mesh', 'terrain']) {
    const terrain = floor('terrain', upper === 'terrain' ? 1 : 0, 1)
    const mesh = floor('mesh', upper === 'mesh' ? 1 : 0, 10)
    const first = upper === 'mesh' ? mesh : terrain
    const other = upper === 'mesh' ? terrain : mesh
    first.collider ??= part('collider')
    first.collider.bounce = 0.5
    first.collider.friction = 0.3
    const body = entity('Corpo', {
      position: vec(0, 4, 0),
      collider: part('collider', { mass: 2, type: 'dynamic', velocity: vec(0, -600, 0), continuous: true }),
    })
    const meshes = new MeshContacts(),
      terrains = new TerrainContacts(),
      frame = new ContactFrame()
    const ground = new Set<string>(),
      pairs = new Set<string>()
    frame.begin(new Map([body, mesh, terrain].map((e) => [e.id, e])))
    meshes.add(mesh)
    terrains.add(terrain)
    meshes.capture([body])
    terrains.capture([body])
    k.step([body], 3, STEP, 0, ground, pairs)
    meshes.resolve(k, ground, pairs, frame.record, terrains)
    const row = frame.read(body.id, first.id, false).split(',')
    assert.equal(row.length, 18)
    assert.equal(row[0], first.id)
    near(+row[2], 1)
    near(+row[5], 1)
    near(+row[14], 1800)
    near(+row[16], 0.3)
    near(+row[17], 0.5)
    assert.equal(frame.read(body.id, other.id, false), '')
    assert.equal(pairs.size, 1)
  }
})
