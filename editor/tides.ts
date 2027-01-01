// SPDX-License-Identifier: MIT
import { entity, id, instantiate, part, vec } from '../engine/model'
import type { CSharpComponent, Entity, Project, Rule } from '../engine/model'
import travessia from '../art/tides/Travessia.cs'
import farol from '../art/tides/Farol.cs'
import panorama from '../art/tides/Panorama.cs'
import sky from '../art/tides/aurora.png'
import cove from '../art/tides/enseada.png'
import water from '../art/tides/onda.png'
import foam from '../art/tides/espuma.png'
import gulls from '../art/tides/gaivotas.png'
import cat from '../art/tides/cora.png'
import island from '../art/tides/rocha280.png'
import shore from '../art/tides/rocha460.png'
import palm from '../art/tides/palmeira.png'
import sign from '../art/tides/placa.png'
import flag from '../art/tides/bandeira.png'
import pearl from '../art/tides/perola.png'
import tower from '../art/tides/farol.png'
import light from '../art/tides/brilho.png'

const labels = {
  teclas: [
    'A/D ou setas para andar   ·   Espaço para pular   ·   Leve as pérolas ao farol',
    'A/D or arrows to walk   ·   Space to jump   ·   Bring the pearls to the lighthouse',
  ],
  pontos: ['Pérolas    {score} / {meta}', 'Pearls    {score} / {meta}'],
  tarefa: ['Recolha as pérolas', 'Collect the pearls'],
  chegada: ['Entre no farol', 'Enter the lighthouse'],
  ancora: ['Bandeira de retorno ativada', 'Checkpoint reached'],
  volta: ['De volta à terra firme!', 'Back on dry land!'],
  faltam: [
    'Faltam {faltam} pérolas. Volte pelas ilhas.',
    '{faltam} pearls left. Head back across the islands.',
  ],
  ultima: ['Falta uma pérola. Volte pelas ilhas.', 'One pearl left. Head back across the islands.'],
  vitoria: ['O farol voltou a brilhar!', 'The lighthouse shines again!'],
}

// Cada posição Y é a superfície de apoio. As ilhas centrais recebem uma pérola.
const route = [
  [-6.6, -2.2, 4.6],
  [-2.3, -1.27, 2.8],
  [1.8, -0.41, 3],
  [5.9, -1.12, 2.6],
  [10, -2.01, 3.2],
  [14.1, -1.04, 2.65],
  [18.2, -0.17, 4.6],
]

function contact(action: Rule['action'], value = '', target = ''): Rule {
  return { when: 'enter', test: 'player', action, target, value, once: true }
}
function drift(track: 'x' | 'y', start: number, end: number, duration: number) {
  return part('animator', {
    duration,
    pingpong: true,
    keys: [
      { track, time: 0, value: start, ease: 'smooth' },
      { track, time: duration, value: end, ease: 'smooth' },
    ],
  })
}

