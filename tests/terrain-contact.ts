// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { STEP } from '../engine/input'
import { Kernel } from '../engine/kernel'
import { TerrainContacts } from '../engine/terrain-contact'
import { entity, part, project, vec } from '../engine/model'
import type { Entity } from '../engine/model'
import { World } from '../engine/world'

function near(actual: number, expected: number, tolerance = 2e-5) {
  assert.ok(Math.abs(actual - expected) < tolerance, `${actual} em vez de ${expected}`)
}

function setup(mode: '2D' | '3D' = '3D') {
  const p = project('Contato com o relevo', mode)
  const floor = entity('Solo', {
    scale: vec(8, 1, 8),
    mesh: part('mesh', { shape: 'terrain' }),
    terrain: part('terrain', { detail: 2, heights: Array(9).fill(0), solid: true }),
    rules: [
      { when: 'enter', test: 'Corpo', action: 'add', value: '1', once: false, target: '' },
      { when: 'exit', test: 'Corpo', action: 'add', value: '10', once: false, target: '' },
    ],
  })
  const body = entity('Corpo', {
    position: vec(1, 4, 1),
    collider: part('collider', { type: 'dynamic', gravity: 1, velocity: vec(0, -1200, 0) }),
  })
  p.scenes[0].entities.push(floor, body)
  const world = new World(p)
  return {
    world,
    floor: world.find(floor.id)!,
    body: world.find(body.id)!,
    grounded: () => world.managedCall('grounded', body.id, '', 0, 0, 0) === '1',
  }
}

test('Terreno 3D · centro e apoio acompanham caixas e cápsulas giradas', () => {
  for (const shape of ['box', 'sphere', 'capsule'] as const) {
    for (const angle of [90, -30, 45]) {
      const { world, body, grounded } = setup()
      try {
        const c = body.collider!
        c.shape = shape
        c.size = vec(1, 3, 1)
        c.offset = vec(0.25, 0, 0)
        // O ensaio de apoio testa a altura de cada orientação fixa.
        c.rotationLocks = 7
        body.rotation[2] = angle
        const cos = Math.cos((angle * Math.PI) / 180)
        const sin = Math.sin((angle * Math.PI) / 180)
        const support =
          shape === 'box' ? 1.5 * cos + 0.5 * Math.abs(sin) : shape === 'capsule' ? 0.5 + cos : 0.5
        for (let i = 0; i < 10; ++i) {
          world.step()
          near(body.position[1], support - 0.25 * sin)
          assert.ok(grounded())
        }
      } finally {
        world.dispose()
      }
    }
  }
})

test('Terreno 3D · impacto na quina faz o cubo tombar e repousar sobre a face', () => {
  for (const locked of [false, true]) {
    const { world, body, grounded } = setup()
    try {
      body.rotation = vec(0, 0, 25)
      body.collider!.velocity = vec()
      body.collider!.rotationLocks = locked ? 7 : 0
      let peak = 0
      for (let i = 0; i < 240; ++i) {
        world.step()
        peak = Math.max(peak, -(body.collider!.angularVelocity?.[2] ?? 0))
      }
      assert.ok(grounded())
      near(Math.hypot(...(body.collider!.angularVelocity ?? vec())), 0, 0.001)
      if (locked) {
        near(peak, 0)
        near(body.rotation[2], 25)
      } else {
        assert.ok(peak > 0.1)
        near(body.position[1], 0.5, 0.001)
        near(body.rotation[2] % 90, 0, 0.01)
      }
    } finally {
      world.dispose()
    }
  }
})

