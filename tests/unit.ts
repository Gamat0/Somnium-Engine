import { test } from 'node:test'
import './layout'
import './selection'
import './web-selection-history'
import './scene-tools'
import './terrain-contact'
import './mesh-contact'
import './mesh-query'
import './hinge'
import './hinge-api'
import './hinge-spring'
import './distance2d'
import './pendulum-study'
import './mixed-surfaces'
import './friction'
import './translation-limit-2d'
import './move-position-2d'
import './trigger-start'
import './contact-face-2d'
import './scene-gravity-vector'
import './scene-camera'
import './camera-stack-api'
import './colors-api'
import './cursor-api'
import './camera-stack-editor'
import './simulation'
import './tides'
import './lookout'
import './template-looks'
import './additive'
import './scene-volumes'
import './unity-api'
import './pipeline-api'
import './light-source-radius'
import './volume-api'
import './renderer-api'
import './hierarchy-activity'
import './labs'
import './signals'
import './event-metadata'
import './persistent-events'
import './angular-kernel'
import './body-interpolation'
import './torque-study'
import './body-simulation2d'
import './animation'
import './contact-api'
import './contact-behavior'
import './sleep-transitions'
import './impact-rotation'
import './oriented-bounds'
import './oriented-queries'
import './body-shapes'
import './queries-legacy2d'
import { testPhysicsSync } from './physics-sync'
import { testBodyForce } from './body-force'
import './animator-api'
import './model-clips'
import assert from 'node:assert/strict'
import { makeProject, templates } from '../editor/templates'
import type { World } from '../engine/world'
import { world } from './managed'
import { testBoreal } from './boreal-unit'
import { testIde } from './ide'
import { testQueries } from './queries'
import { testBoxQueries } from './box-queries'
import { testColliderGeometry } from './collider-geometry'
import { testCollisionFilters } from './collision-filters'
import { testBufferedPhysics } from './buffered-physics'
import { testFilteredQueries2D } from './filtered-queries-2d'
import { testBodyMotion } from './body-motion'
import { testBodyAngular } from './body-angular'
import {
  assignMaterial,
  createMaterial,
  updateMaterial,
  unlinkMaterial,
  removeMaterial,
} from '../engine/materials'
import { pack } from '../engine/export'
import { unzlibSync, strFromU8 } from 'fflate'
import { Clock, STEP } from '../engine/input'
import { project, problems, validate, entity, part, vec, clone, instantiate, subtree } from '../engine/model'
import { Kernel } from '../engine/kernel'
import { sample } from '../engine/animation'
import type { Entity } from '../engine/model'

function steps(w: World, n: number) {
  for (let i = 0; i < n; i++) w.step()
}
function hold(w: World, code: string, n: number) {
  w.input.press(code)
  steps(w, n)
  w.input.release(code)
}
function tap(w: World, code: string) {
  w.input.press(code)
  w.input.release(code)
  w.step()
}
for (const t of templates)
  test('Ciclo do projeto · ' + t.name, () => {
    const original = makeProject(t.key, t.name)
    for (const scene of original.scenes) {
      if (t.key === 'flat' || t.key === 'space') assert.equal(scene.gravity, -9.81)
      assert.equal(scene.maxTranslationSpeed2D, t.key === 'flat' ? 100 : undefined)
    }
    const serialized = JSON.stringify(original)
    const p = validate(JSON.parse(serialized))
    assert.deepEqual(problems(p), [])
    const logs: string[] = []
    const w = world(p, p.start, {
      log: (s, err) => {
        if (err) logs.push(s)
      },
      sound() {},
      stopSound() {},
    })
    steps(w, 60)
    assert.deepEqual(logs, [])
    assert.deepEqual(p, original)
    w.dispose()
  })
