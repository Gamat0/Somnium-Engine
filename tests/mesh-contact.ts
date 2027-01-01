// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { ContactFrame } from '../engine/contact-frame'
import { STEP } from '../engine/input'
import { Kernel } from '../engine/kernel'
import { MeshContacts } from '../engine/mesh-contact'
import { meshGeometry } from '../engine/mesh-geometry'
import { entity, part, problems, project, validate, vec, type Entity, type Vec } from '../engine/model'
import { World } from '../engine/world'

function near(value: number, expected: number, delta = 2e-5) {
  assert.ok(Math.abs(value - expected) < delta, value + ' em vez de ' + expected)
}

type Mesh = { vertices: Vec[]; indices: number[] }
function floor(x0 = -6, x1 = 6, z0 = -6, z1 = 6): Mesh {
  return {
    vertices: [vec(x0, 0, z0), vec(x1, 0, z0), vec(x1, 0, z1), vec(x0, 0, z1)],
    indices: [0, 1, 2, 0, 2, 3],
  }
}

function append(mesh: Mesh, other: Mesh) {
  const index = mesh.vertices.length
  mesh.vertices.push(...other.vertices)
  mesh.indices.push(...other.indices.map((i) => index + i))
}

function setup(mesh = floor()) {
  const p = project('Contato triangular', '3D')
  const base = entity('Superfície', {
    collider: part('collider', { type: 'static', size: vec(99, 99, 99), triangleMesh: mesh }),
    rules: [
      { when: 'enter', test: 'Corpo', action: 'add', value: '1', once: false, target: '' },
      { when: 'exit', test: 'Corpo', action: 'add', value: '10', once: false, target: '' },
    ],
  })
  const rigid = entity('Corpo', {
    position: vec(0, 4, 0),
    collider: part('collider', { type: 'dynamic', continuous: true, velocity: vec(0, -1200, 0) }),
  })
  p.scenes[0].entities.push(base, rigid)
  const world = new World(p)
  return {
    world,
    body: world.find(rigid.id)!,
    surface: world.find(base.id)!,
    grounded: () => world.managedCall('grounded', rigid.id, '', 0, 0, 0) === '1',
  }
}

test('Malha física · penetração com translação travada preserva os eixos livres', (t) => {
  for (const shape of ['sphere', 'box', 'capsule'] as const) {
    for (const continuous of [false, true]) {
      const { world, body, surface } = setup()
      t.after(() => world.dispose())
      surface.rotation[continuous ? 0 : 2] = continuous ? 0.005 : -0.005
      body.position = vec(0, 0.49)
      Object.assign(body.collider!, { shape, continuous, locks: 2, rotationLocks: 7, velocity: vec() })
      world.step()
      assert.equal(world.contactCount, 1)
      near(body.position[0], 0)
      near(body.position[1], 0.49)
      near(body.position[2], 0)
      near(Math.hypot(...body.collider!.velocity), 0)
      body.collider!.locks = 0
      world.step()
      assert.ok(body.position[1] >= 0.49999 && body.position[1] < 0.501)
    }
  }
})

test('Malha física · junta com alvo estático fora da tabela de primitivas acompanha seu referencial', (t) => {
  const { world, body, surface } = setup()
  t.after(() => world.dispose())
  surface.position = vec(3, 0, 0)
  surface.rotation = vec(0, 0, 90)
  surface.scale = vec(-2, 3, 2)
  surface.collider!.offset = vec(2, -1, 0)
  body.position = vec(3, 2, 0)
  const c = body.collider!
  c.velocity = vec()
  c.gravity = 1
  c.joint = {
    kind: 'hinge', anchor: vec(-1, 0, 0), pivot: vec(), target: surface.id,
    motor: true, motorSpeed: 60, motorTorque: 100, stiffness: 0, distance: 0, damper: 0, connected: false,
  }
  for (let i = 0; i < 30; i++) world.step()
  near(body.position[0], 3)
  near(body.position[1], 2)
  assert.ok(body.rotation[2] > 5)
  surface.position[1] = 1.5
  world.step()
  near(body.position[1], 3.5)
  surface.active = false
  for (let i = 0; i < 30; i++) world.step()
  assert.ok(body.position[1] < 3.45)
})