test('Terreno 3D · queda rápida, repouso, eventos, salto e desativação', () => {
  for (const shape of ['box', 'sphere', 'capsule'] as const) {
    const { world, body, floor, grounded } = setup()
    try {
      const c = body.collider!
      c.shape = shape
      c.size = vec(1, 2, 1)
      c.offset = vec(0, 0.125, 0)
      body.scale = vec(1, 1.5, 2)
      floor.position = vec(1, -0.75, 2)
      const rest = -0.75 + (shape === 'sphere' ? 0.5 : 1.5) - 0.125
      world.step()
      near(body.position[1], rest)
      near(c.velocity[1], 0)
      assert.ok(grounded())
      for (let step = 0; step < 90; step++) world.step()
      near(body.position[1], rest)
      assert.equal(world.score, 1)
      c.velocity[1] = 6
      world.step()
      assert.ok(body.position[1] > rest && !grounded())
      assert.equal(world.score, 11)
      for (let step = 0; step < 60; step++) world.step()
      near(body.position[1], rest)
      assert.equal(world.score, 12)
      floor.active = false
      world.step()
      assert.ok(!grounded() && body.position[1] < rest)
    } finally {
      world.dispose()
    }
  }
})

test('Terreno 3D · diagonal da malha, escala negativa e apoio das formas', () => {
  for (const shape of ['box', 'sphere', 'capsule'] as const) {
    const { world, body, floor, grounded } = setup()
    try {
      floor.position = vec(3, -1, 2)
      floor.scale = vec(-8, 2, 8)
      floor.terrain!.heights![4] = 1
      // Célula (0,0), com u=.75, v=.25. O triângulo real dá h=v.
      body.position = vec(4, 4, -1)
      const c = body.collider!
      c.shape = shape
      c.size = vec(1, 1, 1)
      if (shape === 'capsule') {
        c.capsuleAxis = 'z'
        c.size[2] = 2
      }
      world.step()
      const support = shape === 'box' ? 0.75 : Math.hypot(1, 0.5) * 0.5 + (shape === 'capsule' ? 0.25 : 0)
      near(body.position[1], -0.5 + support)
      assert.ok(grounded() && c.velocity[2] < 0)
    } finally {
      world.dispose()
    }
  }
})

test('Terreno 3D · recorte só na célula indicada e sem caixa fantasma', () => {
  for (const z of [-1, 1]) {
    const { body, floor, world, grounded } = setup()
    try {
      floor.terrain!.holes = [3]
      floor.collider = part('collider', { size: vec(1, 4, 1) })
      body.position[2] = z
      world.step()
      if (z > 0) assert.ok(body.position[1] < -1 && !grounded() && world.score === 0)
      else {
        near(body.position[1], 0.5)
        assert.ok(grounded())
      }
    } finally {
      world.dispose()
    }
  }
})

test('Terreno 3D · a caixa substituída não bloqueia a mira e a tag continua acessível', () => {
  const { world, floor } = setup()
  try {
    floor.terrain!.holes = [3]
    floor.collider = part('collider')
    floor.tag = 'solo'
    const query = () => world.managedCall('query', 'colliderRay3', floor.id + ',10,0,-1,0', 1, 3, 1)
    assert.equal(query(), '')
    assert.equal(world.managedCall('query', 'tag', 'solo', 0, 0, 0), floor.id)
    floor.terrain!.solid = false
    assert.ok(query().includes(floor.id))
  } finally {
    world.dispose()
  }
})

test('Terreno 3D · sensores atravessam a superfície com um evento por fase', () => {
  for (const terrainSensor of [false, true]) {
    const { body, floor, world, grounded } = setup()
    try {
      if (terrainSensor) floor.collider = part('collider', { sensor: true })
      else body.collider!.sensor = true
      world.step()
      assert.ok(!grounded() && body.position[1] < -1)
      assert.equal(world.score, 1)
      world.step()
      assert.equal(world.score, 11)
    } finally {
      world.dispose()
    }
  }
})