test('Tempo e entrada · passos equivalentes e limite de retomada', () => {
  for (const fps of [30, 60, 120, 144]) {
    const c = new Clock()
    let count = 0
    for (let i = 0; i < fps; i++) c.advance(1 / fps, () => count++)
    assert.equal(count, 60)
    assert.equal(c.dropped, 0)
    assert.equal(
      c.advance(5, () => count++),
      8,
    )
    assert.ok(c.dropped >= 291)
  }
})
test('As Duas Portas · colisão, comando único, pausa, abertura e vitória', () => {
  const p = makeProject('doors', 'Portas'),
    before = clone(p),
    sounds: string[] = []
  const w = world(p, p.start, { sound: (e) => sounds.push(e.name), stopSound() {}, log() {} })
  hold(w, 'KeyW', 72)
  assert.ok(w.player!.position[1] < 0)
  hold(w, 'KeyA', 55)
  hold(w, 'ArrowUp', 40)
  hold(w, 'KeyE', 20)
  assert.match(w.message, /trancada/)
  assert.deepEqual(sounds, ['Porta trancada'])
  hold(w, 'KeyD', 110)
  w.input.press('KeyE')
  w.input.release('KeyE')
  new Clock().advance(0.8, () => w.step())
  steps(w, 38)
  assert.deepEqual(sounds, ['Porta trancada', 'Porta livre'])
  assert.ok(w.find('Porta livre')!.position[0] > 6)
  hold(w, 'KeyW', 40)
  assert.equal(w.status, 'won')
  w.restart()
  assert.equal(w.status, 'playing')
  assert.deepEqual(p, before)
  w.dispose()
})
test('Rota das Estrelas · percurso por entrada real sem teleporte', () => {
  const w = world(makeProject('stars', 'Estrelas'))
  steps(w, 30)
  for (const x of [-2.6, 1.6, 5.95]) {
    const start = w.player!.position[0]
    const n = Math.round((x - start) / 5.1 / STEP)
    w.input.press('Space')
    hold(w, 'KeyD', n)
    w.input.release('Space')
    steps(w, 26)
  }
  assert.equal(w.score, 3)
  assert.equal(w.status, 'won')
  w.dispose()
})
test('Ilhas de Âmbar · percurso 3D até o portal', () => {
  const w = world(makeProject('archipelago', 'Ilhas'))
  steps(w, 25)
  hold(w, 'KeyA', 36)
  hold(w, 'KeyD', 72)
  hold(w, 'KeyW', 34)
  w.input.press('Space')
  hold(w, 'KeyW', 38)
  w.input.release('Space')
  hold(w, 'KeyA', 36)
  hold(w, 'KeyW', 15)
  assert.equal(w.score, 3)
  assert.equal(w.status, 'won')
  w.dispose()
})
test('C# · raios, sobreposição 2D e 3D, blocos e etiquetas', () => testQueries(world))
test('C# · caixas orientadas, áreas 2D e varreduras', () => testBoxQueries(world))
test('C# · distância, poses de colisores e separação mínima', () => testColliderGeometry(world))
test('C# · filtros de colisão por par, camada e sessão', () => testCollisionFilters(world))
test('C# · consultas 3D com buffers reutilizáveis', () => testBufferedPhysics(world))
test('C# · filtros de contato 2D com arrays e listas', () => testFilteredQueries2D(world))
test('C# · explosões, poses e referenciais de corpos rígidos', () => testBodyMotion(world))
testBodyAngular(world)
testBodyForce(world)
test('C# · sincronização de poses e filtros 2D/3D', () => testPhysicsSync(world))
test('Materiais · objetos ligados, prefab, independência e Player', () => {
  const p = project('Pigmentos', '3D')
  const a = entity('A', { mesh: part('mesh') }),
    b = entity('B', { mesh: part('mesh', { shape: 'sphere' }) })
  p.scenes[0].entities.push(a, b)
  const m = createMaterial(p, a.mesh!, 'Cobre')
  assignMaterial(b.mesh!, m)
  p.prefabs.push({ id: 'placa', name: 'Placa', entities: [clone(a)] })
  assert.equal(updateMaterial(p, { ...m, color: '#bb6423', metalness: 0.8 }), 3)
  assert.equal(b.mesh!.shape, 'sphere')
  const value = JSON.stringify(p)
  const payload = JSON.parse(strFromU8(unzlibSync(Buffer.from(pack(p), 'base64'))))
  assert.deepEqual(payload.materials, [])
  assert.equal(payload.prefabs[0].entities[0].mesh.color, '#bb6423')
  assert.equal(payload.scenes[0].entities.at(-1).mesh.metalness, 0.8)
  assert.ok(!('material' in payload.prefabs[0].entities[0].mesh))
  assert.equal(JSON.stringify(p), value)
  unlinkMaterial(b.mesh!)
  assert.equal(updateMaterial(p, { ...m, color: '#ffffff' }), 2)
  assert.equal(b.mesh!.color, '#bb6423')
  assert.equal(removeMaterial(p, m.id), 2)
  assert.deepEqual(problems(validate(p)), [])
})
test('Importação Unity · histórico de autoria sobrevive a exclusões e fica fora do Player', () => {
  const p = project('Importações', '3D')
  const batch = {
    fingerprint: 'ab09'.repeat(16),
    scenes: [p.start, 'cena-removida'],
    prefabs: ['prefab_1'],
    materials: ['mat'],
    scripts: ['script'],
    assets: ['textura'],
  }
  p.unityImports = [batch]
  const saved = validate(JSON.parse(JSON.stringify(p)))
  assert.deepEqual(saved.unityImports, [batch])
  assert.deepEqual(problems(saved), [])
  const payload = JSON.parse(strFromU8(unzlibSync(Buffer.from(pack(saved), 'base64'))))
  assert.ok(!('unityImports' in payload))
  assert.deepEqual(saved.unityImports, [batch])
  const check = (unityImports: unknown[]) => validate({ ...p, unityImports })
  assert.equal(check(Array(64).fill(batch)).unityImports?.length, 64)
  assert.throws(() => check(Array(65).fill(batch)), /unityImports/)
  for (const fingerprint of ['a'.repeat(63), 'A'.repeat(64), '0'.repeat(65)])
    assert.throws(() => check([{ ...batch, fingerprint }]), /fingerprint/)
  for (const key of ['scenes', 'prefabs', 'materials', 'scripts', 'assets']) {
    assert.throws(() => check([{ ...batch, [key]: ['id inválido'] }]), /unityImports/)
    assert.throws(() => check([{ ...batch, [key]: Array(129).fill('id') }]), /unityImports/)
  }
})
test('Exportação · mantém os cinco mapas PBR em cenas e prefabs e descarta a imagem órfã', () => {
  const p = project('Texturas', '3D')
  const maps = ['base', 'normal', 'mr', 'ao', 'emit', 'prefab']
  for (const id of [...maps, 'unused'])
    p.assets.push({ id, kind: 'image', name: id, data: 'data:image/png;base64,AA==' })
  const tile = entity('Piso', {
    mesh: part('mesh', {
      asset: 'base',
      normalMap: 'normal',
      metalRoughMap: 'mr',
      occlusionMap: 'ao',
      emissionMap: 'emit',
    }),
  })
  createMaterial(p, tile.mesh!, 'Lit')
  p.scenes[0].entities.push(tile)
  p.prefabs.push({
    id: 'plate',
    name: 'Placa',
    entities: [entity('Placa', { mesh: part('mesh', { normalMap: 'prefab' }) })],
  })
  const packed = JSON.parse(strFromU8(unzlibSync(Buffer.from(pack(p), 'base64'))))
  const game = validate(packed)
  assert.deepEqual(
    game.assets.map((a) => a.id),
    maps,
  )
  assert.deepEqual(problems(game), [])
  assert.equal(game.materials.length, 0)
  assert.equal(p.assets.length, 7)
})
test('C# · projeto para IDE e atualização seletiva dos arquivos externos', testIde)
test('Estação Boreal · dois percursos, registros do observatório e tradução', () => testBoreal(world))
test('Lua · callbacks, isolamento, erro de sintaxe e limite de instruções', () => {
  const k = new Kernel(),
    fn = () => 0
  assert.throws(() => k.load('syntax', 'function f(', fn), /jogo/)
  k.load('loop', 'function update(dt) while true do end end', fn)
  assert.throws(() => k.tick('loop', 1, '', STEP, fn), /Limite/)
  k.load('good', 'assert(io==nil and os==nil and require==nil); function update(dt) score(5) end', fn)
  let score = 0
  k.tick('good', 1, '', STEP, (_, __, x) => (score += x))
  assert.equal(score, 5)
  k.dispose()
})
test('Versão, hierarquia e referências ausentes', () => {
  const p = project('Um', '2D')
  assert.throws(() => validate({ ...p, format: 500 }))
  const c = p.scenes[0].entities[0]
  c.parent = c.id
  assert.throws(() => validate(p), /circular/)
  c.parent = ''
  c.camera!.follow = 'missing'
  assert.ok(problems(p).length)
})
test('Prefabs · cópia reconecta filhos e regras internas', () => {
  const a = entity('A'),
    b = entity('B', { parent: a.id })
  a.rules = part('rules')
  a.rules[0].target = b.id
  const [x, y] = instantiate(subtree([b, a], a.id))
  assert.notEqual(x.id, a.id)
  assert.equal(y.parent, x.id)
  assert.equal(x.rules![0].target, y.id)
})
test('Cenas, sensores e reprodução isolada', () => {
  const p = project('Cenas', '2D'),
    next = makeProject('flat', 'Depois').scenes[0]
  next.name = 'Destino'
  p.scenes.push(next)
  const e = entity('Botão', {
    rules: [{ when: 'click', action: 'scene', target: next.id, value: '', test: '', once: true }],
  })
  p.scenes[0].entities.push(e)
  const w = world(p)
  w.click(e.id)
  w.step()
  assert.equal(w.scene.name, 'Destino')
  w.restart()
  assert.equal(w.scene.name, 'Principal')
  w.dispose()
})
test('Animação e navegação pelo núcleo', () => {
  const e = entity('Agente', {
    animator: part('animator', {
      keys: [
        { time: 0, track: 'x', value: 1, ease: 'linear' },
        { time: 1, track: 'x', value: 3, ease: 'smooth' },
      ],
    }),
    agent: part('agent', { grid: 1 }),
    collider: part('collider', { type: 'dynamic' }),
  })
  sample(e, 0.5)
  assert.equal(e.position[0], 2)
  const k = new Kernel(),
    goal = entity('Alvo', { position: vec(4, 0, 0) })
  const wall = entity('Parede', { position: vec(3, 0, 0), collider: part('collider') })
  const dir = k.navigate(e, goal, [wall], 1)
  assert.equal(dir[0], 0)
  assert.ok(Math.abs(dir[1]) > 0)
})
test('Desempenho do passo fixo em 600 corpos', () => {
  const bodies: Entity[] = []
  for (let i = 0; i < 600; i++)
    bodies.push(
      entity('Caixa', {
        position: vec(i % 40, Math.floor(i / 40) * 1.5, 0),
        collider: part('collider', { type: 'dynamic' }),
      }),
    )
  const k = new Kernel(),
    samples: number[] = []
  for (let i = 0; i < 240; i++) {
    const t = performance.now()
    k.step(bodies, 2, STEP, -22, new Set(), new Set())
    if (i > 20) samples.push(performance.now() - t)
  }
  const p95 = samples.sort((a, b) => a - b)[Math.floor(samples.length * 0.95)]
  console.log('600 corpos, p95 ' + p95.toFixed(3) + ' ms')
  assert.ok(Number.isFinite(p95))
})
test('Órbita Zero · seis acertos, persistência, perda e reinício', () => {
  const map = new Map<string, number>()
  const errors: string[] = []
  const w = world(makeProject('orbit', 'Órbita'), undefined, {
    sound() {},
    stopSound() {},
    log(s, e) {
      if (e) errors.push(s)
    },
    save(k, v) {
      map.set(k, v)
      return true
    },
    read(k) {
      return map.get(k) ?? 0
    },
  })
  tap(w, 'Enter')
  assert.equal(w.scene.name, 'Setor 7')
  w.input.press('Space')
  for (let i = 0; i < 1100 && w.status === 'playing'; i++) {
    const next = w.scene.entities.find((e) => e.name === 'Sonda')
    const x = w.player!.position[0]
    if (next && Math.abs(next.position[0] - x) > 0.1) {
      const direction = x < next.position[0] ? 'KeyD' : 'KeyA'
      w.input.press(direction)
    }
    w.step()
    w.input.release('KeyD')
    w.input.release('KeyA')
  }
  assert.deepEqual(errors, [])
  assert.equal(w.score, 6)
  assert.equal(w.status, 'won')
  assert.equal(map.get('best'), 6)
  w.restart()
  assert.equal(w.variables.get('best'), 6)
  assert.equal(w.score, 0)
  tap(w, 'Enter')
  steps(w, 680)
  assert.equal(w.health, 0)
  assert.equal(w.status, 'lost')
  w.dispose()
})
test('Verificação de sintaxe sem avaliar código de inicialização', () => {
  const k = new Kernel()
  k.check('error("deve rodar apenas durante a partida")')
  assert.throws(() => k.check('function update(dt)\n  bad =\nend'), /jogo:3/)
  k.dispose()
})
test('Máscara, esfera e quina em 2D e 3D', () => {
  const k = new Kernel()
  for (const d of [2, 3]) {
    const ball = entity('Bola', { collider: part('collider', { type: 'dynamic', shape: 'sphere' }) })
    const box = entity('Parede', { position: vec(0.9, 0.9, 0), collider: part('collider') })
    const contacts = new Set<string>()
    k.step([box, ball], d, STEP, 0, new Set(), contacts)
    assert.equal(contacts.size, 0)
    box.position[1] = 0.5
    k.step([box, ball], d, STEP, 0, new Set(), contacts)
    assert.equal(contacts.size, 1)
    contacts.clear()
    box.collider!.mask = 2
    box.position[0] = 0.3
    k.step([box, ball], d, STEP, 0, new Set(), contacts)
    assert.equal(contacts.size, 0)
  }
  k.dispose()
})
test('Primeira pessoa · câmera, parede, mira e movimento local', () => {
  const p = project('Olhar', '3D')
  const player = entity('Humano', {
    position: vec(0, 0.8, 0),
    controller: part('controller', { mode: 'first', eye: 0.6 }),
    collider: part('collider', { type: 'dynamic' }),
    script: { code: 'function update(dt) if pressed("fire") and aimed("Porta",3) then score(1) end end' },
  })
  const door = entity('Porta', { position: vec(0, 1, -2), scale: vec(2, 2, 0.5), collider: part('collider') })
  const wall = entity('Muro', { position: vec(0, 1, -1), scale: vec(1, 2, 0.3), collider: part('collider') })
  p.scenes[0].entities.push(player, door, wall)
  const w = world(p)
  assert.equal(w.aim()?.entity.name, 'Muro')
  tap(w, 'KeyF')
  assert.equal(w.score, 0)
  w.find('Muro')!.active = false
  tap(w, 'KeyF')
  assert.equal(w.score, 1)
  hold(w, 'KeyL', 45)
  hold(w, 'KeyW', 12)
  assert.ok(Math.abs(w.camera!.position[0] - 1) < 0.001)
  assert.ok(Math.abs(w.camera!.position[1] - 1.4) < 0.001)
  assert.equal(w.aim(), undefined)
  w.dispose()
})
test('Temporizadores começam no instante de criação do prefab', () => {
  const p = project('Tempo', '2D')
  const template = entity('Fagulha', {
    rules: [{ when: 'timer', test: '0.5', action: 'destroy', value: '', target: '', once: true }],
  })
  p.prefabs.push({ id: 'spark', name: 'Fagulha', entities: [template] })
  p.scenes[0].entities.push(
    entity('Chave', {
      rules: [{ when: 'key', test: 'fire', action: 'spawn', target: 'spark', value: '', once: true }],
    }),
  )
  const w = world(p)
  steps(w, 600)
  tap(w, 'KeyF')
  steps(w, 29)
  assert.ok(w.find('Fagulha'))
  steps(w, 3)
  assert.equal(w.find('Fagulha'), undefined)
  w.dispose()
})
test('Extensão compilada · patrulha, estado inicial e ausência de registro', () => {
  const p = project('Extensões', '2D')
  const obj = entity('Nuvem', {
    position: vec(1, 2, 3),
    behavior: { id: 'patrol', values: { period: 4, x: 3 } },
  })
  p.scenes[0].entities.push(obj)
  const w = world(p)
  steps(w, 60)
  assert.ok(Math.abs(w.find('Nuvem')!.position[0] - 4) < 0.00001)
  assert.equal(obj.position[0], 1)
  w.restart()
  assert.equal(w.find('Nuvem')!.position[0], 1)
  w.dispose()
  obj.behavior!.id = 'desconhecida'
  assert.match(problems(p)[0], /Extensão indisponível/)
})

