import { entity, object, part, project, vec, id, clone } from '../engine/model'
import type { Project, Entity, Vec, Rule, Mode } from '../engine/model'
import { tides } from './tides'
import { lookout } from './lookout'
import { applyTemplateLook, type TemplateLook } from './template-looks'
import { orbit } from './orbit'
import { boreal } from './boreal'
import { prism } from './prism'
import fall from '../art/components/LimiteDeQueda.cs'
import jump from '../art/components/SomDoSalto.cs'
import spin from '../art/components/Giro.cs'
import portal from '../art/components/Portal.cs'
import type { CSharpComponent } from '../engine/model'
import sky from '../build/art/sky.png'
import island from '../build/art/island.png'
import room from '../build/art/room.png'
import traveler from '../build/art/traveler.png'
import open from '../build/art/open.png'
import locked from '../build/art/locked.png'
import star from '../build/art/star.png'

export const templates = [
  {
    key: 'lookout',
    name: 'Mirante do Sol',
    mode: '3D',
    description: 'Alinhe os relógios solares, erga a ponte e acenda o astrolábio.',
  },
  {
    key: 'tides',
    name: 'Jardim das Marés',
    mode: '2D',
    description: 'Salte entre ilhas, colete cinco pérolas e reacenda o farol com Cora.',
  },
  {
    key: 'archipelago',
    name: 'Ilhas de Âmbar',
    mode: '3D',
    description: 'Explore ruínas, encontre os três cristais e acenda o portal.',
  },
  {
    key: 'stars',
    name: 'Rota das Estrelas',
    mode: '2D',
    description: 'Plataformas, saltos e coleta de estrelas ao pôr do sol.',
  },
  {
    key: 'doors',
    name: 'As Duas Portas',
    mode: '2D',
    description: 'Uma sala com obstáculos, duas portas e apenas uma saída.',
  },
  {
    key: 'orbit',
    name: 'Órbita Zero',
    mode: '2D',
    description: 'Pilote uma nave em duas cenas com disparos, ondas de inimigos e recorde local.',
  },
  {
    key: 'boreal',
    name: 'Estação Boreal',
    mode: '3D',
    description: 'Em primeira pessoa, ligue os relés e envie o sinal da estação.',
  },
  {
    key: 'prism',
    name: 'Prisma',
    mode: '3D',
    description: 'Primeiros passos em 3D. Salte sobre quatro blocos e recolha os cristais.',
  },
  {
    key: 'flat',
    name: 'Cena 2D',
    mode: '2D',
    description: 'Uma câmera ortográfica e espaço para começar do zero.',
  },
  {
    key: 'space',
    name: 'Cena 3D',
    mode: '3D',
    description: 'Uma câmera em perspectiva e um céu com sol controlado pela luz direcional.',
  },
] as const
export type Template = (typeof templates)[number]['key']
function rule(
  when: Rule['when'],
  action: Rule['action'],
  value = '',
  test = '',
  target = '',
  once = false,
): Rule {
  return { when, action, value, test, target, once }
}
function sprites(p: Project) {
  return (
    name: string,
    data: string,
    x: number,
    y: number,
    w: number,
    h: number,
    z: number,
    props: Partial<Entity> = {},
  ) => {
    let a = p.assets.find((a) => a.data === data)
    if (!a) {
      a = { name: name + '.png', id: id(), kind: 'image', data }
      p.assets.push(a)
    }
    return entity(name, {
      position: vec(x, y, z),
      scale: vec(w, h, 1),
      mesh: part('mesh', { shape: 'sprite', color: '#ffffff', asset: a.id, unlit: true }),
      ...props,
    })
  }
}
function wall(name: string, x: number, y: number, w: number, h: number) {
  return entity(name, { position: vec(x, y), scale: vec(w, h, 1), collider: part('collider'), locked: true })
}
function hud(text: string, x = 12, width = 20) {
  return entity('Painel · ' + text, {
    ui: part('ui', { text, x, width, opacity: 0.8, background: '#161529', color: '#ffecb3' }),
  })
}
function floating(y: number) {
  return part('animator', {
    duration: 1.1,
    pingpong: true,
    keys: [
      { time: 0, track: 'y', value: y, ease: 'smooth' },
      { time: 1.1, track: 'y', value: y + 0.19, ease: 'smooth' },
    ],
  })
}
function doors(p: Project) {
  const s = p.scenes[0]
  s.name = 'O santuário'
  p.goal = 'WASD ou setas para mover · E perto de uma porta · Atravesse a passagem livre'
  const sprite = sprites(p)
  const hero = sprite('Viajante', traveler, 0, -3.05, 0.87, 1.02, 2, {
    tag: 'player',
    controller: part('controller'),
    collider: part('collider', { type: 'dynamic', size: vec(0.74, 0.78, 1), rotationLocks: 4 }),
  })
  const lockedDoor = sprite('Porta trancada', locked, -4.6, 2.9, 2.05, 2.28, 1, {
    collider: part('collider'),
    sound: part('sound', { tone: 'error' }),
    rules: [rule('interact', 'message', 'A porta vermelha está trancada.'), rule('interact', 'sound')],
  })
  const free = sprite('Porta livre', open, 4.6, 2.9, 2.05, 2.28, 1, {
    collider: part('collider'),
    sound: part('sound'),
    animator: part('animator', {
      loop: false,
      auto: false,
      duration: 0.65,
      keys: [
        { track: 'x', time: 0, value: 4.6, ease: 'smooth' },
        { track: 'x', time: 0.65, value: 6.8, ease: 'smooth' },
      ],
    }),
    rules: [
      rule('interact', 'animate', '', '', '', true),
      rule('interact', 'sound', '', '', '', true),
      rule('interact', 'message', 'Passagem aberta! Atravesse a soleira.', '', '', true),
    ],
  })
  const goal = entity('Soleira', {
    position: vec(4.6, 3.4),
    scale: vec(1.55, 0.5, 1),
    collider: part('collider', { sensor: true }),
    rules: [rule('enter', 'win', 'Você encontrou a saída!', 'player')],
  })
  const block = object('Obstáculo', 'plane', vec(0, 0.25, 0.35), vec(4, 0.8, 1), '#564769', {
    collider: part('collider'),
    mesh: part('mesh', { shape: 'plane', color: '#544866', unlit: true }),
  })
  const trim = object('Friso', 'plane', vec(0, 0.38, 0.1), vec(0.99, 0.18, 1), '#bb9275', {
    parent: block.id,
  })
  s.entities.push(
    hero,
    lockedDoor,
    free,
    goal,
    block,
    trim,
    sprite('Santuário', room, 0, 0, 160 / 9, 10, -1, { locked: true }),
    wall('Limite · oeste', -8.3, 0, 0.85, 10),
    wall('Limite · leste', 8.3, 0, 0.85, 10),
    wall('Limite · sul', 0, -4.55, 18, 1.1),
    wall('Limite · norte', 0, 4.37, 18, 1),
    wall('Coluna A', 0, 3, 7.1, 2.25),
    wall('Coluna B', 6.95, 3, 2.7, 2.25),
  )
  s.entities.push(wall('Coluna C', -6.95, 3, 2.7, 2.25))
  return p
}
function script(p: Project, name: string, code: string) {
  const file = { id: id(), name: name + '.cs', code }
  p.scripts.push(file)
  return (values: CSharpComponent['values'] = {}): CSharpComponent => ({
    id: id(),
    script: file.id,
    enabled: true,
    values,
  })
}
function stars(p: Project) {
  const limite = script(p, 'LimiteDeQueda', fall)
  const som = script(p, 'SomDoSalto', jump)
  const s = p.scenes[0]
  s.name = 'Vale do crepúsculo'
  p.goal = 'A e D ou setas para mover · Espaço para saltar · Colete as três estrelas'
  const sprite = sprites(p)
  const hero = sprite('Viajante', traveler, -6.85, -2.2, 0.84, 1, 2, {
    tag: 'player',
    collider: part('collider', { type: 'dynamic', gravity: 1, size: vec(0.72, 0.94, 1), rotationLocks: 4 }),
    controller: part('controller', { mode: 'platform', jump: 10, speed: 5.1 }),
    sound: part('sound', { tone: 'jump', volume: 0.28 }),
    components: [limite({ altura: -5.8 }), som()],
    rules: [rule('score', 'win', 'As três estrelas são suas!', '3', '', true)],
  })
  s.entities.push(
    hero,
    sprite('Céu do vale', sky, 0, 0, 160 / 9, 10, -4, { locked: true }),
    hud('★    {score}  /  3', 9, 14),
  )
  for (const [i, [x, y, w]] of [
    [-6.7, -3.2, 4],
    [-2.6, -1.85, 3.05],
    [1.6, -0.5, 3.55],
    [5.95, 0.9, 4],
  ].entries()) {
    s.entities.push(sprite('Plataforma ' + (i + 1), island, x, y, w, 0.9, 0, { collider: part('collider') }))
    if (!i) continue
    const item = sprite('Estrela ' + i, star, x, y + 1.4, 0.85, 0.85, 1, {
      collider: part('collider', { sensor: true }),
      animator: floating(y + 1.4),
      sound: part('sound', { tone: 'chime' }),
      particles: part('particles', { count: 10, spread: 1.05, velocity: vec(0, 0.35, 0), size: 0.055 }),
      rules: [
        rule('enter', 'add', '1', 'player', '', true),
        rule('enter', 'sound', '', 'player'),
        rule('enter', 'destroy', '', 'player'),
      ],
    })
    s.entities.push(item)
    if (i === 1) {
      const f = { id: id(), name: 'Estrela', entities: [clone(item)] }
      p.prefabs.push(f)
      item.prefab = f.id
    }
  }
  s.entities.push(wall('Limite oeste', -9, 0, 0.3, 14), wall('Limite leste', 9, 0, 0.3, 14))
  return p
}
function archipelago(p: Project) {
  const limite = script(p, 'LimiteDeQueda', fall)
  const girar = script(p, 'Giro', spin)
  const entrada = script(p, 'Portal', portal)
  const s = p.scenes[0]
  s.name = 'Jardins suspensos'
  p.goal = 'WASD ou setas para andar · Espaço para pular · Junte os três cristais e entre no portal'
  s.background = '#91c7db'
  s.ambient = '#fff0ee'
  s.power = 1.88
  s.fog = 0.021
  const camera = s.entities[0]
  camera.position = vec(4.2, 11.8, 16.8)
  camera.rotation = vec(-34, 14, 0)
  camera.camera = part('camera', { projection: 'orthographic', size: 12.2 })
  const sun = s.entities[1]
  sun.position = vec(-5, 11, 6)
  sun.light!.power = 2.14
  const add = (e: Entity) => {
    s.entities.push(e)
    return e
  }
  const solid = () => part('collider')
  const box = (name: string, pos: Vec, scale: Vec, color: string, body = false) =>
    add(object(name, 'box', pos, scale, color, body ? { collider: solid() } : {}))
  const hero = add(
    object('Guardião', 'capsule', vec(0, 0.87, 3.35), vec(0.85, 1.38, 0.85), '#ff893d', {
      tag: 'player',
      controller: part('controller', { mode: 'walk', jump: 7.6, speed: 5, face: true }),
      collider: part('collider', { type: 'dynamic', gravity: 1, size: vec(0.8, 1, 0.8), rotationLocks: 7 }),
      components: [limite()],
    }),
  )
  add(object('Viseira', 'sphere', vec(0, 0.16, 0.38), vec(0.77, 0.32, 0.4), '#322846', { parent: hero.id }))
  for (const x of [-0.145, 0.145])
    add(object('Olho', 'sphere', vec(x, 0.18, 0.55), vec(0.09, 0.095, 0.09), '#fff3ca', { parent: hero.id }))
  add(
    object('Cachecol', 'cylinder', vec(0, -0.055, 0), vec(1.09, 0.11, 1.08), '#c03846', { parent: hero.id }),
  )
  add(hud('◆    {score}  /  3', 9, 14))
  const plateau = (x: number, z: number, w: number, h: number, y = 0) => {
    const ground = box('Ilha', vec(x, y - 0.44, z), vec(w, 0.88, h), '#68b78b', true)
    for (let i = 0; i < 3; i++)
      add(
        object(
          'Rocha',
          'box',
          vec(0, -0.95 - i * 0.6, 0),
          vec(0.95 - 0.14 * i, 1, 0.96 - i * 0.16),
          ['#c38770', '#8c6671', '#635575'][i],
          { parent: ground.id },
        ),
      )
  }
  plateau(0, 0, 10.6, 10.6)
  for (const [x, z, y] of [
    [-10, 0, -1],
    [9, 1, -0.6],
    [-8, -9, 1],
    [7, -10, 2],
    [0, -15, 0],
    [-14, 7, 1],
    [15, -6, -1],
  ])
    plateau(x, z, 4, 4, y)
  const stone = '#edc89d'
  for (let i = 0; i < 7; i++)
    box(
      'Caminho',
      vec(((i % 2) - 0.5) * 0.25, 0.03, -3.6 + i * 1.15),
      vec(1.75, 0.07, 0.9),
      i % 2 ? '#e3c49e' : '#f4d6aa',
    )
  const gate = add(
    entity('Portal', {
      position: vec(0, 1.25, -3.9),
      scale: vec(2, 2.5, 0.5),
      collider: part('collider', { sensor: true }),
      components: [entrada()],
    }),
  )
  for (const x of [-1.42, 1.42]) {
    box('Pilar', vec(x, 1.55, -3.9), vec(0.73, 3.1, 0.84), stone, true)
    for (const y of [0.3, 2.72]) box('Friso', vec(x, y, -3.9), vec(0.96, 0.37, 1.1), '#d88a68')
  }
  box('Arco', vec(0, 3.27, -3.9), vec(4.65, 0.5, 1.18), stone)
  box('Cornija', vec(0, 3.63, -3.9), vec(5.1, 0.23, 1.37), '#9e5e59')
  add(object('Selo', 'torus', vec(0, 3.24, -3.22), vec(0.95, 0.95, 0.95), '#ffe292'))
  add(
    entity('Luz do portal', {
      parent: gate.id,
      particles: part('particles', {
        color: '#fff093',
        end: '#fffce1',
        velocity: vec(0, 0.6, 0),
        spread: 0.85,
        count: 64,
      }),
    }),
  )
  let seed = 19
  const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647
  for (const [x, z, h] of [
    [-4.1, -4, 2.55],
    [-4.55, -0.6, 1.85],
    [4.55, -4.35, 2.5],
    [4.85, 1.4, 2.1],
    [-4, 4, 2.1],
    [-10, 0, 2],
    [9, 1, 2.8],
    [-8, -9, 4],
    [7, -10, 4],
    [0, -15, 3],
    [-14, 7, 3],
    [15, -6, 4],
  ]) {
    const y =
      Math.abs(x) > 5 || z < -6
        ? s.entities.find((e) => e.name === 'Ilha' && e.position[0] === x && e.position[2] === z)!
            .position[1] + 0.44
        : 0
    const trunk = add(
      object('Árvore', 'cylinder', vec(x, y + h * 0.48, z), vec(0.45, h, 0.45), '#724458', {
        collider: solid(),
      }),
    )
    for (let j = 0; j < 3; j++)
      add(
        object(
          'Copa',
          'cone',
          vec(0, 0.34 + j * 0.36, 0),
          vec((1 - j * 0.18) * h * 1.95, 0.88, (1 - j * 0.18) * h * 1.95),
          (x < 0 ? ['#cb5363', '#ff8267', '#ffbe6e'] : ['#226369', '#388376', '#80b97c'])[j],
          { parent: trunk.id },
        ),
      )
  }
  for (const [x, z] of [
    [-1.95, 1.3],
    [2.2, -0.95],
  ]) {
    box('Mureta', vec(x, 0.4, z), vec(1.72, 0.8, 0.72), '#b89088', true)
    box('Musgo', vec(x, 0.8, z), vec(1.82, 0.18, 0.79), '#8fbc68')
  }
  const flora = add(entity('Jardim'))
  for (let i = 0; i < 58; i++) {
    const w = rnd() * 0.32 + 0.08
    add(
      object(
        'Flor',
        'crystal',
        vec((1.25 + rnd() * 3.85) * (i % 2 ? 1 : -1), 0.115, rnd() * 10 - 5),
        vec(w, w * 1.65, w),
        ['#f6ae68', '#f7df9c', '#489568', '#e57868'][i % 4],
        { parent: flora.id },
      ),
    )
  }
  for (const [x, z] of [
    [-3, 2.9],
    [3.2, 3.45],
    [2.8, -2.7],
  ]) {
    const item = add(
      object('Cristal', 'crystal', vec(x, 1, z), vec(0.75, 1.37, 0.75), '#ffc947', {
        collider: part('collider', { sensor: true }),
        sound: part('sound'),
        animator: floating(1),
        particles: part('particles', {
          color: '#fff980',
          count: 14,
          size: 0.065,
          spread: 1.65,
          velocity: vec(0, 0.52, 0),
        }),
        components: [girar()],
        rules: [
          rule('enter', 'add', '1', 'player', '', true),
          rule('enter', 'sound', '', 'player'),
          rule('enter', 'destroy', '', 'player'),
        ],
      }),
    )
    item.mesh!.emission = '#a44a06'
    add(
      object('Órbita', 'torus', vec(), vec(1.6, 0.86, 1.6), '#ffce60', {
        parent: item.id,
        rotation: vec(45, 0, 0),
      }),
    )
  }
  return p
}
export function makeProject(template: Template, name: string, look: TemplateLook = 'original') {
  const p = buildTemplate(template, name)
  // Os jogos de exemplo conservam a física usada para desenhar suas fases.
  if (template === 'flat') p.scenes[0].gravity = -9.81
  else if (template !== 'space')
    for (const scene of p.scenes) delete scene.maxTranslationSpeed2D
  return applyTemplateLook(p, look)
}
function buildTemplate(template: Template, name: string) {
  const mode: Mode = templates.find((t) => t.key === template)!.mode
  const p = project(name, mode, template)
  if (template === 'lookout') return lookout(p)
  if (template === 'tides') return tides(p)
  if (template === 'prism') return prism(p)
  return template === 'boreal'
    ? boreal(p)
    : template === 'orbit'
      ? orbit(p)
      : template === 'doors'
        ? doors(p)
        : template === 'stars'
          ? stars(p)
          : template === 'archipelago'
            ? archipelago(p)
            : p
}