test('Malha física · formato preserva índices e recusa índices inválidos e malhas móveis', () => {
  const p = project('Validação', '3D')
  const c = part('collider', { triangleMesh: floor() })
  p.scenes[0].entities.push(entity('Grade', { collider: c }))
  assert.deepEqual(
    validate(JSON.parse(JSON.stringify(p))).scenes[0].entities.at(-1)?.collider?.triangleMesh,
    c.triangleMesh,
  )
  c.triangleMesh!.indices.push(4, 0, 1)
  assert.throws(() => validate(p))
  c.triangleMesh!.indices.pop()
  assert.throws(() => validate(p))
  c.triangleMesh = floor()
  c.type = 'dynamic'
  assert.ok(problems(p).some((message) => message.includes('corpo estático 3D')))
})

test('Malha física · transformação, escala espelhada, posição sincronizada e faces degeneradas', () => {
  const mesh = floor(-1, 1, -1, 1)
  mesh.indices.unshift(0, 0, 1)
  const base = entity('Painel', {
    position: vec(0, 1, 2),
    rotation: vec(0, 0, 90),
    scale: vec(-2, 4, 3),
    collider: part('collider', { offset: vec(0, 1, 0), triangleMesh: mesh }),
  })
  const tree = meshGeometry(base)!
  assert.equal(tree.count, 2)
  assert.equal(meshGeometry(base), tree)
  near(tree.min[0], -1)
  near(tree.max[0], -1)
  near(tree.min[1], -1)
  near(tree.max[1], 3)
  near(tree.min[2], -1)
  near(tree.max[2], 5)
  const ids: number[] = []
  tree.visit(vec(-2, -10, -10), vec(2, 10, 10), (face, id) => {
    near(face.normal[0], -1)
    near(face.normal[1], 0)
    near(face.normal[2], 0)
    ids.push(id)
  })
  assert.deepEqual(ids, [1, 2])
  const query = { position: [...base.position] as Vec, rotation: base.rotation, scale: base.scale }
  base.position[0] = 3
  near(meshGeometry(base)!.min[0], 2)
  near(meshGeometry(base, query)!.min[0], -1)
  base.collider!.triangleMesh = { ...mesh, indices: [0, 0, 0] }
  assert.equal(meshGeometry(base), undefined)
})

test('Malha física · a hierarquia conserva os índices e poda regiões distantes', () => {
  const mesh: Mesh = { vertices: [], indices: [] }
  for (let i = 0; i < 1000; i++) append(mesh, floor(3 * i, 3 * i + 1))
  const tree = meshGeometry(entity('Ladrilhos', { collider: part('collider', { triangleMesh: mesh }) }))!
  assert.equal(tree.count, 2000)
  const nearIndices: number[] = []
  tree.visit(vec(30, -1, -1), vec(31, 1, 1), (_tri, index) => {
    nearIndices.push(index)
  })
  assert.deepEqual(nearIndices.sort(), [20, 21])
  let visits = 0
  assert.equal(
    tree.visit(tree.min, tree.max, () => {
      ++visits
      return true
    }),
    true,
  )
  assert.equal(visits, 1)
})

test('Malha física · faces duplas detêm esferas, caixas e cápsulas nos três eixos sem caixa fantasma', () => {
  for (const axis of [0, 1, 2])
    for (const sign of [-1, 1])
      for (const shape of ['sphere', 'box', 'capsule'] as const) {
        const { world, surface, body, grounded } = setup()
        try {
          const c = body.collider!
          c.shape = shape
          c.size = vec(1, 2, 1)
          c.rotationLocks = 7
          c.bounce = 0.25
          if (axis === 0) surface.rotation[2] = 90
          if (axis === 2) surface.rotation[0] = 90
          body.position = vec()
          body.position[axis] = sign * 4
          c.velocity = vec()
          c.velocity[axis] = -sign * 1200
          world.step()
          near(body.position[axis], sign * (axis === 1 && shape !== 'sphere' ? 1 : 0.5))
          near(c.velocity[axis], sign * 300, 0.001)
          assert.equal(grounded(), axis === 1 && sign > 0)
          assert.equal(world.score, 1)
          world.step()
          assert.equal(world.score, 11)
        } finally {
          world.dispose()
        }
      }
})