test('Terreno · desativado, filtros, limites, face inferior e corpos não dinâmicos', () => {
  const variants: ((floor: Entity, body: Entity, world: World) => void)[] = [
    (floor) => {
      floor.terrain!.solid = false
    },
    (floor) => {
      delete floor.terrain!.solid
    },
    (floor) => {
      floor.active = false
    },
    (floor) => {
      floor.rotation[0] = 30
    },
    (_, body) => {
      body.position[0] = 6
    },
    (_, body) => {
      body.collider!.mask = 2
    },
    (_, body) => {
      body.collider!.type = 'kinematic'
    },
    (_, body) => {
      body.collider!.locks = 2
    },
    (_, body) => {
      body.position[1] = -3
      body.collider!.velocity[1] = 500
    },
    (floor, body, w) => {
      assert.equal(w.managedCall('ignoreCollision', body.id, floor.id, 3, 1, 0), '1')
    },
    (_, __, w) => {
      w.managedCall('collisionMask', '', '', 3, 0, 0)
    },
  ]
  for (const edit of variants) {
    const { body, floor, world, grounded } = setup()
    try {
      edit(floor, body, world)
      world.step()
      assert.ok(!grounded() && Math.abs(body.position[1] - 0.5) > 1, edit.toString())
      assert.equal(world.score, 0)
    } finally {
      world.dispose()
    }
  }
  const { world, grounded } = setup('2D')
  try {
    world.step()
    assert.ok(!grounded() && !world.score)
  } finally {
    world.dispose()
  }
})

test('Terreno 3D · varredura oblíqua atravessa um ressalto inteiro em um passo', () => {
  const { world, body, floor } = setup()
  try {
    floor.terrain!.heights![4] = 2
    body.position = vec(-6, 1.5, 0)
    body.collider!.velocity = vec(720, 0, 0)
    world.step()
    assert.ok(body.position[0] < 0 && body.collider!.velocity[1] > 0)
    assert.equal(world.score, 1)
  } finally {
    world.dispose()
  }
})

test('Terreno 3D · borda de recorte sustenta apenas a parte apoiada de uma esfera', () => {
  for (const shape of ['sphere', 'capsule'] as const) {
    const { world, body, floor, grounded } = setup()
    try {
      floor.terrain!.holes = [3]
      body.position = vec(0.3, 4, 1)
      body.collider!.shape = shape
      if (shape === 'capsule') body.collider!.size[1] = 2
      world.step()
      // A distância horizontal à borda é 0,3 e o raio é 0,5.
      near(body.position[1], shape === 'capsule' ? 0.9 : 0.4)
      assert.ok(grounded() && body.collider!.velocity[0] > 0)
    } finally {
      world.dispose()
    }
  }
})

test('Terreno 3D · elevação procedural, mudança de resolução e restituição', () => {
  for (const procedural of [true, false]) {
    const { world, body, floor } = setup()
    try {
      const t = floor.terrain!
      t.detail = 4
      t.height = 2
      t.seed = 1
      if (procedural) delete t.heights
      else t.heights = Array(9).fill(-0.375)
      floor.scale = vec(24, 1, 24)
      body.position = vec(0, 4, 0)
      body.collider!.size = vec(0.002, 0.5, 0.002)
      body.collider!.rotationLocks = 7
      body.collider!.bounce = 0.5
      body.collider!.gravity = 0
      world.step()
      const height = procedural ? 0.64 * (Math.sin(1) * Math.cos(-1) + 0.4 * Math.sin(-1)) : -0.75
      near(body.position[1], height + 0.25, 0.001)
      // A restituição age na normal. Na rampa parte do impulso é horizontal.
      const [vx, vy, vz] = body.collider!.velocity
      assert.ok(vy > 0)
      near((vx * vx + vz * vz + (vy + 1200) ** 2) / (vy + 1200), 1800)
      if (!procedural) near(vy, 600)
    } finally {
      world.dispose()
    }
  }
})

function rotor(shape: 'box' | 'capsule' | 'sphere', turns = 1) {
  const scene = setup()
  const { body } = scene
  const c = body.collider!
  c.shape = shape
  c.size = vec(shape === 'sphere' ? 0.2 : 4, 0.2, 0.2)
  c.capsuleAxis = 'x'
  c.gravity = c.angularDamping = 0
  c.velocity = vec()
  c.continuous = true
  c.maxAngularVelocity = 10000
  c.angularVelocity = vec(0, 0, (turns * 2 * Math.PI) / STEP)
  body.position = vec(0, 1, 1)
  if (shape === 'sphere') {
    c.centerOfMass = vec()
    c.offset = vec(-2, 0, 0)
  }
  return scene
}