test('Ativação tardia inicia o primeiro quadro da animação e prepara os scripts antes do clique', () => {
  const p = project('Instâncias', '2D')
  const obj = entity('Lâmpada', {
    active: false,
    animator: part('animator', {
      loop: false,
      duration: 1,
      keys: [
        { time: 0, track: 'y', value: 2, ease: 'linear' },
        { time: 1, track: 'y', value: 5, ease: 'linear' },
      ],
    }),
    script: { code: 'function start() score(1) end function click() score(2) end' },
  })
  p.scenes[0].entities.push(obj)
  const w = world(p)
  steps(w, 240)
  const lamp = w.find(obj.id)!
  lamp.active = true
  w.click(lamp.id)
  assert.equal(w.score, 3)
  steps(w, 30)
  assert.equal(lamp.position[1], 3.5)
  steps(w, 30)
  assert.equal(lamp.position[1], 5)
  assert.equal(w.score, 3)
  w.dispose()
})
test('Mapa móvel muda a colisão e produz apenas um evento por par de objetos', () => {
  const p = project('Mapa', '2D')
  const map = entity('Ilha', {
    tiles: part('tiles', { solid: true, data: { '0,0': '#aaaaaa', '0,1': '#ffffff' } }),
  })
  const door = entity('Sensor', {
    position: vec(0, 0.5, 0),
    collider: part('collider', { type: 'dynamic', sensor: true }),
    script: { code: 'function enter(o) score(1) end function exit(o) score(10) end' },
  })
  p.scenes[0].entities.push(map, door)
  const w = world(p)
  steps(w, 5)
  assert.equal(w.score, 1)
  w.find(map.id)!.position[0] = 10
  steps(w, 5)
  assert.equal(w.score, 11)
  w.dispose()
})
test('O verificador detecta câmera herdando inatividade e recursos da categoria errada', () => {
  const p = project('Checar', '3D'),
    sc = p.scenes[0]
  const folder = entity('Pasta', { active: false })
  sc.entities.push(folder)
  sc.entities[0].parent = folder.id
  assert.ok(problems(p).some((s) => s.includes('câmera ativa')))
  folder.active = true
  assert.deepEqual(problems(p), [])
  p.assets.push({ id: 'file', kind: 'image', name: 'céu', data: 'data:image/png;base64,AA==' })
  folder.sound = part('sound', { asset: 'file' })
  assert.ok(problems(p).some((s) => s.includes('Tipo de recurso')))
})