test('Malha física · vão côncavo atravessável e contato de borda real da esfera', () => {
  const mesh = floor(-6, -1)
  append(mesh, floor(1, 6))
  append(mesh, floor(-1, 1, -6, -1))
  for (const x of [0, 0.7, 2]) {
    const { world, body, grounded } = setup(mesh)
    try {
      body.position[0] = x
      body.collider!.shape = 'sphere'
      world.step()
      if (x === 0) {
        assert.equal(world.score, 0)
        assert.ok(body.position[1] < -2 && !grounded())
      } else {
        assert.equal(world.score, 1)
        near(body.position[1], x === 0.7 ? 0.4 : 0.5)
        assert.ok(grounded())
        if (x === 0.7) assert.ok(body.collider!.velocity[0] < 0)
      }
    } finally {
      world.dispose()
    }
  }
})

test('Malha física · fechamento simultâneo do piso e da parede mantém as duas normais', () => {
  const mesh = floor(),
    wall = floor()
  wall.vertices = wall.vertices.map(([x, y, z]) => vec(y, x, z))
  append(mesh, wall)
  const { world, body, grounded } = setup(mesh)
  try {
    body.position = vec(3, 3, 1)
    body.collider!.velocity = vec(-600, -600, 0)
    body.collider!.rotationLocks = 7
    world.step()
    near(body.position[0], 0.5)
    near(body.position[1], 0.5)
    near(Math.hypot(...body.collider!.velocity), 0)
    assert.equal(world.score, 1)
    assert.ok(grounded())
  } finally {
    world.dispose()
  }
})

test('Malha física · dois apoios ao redor de uma fenda estreita mantêm o repouso', () => {
  const mesh = floor(-6, -0.3)
  append(mesh, floor(0.3, 6))
  for (const shape of ['box', 'sphere', 'capsule'] as const) {
    const { world, body, grounded } = setup(mesh)
    try {
      const c = body.collider!
      c.shape = shape
      c.gravity = 1
      c.velocity = vec()
      body.position = vec(0, 1, 0)
      for (let i = 0; i < 120; ++i) world.step()
      near(body.position[0], 0)
      near(body.position[1], shape === 'box' ? 0.5 : 0.4)
      near(Math.hypot(...c.velocity), 0)
      near(Math.hypot(...(c.angularVelocity ?? vec())), 0)
      assert.ok(grounded())
      assert.equal(world.score, 1)
    } finally {
      world.dispose()
    }
  }
})

test('Malha física · salto, arrasto tangencial e repouso sem torque na diagonal', () => {
  for (const shape of ['box', 'capsule', 'sphere'] as const) {
    const { world, body, grounded } = setup()
    try {
      const c = body.collider!
      c.shape = shape
      c.gravity = 1
      c.velocity = vec(1, 0, 0)
      body.position = vec(-1, 0.5, 0)
      for (let k = 0; k < 120; k++) world.step()
      near(body.position[0], -1 + 120 * STEP, 0.0001)
      near(body.position[1], 0.5)
      near(Math.hypot(...(c.angularVelocity ?? vec())), 0)
      assert.ok(grounded())
      assert.equal(world.score, 1)
      c.velocity[1] = 5
      world.step()
      assert.ok(body.position[1] > 0.5 && !grounded())
      assert.equal(world.score, 11)
    } finally {
      world.dispose()
    }
  }
})