export function tides(p: Project): Project {
  p.template = 'tides'
  p.goal = '@teclas'
  p.translations = {
    locales: ['pt-BR', 'en'],
    rows: Object.entries(labels).map(([key, values]) => ({ key, values: [...values] })),
  }
  p.shadows = false
  const scene = p.scenes[0]
  scene.name = 'Enseada das Pérolas'
  scene.background = '#53c9d3'
  const camera = scene.entities.find((e) => e.id === scene.camera)!
  const add = (name: string, props: Partial<Entity> = {}) => {
    const e = entity(name, props)
    scene.entities.push(e)
    return e
  }
  function component(name: string, code: string, values: CSharpComponent['values']): CSharpComponent {
    const script = id()
    p.scripts.push({ id: script, name: name + '.cs', code })
    return { id: id(), script, enabled: true, values }
  }
  function sprite(
    name: string,
    data: string,
    x: number,
    y: number,
    z: number,
    w: number,
    h: number,
    props: Partial<Entity> = {},
  ) {
    let asset = p.assets.find((a) => a.data === data)
    if (!asset) {
      asset = { name: name + '.png', id: id(), kind: 'image', data }
      p.assets.push(asset)
    }
    return add(name, {
      position: vec(x, y, z),
      scale: vec(w, h, 1),
      mesh: part('mesh', { shape: 'sprite', asset: asset.id, unlit: true, cast: false, color: '#ffffff' }),
      ...props,
    })
  }
  const backdrop = add('01 · Horizonte', { locked: true })
  sprite('Sol e mar', sky, 0, 0, -10, 18, 10, { parent: backdrop.id, locked: true })
  sprite('Gaivotas', gulls, -2.8, 2.72, -9, 3.5, 1.39, {
    parent: backdrop.id,
    animator: drift('x', -2.8, -1.5, 7),
  })
  const coast = sprite('02 · Ilhas distantes', cove, 2.3, 1.52, -8, 23, 5, { locked: true })
  const waves = add('03 · Maré', { position: vec(5.9, 0), locked: true })
  sprite('Onda', water, 0, -4.54, 4, 32, 1.8, { parent: waves.id, animator: drift('y', -4.54, -4.39, 1.5) })
  sprite('Espuma', foam, 0, -4.96, 5, 32, 1.8, { parent: waves.id, animator: drift('x', 0, -0.83, 2.3) })
  const splash = add('Respingo', { parent: waves.id, sound: part('sound', { tone: 'tap', volume: 0.26 }) })

  const jump = 9.8
  const hero = sprite('Cora', cat, -6.45, -1.65, 3, 1.08, 1.08, {
    tag: 'player',
    collider: part('collider', { type: 'dynamic', gravity: 1, size: vec(0.56, 0.93, 1), rotationLocks: 4 }),
    controller: part('controller', { mode: 'platform', speed: 5.2, jump }),
    components: [component('Travessia', travessia, { impulso: jump, respingo: splash.id })],
    sound: part('sound', { tone: 'jump', volume: 0.21 }),
  })
  hero.mesh!.frames = 8
  hero.mesh!.fps = 5
  camera.components = [
    component('Panorama', panorama, { viajante: hero.id, ceu: backdrop.id, enseada: coast.id }),
  ]

  const hud = add('04 · Painel')
  const label = (name: string, text: string, x: number, width: number) =>
    add(name, {
      parent: hud.id,
      ui: part('ui', {
        x,
        y: 7,
        width,
        height: 7,
        text,
        size: 23,
        background: '#102c4b',
        opacity: 0.91,
        color: '#fff2b6',
      }),
    })
  label('Pérolas', '@pontos', 11, 18)
  const objective = label('Objetivo', '@tarefa', 84.5, 25)

  for (const [i, [x, y, width]] of route.entries()) {
    const end = i === route.length - 1
    const land = add('Ilha ' + (i + 1), {
      position: vec(x, y),
      collider: part('collider', { size: vec(width, 5.7, 1), offset: vec(0, -2.85) }),
    })
    sprite('Costa ' + (i + 1), width > 4 ? shore : island, 0, -2.7, 0, width, 6, { parent: land.id })
    if (i === 0 || end) {
      sprite('Palmeira ' + (i + 1), palm, end ? 1.8 : -1.32, 1.6, -2, 2.8, 3.25, { parent: land.id })
      if (!i) sprite('Placa', sign, 1.53, 0.49, -1, 0.96, 1, { parent: land.id })
      continue
    }
    if (i === 2 || i === 4) {
      const checkpoint = add('Retorno ' + i / 2, {
        tag: 'retorno',
        position: vec(x, y + 0.52, 1),
        collider: part('collider', { sensor: true, size: vec(width - 0.16, 0.96, 1) }),
      })
      sprite('Bandeira ' + i / 2, flag, -0.96, 0.27, -2, 1.04, 1.62, { parent: checkpoint.id })
      const glint = sprite('Sinal ' + i / 2, light, -1.12, 1.02, 1, 0.84, 0.84, {
        active: false,
        parent: checkpoint.id,
      })
      checkpoint.rules = [contact('enable', '', glint.id)]
    }
    // A animação fica no desenho, em coordenadas locais. Reposicionar a raiz
    // no editor também move o sensor e preserva a altura escolhida ao jogar.
    const point = add('Pérola ' + i, {
      position: vec(x, y + 1.02, 2),
      tag: 'perola',
      collider: part('collider', { sensor: true, size: vec(0.78, 0.82, 1) }),
      sound: part('sound', { tone: 'chime', volume: 0.42 }),
      rules: [contact('add', '1'), contact('sound'), contact('destroy')],
    })
    const view = sprite('Nácar', pearl, 0, 0, 0, 1.08, 1.08, {
      parent: point.id,
      animator: drift('y', -0.07, 0.07, 0.74 + i * 0.08),
    })
    const pair = [point, view]
    if (i === 1) p.prefabs.push({ id: id(), name: 'Pérola', entities: instantiate(pair) })
    const source = p.prefabs[0]
    point.prefab = source.id
    pair.forEach((e, n) => {
      e.prefabLink = { root: point.id, source: source.entities[n].id }
    })
  }

  const gate = add('Farol', {
    position: vec(18.2, 0.43, 0),
    collider: part('collider', { sensor: true, size: vec(1.14, 1.2, 1) }),
    sound: part('sound', { tone: 'chime', volume: 0.62 }),
  })
  sprite('Torre', tower, 0, 1.41, -1, 2.68, 4.02, { parent: gate.id })
  const beam = sprite('Facho', light, 0, 2.57, 1, 3.5, 3.5, { active: false, parent: gate.id })
  gate.components = [
    component('Farol', farol, { meta: route.length - 2, facho: beam.id, objetivo: objective.id }),
  ]
  for (const x of [-9, 20.57])
    add(x < 0 ? 'Limite oeste' : 'Limite leste', {
      locked: true,
      position: vec(x, 0),
      collider: part('collider', { size: vec(0.28, 16, 1) }),
    })
  return p
}