test('Terreno contínuo · primeiro toque da lâmina com as duas poses extremas livres', () => {
  for (const shape of ['box', 'capsule'] as const) {
    for (const turns of [0.5, -0.95, 1, 2, -3]) {
      const { world, body, grounded } = rotor(shape, turns)
      try {
        const c = body.collider!
        const speed = Math.abs(c.angularVelocity![2])
        const angle =
          shape === 'box' ? Math.asin(1 / Math.hypot(2, 0.1)) - Math.atan2(0.1, 2) : Math.asin(0.9 / 1.9)
        world.step()
        near(body.rotation[2], (Math.sign(turns) * angle * 180) / Math.PI)
        near(body.position[1], 1)
        assert.equal(world.score, 1)
        assert.ok(grounded() && c.velocity[1] > 0)
        assert.ok(Math.abs(c.angularVelocity![2]) < speed)
      } finally {
        world.dispose()
      }
    }
  }
})

test('Terreno contínuo · pivô manual e translação travada permitem o impulso angular', () => {
  const { world, body, grounded } = rotor('sphere')
  try {
    const c = body.collider!
    body.position = vec(-0.4, 1.1, 1)
    c.centerOfMass = vec(0.4, 0, 0)
    c.offset = vec(-1.6, 0, 0)
    c.locks = 7
    world.step()
    near(body.rotation[2], 30)
    near(body.position[0], -0.2 * Math.sqrt(3))
    near(body.position[1], 0.9)
    near(Math.hypot(...c.velocity), 0)
    near(Math.hypot(...c.angularVelocity!), 0, 0.001)
    assert.ok(grounded())
  } finally {
    world.dispose()
  }
})

test('Terreno contínuo · giro e deslocamento simultâneos numa rampa espelhada', () => {
  const { world, body, floor } = rotor('sphere')
  try {
    floor.scale[0] = -8
    floor.terrain!.heights = [-2, -2, -2, 0, 0, 0, 2, 2, 2]
    body.position[2] = 0
    const c = body.collider!
    c.velocity[2] = 2 / STEP
    world.step()
    const angle = (body.rotation[2] * Math.PI) / 180
    assert.ok(angle > 0 && angle < Math.PI / 2)
    near(body.position[2], angle / Math.PI)
    near(body.position[1] - 2 * Math.sin(angle) - 0.5 * body.position[2], 0.1 * Math.hypot(1, 0.5))
    near((2 / STEP - c.velocity[2]) / c.velocity[1], 0.5)
  } finally {
    world.dispose()
  }
})

test('Terreno contínuo · órbita toca a borda do furo no ponto da esfera', () => {
  const { world, floor, body } = rotor('sphere')
  try {
    floor.terrain!.holes = [3]
    body.position = vec(0.3, 1.4, 1)
    const c = body.collider!
    c.size = vec(1, 1, 1)
    c.offset = vec(0, 0, 2)
    c.angularVelocity = vec((2 * Math.PI) / STEP, 0, 0)
    world.step()
    near(body.rotation[0], 30)
    near(c.velocity[0] / c.velocity[1], 0.75)
    near(c.velocity[2], 0)
  } finally {
    world.dispose()
  }
})

test('Terreno contínuo · furo, verso, filtros, trava de rotação e modo discreto', () => {
  const variants: ((floor: Entity, body: Entity, world: World) => void)[] = [
    (floor) => {
      floor.terrain!.holes = [2]
    },
    (floor) => {
      floor.terrain!.holes = [2]
      floor.collider = part('collider', { sensor: true })
    },
    (_, body) => {
      body.collider!.mask = 2
    },
    (floor, body, world) => {
      world.managedCall('ignoreCollision', body.id, floor.id, 3, 1, 0)
    },
    (_, body) => {
      body.collider!.rotationLocks = 4
    },
    (_, body) => {
      body.collider!.continuous = false
    },
    (_, body) => {
      body.position[1] = 2.1001
    },
  ]
  for (const edit of variants) {
    const { world, body, floor, grounded } = rotor('sphere')
    try {
      edit(floor, body, world)
      world.step()
      assert.equal(world.score, 0, edit.toString())
      assert.ok(!grounded())
      near(Math.hypot(...body.collider!.velocity), 0)
    } finally {
      world.dispose()
    }
  }
})