function rotor(shape: 'box' | 'capsule' | 'sphere', turns: number) {
  const s = setup()
  s.body.position = vec(0, 1, 1)
  const c = s.body.collider!
  c.shape = shape
  c.size = vec(shape === 'sphere' ? 0.2 : 4, 0.2, 0.2)
  c.capsuleAxis = 'x'
  c.angularDamping = 0
  c.velocity = vec()
  c.maxAngularVelocity = 10000
  c.angularVelocity = vec(0, 0, (turns * 2 * Math.PI) / STEP)
  if (shape === 'sphere') {
    c.centerOfMass = vec()
    c.offset = vec(-2, 0, 0)
  }
  return s
}

test('Malha física · CCD angular acha o primeiro contato durante voltas de ambos os sinais', () => {
  for (const shape of ['box', 'capsule'] as const)
    for (const turns of [1, -3, 0.5, 23]) {
      const { world, body, grounded } = rotor(shape, turns)
      try {
        const angle =
          shape === 'box' ? Math.asin(1 / Math.hypot(2, 0.1)) - Math.atan2(0.1, 2) : Math.asin(0.9 / 1.9)
        const speed = Math.abs(body.collider!.angularVelocity![2])
        world.step()
        near(body.rotation[2], (Math.sign(turns) * angle * 180) / Math.PI)
        near(body.position[1], 1)
        assert.equal(world.score, 1)
        assert.ok(grounded() && body.collider!.velocity[1] > 0)
        assert.ok(Math.abs(body.collider!.angularVelocity![2]) < speed)
      } finally {
        world.dispose()
      }
    }
})

test('Malha física · CCD angular contra parede com pivô manual e centro travado', () => {
  const { world, body, surface, grounded } = rotor('sphere', 2)
  try {
    surface.rotation[2] = 90
    body.rotation[2] = -90
    body.position = vec(1.1, 0, 1)
    body.collider!.locks = 7
    world.step()
    near(body.rotation[2], -60)
    near(body.position[0], 1.1)
    near(Math.hypot(...body.collider!.velocity), 0)
    near(Math.hypot(...body.collider!.angularVelocity!), 0, 0.001)
    assert.ok(!grounded())
    assert.equal(world.score, 1)
  } finally {
    world.dispose()
  }
})

test('Malha física · gatilhos não bloqueiam o giro nem geram um evento por triângulo', () => {
  for (const moving of [true, false]) {
    const { world, body, surface, grounded } = rotor('box', 2)
    try {
      ;(moving ? body : surface).collider!.sensor = true
      world.step()
      assert.equal(world.score, 1)
      assert.ok(!grounded())
      near(body.collider!.angularVelocity![2], (4 * Math.PI) / STEP)
      near(body.rotation[2] % 360, 0)
      body.collider!.angularVelocity = vec()
      world.step()
      assert.equal(world.score, 11)
    } finally {
      world.dispose()
    }
  }
})

test('Malha física · limites, objetos desativados, máscaras e pares ignorados', () => {
  const variants: ((e: Entity, b: Entity, w: World) => void)[] = [
    (e) => {
      e.active = false
    },
    (e) => {
      e.collider!.mask = 2
    },
    (_e, b) => {
      b.collider!.mask = 2
    },
    (_e, b) => {
      b.position[0] = 7
    },
    (_e, b) => {
      b.collider!.type = 'kinematic'
    },
    (e, b, w) => {
      w.managedCall('ignoreCollision', b.id, e.id, 3, 1, 0)
    },
    (_e, _b, w) => {
      w.managedCall('collisionMask', '', '', 3, 0, 0)
    },
  ]
  for (const edit of variants) {
    const { world, surface, body, grounded } = setup()
    try {
      edit(surface, body, world)
      world.step()
      assert.equal(world.score, 0)
      assert.ok(!grounded())
    } finally {
      world.dispose()
    }
  }
})

test('Malha física · impulso, normal, material e sensores antes do bloqueio', () => {
  const { world, body } = setup()
  const kernel = new Kernel()
  try {
    const contacts = new MeshContacts(),
      frame = new ContactFrame(),
      ground = new Set<string>(),
      pairs = new Set<string>()
    const panel = (id: string, y: number, sensor: boolean) =>
      entity(id, {
        id,
        position: vec(0, y, 0),
        collider: part('collider', { triangleMesh: floor(), sensor, bounce: 0.5, friction: 0.2 }),
      })
    const base = panel('base', 1, false)
    const entities = [panel('atrás', 0, true), base, panel('antes', 2, true)]
    contacts.begin()
    for (const e of entities) contacts.add(e)
    frame.begin(new Map([body, ...entities].map((e) => [e.id, e])))
    contacts.capture([body])
    kernel.step([body], 3, STEP, 0, ground, pairs)
    contacts.resolve(kernel, ground, pairs, frame.record)
    assert.deepEqual(pairs, new Set(['antes', 'base'].map((id) => [id, body.id].sort().join(':'))))
    const row = frame.read(body.id, base.id, false).split(',')
    assert.equal(row.length, 18)
    assert.equal(row[0], 'base')
    near(+row[2], 1)
    near(+row[5], 1)
    near(+row[14], 1800)
    near(+row[16], 0.2)
    near(+row[17], 0.5)
    near(+frame.read(base.id, body.id, false).split(',')[5], -1)
  } finally {
    kernel.dispose()
    world.dispose()
  }
})

test('Malha física · rampa espelhada usa deslocamento local e atrito estático', () => {
  for (const friction of [0, 0.6]) {
    const { world, body, surface } = setup()
    try {
      surface.rotation[2] = 30
      surface.scale = vec(-3, 4, 2)
      surface.collider!.offset = vec(0, 1, 0)
      const c = body.collider!
      c.shape = 'sphere'
      c.rotationLocks = 7
      c.staticFriction = friction
      c.friction = 0
      world.step()
      near(body.position[1], Math.sqrt(3))
      near(c.velocity[0], friction ? 0 : -300 * Math.sqrt(3), 0.001)
      near(c.velocity[1], friction ? 0 : -300, 0.001)
    } finally {
      world.dispose()
    }
  }
})

test('Malha física · caixa inclinada gira após o impacto e estabiliza no chão', () => {
  const { world, body, grounded } = setup()
  try {
    const c = body.collider!
    c.gravity = 1
    c.velocity = vec()
    body.position = vec(0.17, 3, -0.1)
    body.rotation = vec(0, 0, 25)
    let spin = 0
    for (let k = 0; k < 240; k++) {
      world.step()
      spin = Math.max(spin, Math.hypot(...(c.angularVelocity ?? vec())))
    }
    assert.ok(spin > 1 && grounded())
    near(body.position[1], 0.5, 0.001)
    near(Math.hypot(...(c.angularVelocity ?? vec())), 0, 0.001)
  } finally {
    world.dispose()
  }
})

test('Malha física · CCD reconhece raspão breve de esfera em órbita excêntrica', () => {
  const { world, body } = rotor('sphere', 23)
  try {
    body.position[1] = 2.1 - 5e-7
    body.rotation[2] = -17.133
    world.step()
    const angle = (body.rotation[2] * Math.PI) / 180
    assert.ok(angle > 1.56 && angle < Math.PI / 2)
    near(body.position[1] - 2 * Math.sin(angle), 0.1, 5e-7)
    assert.equal(world.score, 1)
  } finally {
    world.dispose()
  }
})

test('Malha física · apoio inicial libera a translação e o segundo impacto contra a parede', () => {
  const mesh = floor(),
    wall = floor()
  wall.vertices = wall.vertices.map(([x, y, z]) => vec(y, x, z))
  append(mesh, wall)
  const { world, body, grounded } = setup(mesh)
  try {
    body.position = vec(3, 0.5, 0)
    const c = body.collider!
    c.velocity = vec(-600, 0, 0)
    c.gravity = 1
    c.rotationLocks = 7
    world.step()
    near(body.position[0], 0.5)
    near(body.position[1], 0.5)
    near(Math.hypot(...c.velocity), 0)
    assert.ok(grounded())
    assert.equal(world.score, 1)
  } finally {
    world.dispose()
  }
})