test('Terreno contínuo · o gatilho registra a passagem durante a volta sem alterar o giro', () => {
  for (const floorSensor of [true, false]) {
    const { world, body, floor, grounded } = rotor('box', 2)
    try {
      if (floorSensor) floor.collider = part('collider', { sensor: true })
      else body.collider!.sensor = true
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

test('Terreno contínuo · arco rasante com uma janela menor que um décimo de grau', () => {
  const { world, body, floor } = rotor('sphere', 23)
  try {
    floor.terrain!.detail = 128
    body.position[1] = 2.1 - 5e-7
    body.rotation[2] = -17.133
    world.step()
    const angle = (body.rotation[2] * Math.PI) / 180
    assert.ok(angle < Math.PI / 2 && angle > 1.56)
    near(body.position[1] - 2 * Math.sin(angle), 0.1, 5e-7)
    assert.equal(world.score, 1)
  } finally {
    world.dispose()
  }
})

test('Terreno contínuo · só a ponta sobre o furo passa abaixo do plano', () => {
  for (const shape of ['box', 'capsule'] as const) {
    const { world, body, floor } = rotor(shape, 0.2)
    try {
      floor.terrain!.holes = [2]
      body.position[0] = -0.1
      world.step()
      near(body.rotation[2], 72)
      assert.equal(world.score, 0)
    } finally {
      world.dispose()
    }
  }
})

test('Terreno contínuo · o apoio existente preserva giro e avanço tangenciais', () => {
  for (const shape of ['box', 'sphere'] as const) {
    const { world, body, grounded } = setup()
    try {
      body.position = vec(0, 0.5, 0)
      const c = body.collider!
      c.shape = shape
      c.continuous = true
      c.angularDamping = 0
      c.velocity = vec(1, 0, 0)
      c.angularVelocity = shape === 'sphere' ? vec(0, 0, -2) : vec(0, 1, 0)
      for (let i = 0; i < 30; i++) world.step()
      near(body.position[0], 30 * STEP)
      near(body.position[1], 0.5)
      const axis = shape === 'sphere' ? 2 : 1
      near(body.rotation[axis], (c.angularVelocity[axis] * 30 * STEP * 180) / Math.PI)
      assert.ok(grounded())
      assert.equal(world.score, 1)
    } finally {
      world.dispose()
    }
  }
})

test('Terreno contínuo · só sensores alcançados antes do primeiro sólido recebem o evento', () => {
  const { world, body, floor } = rotor('sphere')
  const kernel = new Kernel()
  try {
    const contacts = new TerrainContacts()
    const ground = new Set<string>(),
      pairs = new Set<string>()
    const field = (id: string, y: number, sensor: boolean): Entity => ({
      ...floor,
      id,
      position: vec(0, y, 0),
      collider: part('collider', { sensor }),
    })
    contacts.begin()
    contacts.add(field('depois', -0.5, true))
    contacts.add(floor)
    contacts.add(field('primeiro', 0.25, false))
    contacts.add(field('antes', 0.5, true))
    contacts.capture([body])
    kernel.step([body], 3, STEP, 0, ground, pairs)
    let count = 0
    contacts.resolve(kernel, ground, pairs, (_body, id, row) => {
      ++count
      assert.equal(id, 'primeiro')
      near(row[0], -Math.sqrt(4 - 0.65 ** 2))
      near(row[1], 0.25)
      near(row[2], 1)
      near(row[4], 1)
      near(row[12], 0)
      assert.ok(row[13] > 0)
    })
    assert.equal(count, 1)
    assert.deepEqual(pairs, new Set(['antes', 'primeiro'].map((id) => [id, body.id].sort().join(':'))))
  } finally {
    kernel.dispose()
    world.dispose()
  }
})
