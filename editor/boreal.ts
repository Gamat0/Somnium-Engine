// SPDX-License-Identifier: MIT
import { entity, id, part, vec } from '../engine/model'
import type { CSharpValue, Entity, Project, Shape, Vec } from '../engine/model'
import relaySource from '../art/boreal/BorealRelay.cs'
import missionSource from '../art/boreal/BorealMission.cs'
import antennaSource from '../art/boreal/BorealAntenna.cs'
import archiveSource from '../art/boreal/BorealArchive.cs'
import deck from '../build/art/boreal-deck.png'
import metal from '../build/art/boreal-metal.png'
import mark from '../build/art/boreal-mark.png'
import planet from '../build/art/boreal-planet.png'
import glow from '../build/art/boreal-glow.png'
import screen from '../build/art/boreal-screen.png'
import hatch from '../build/art/boreal-hatch.png'

type Surface = Partial<NonNullable<Entity['mesh']>>
const cyan = '#76edf9',
  ice = '#d0faff',
  amber = '#ffb552',
  dark = '#121e2d',
  steel = '#51657c'
const lit: Surface = { unlit: true, cast: false }
const machined: Surface = { metalness: 0.18, roughness: 0.48 }
const signs = {
  controls: [
    'WASD para andar   •   Botão direito + mouse ou IJKL para mirar   •   E para usar',
    'WASD to move   •   Right mouse + drag or IJKL to aim   •   E to use',
  ],
  count: ['BOREAL     /     RELÉS   {score} DE 3', 'BOREAL     /     RELAYS   {score} OF 3'],
  restore: ['Ligue os relés 01 e 02', 'Power up relays 01 and 02'],
  first: ['Ligue o relé 01 à esquerda', 'Power up relay 01 on the left'],
  second: ['Ligue o relé 02 à direita', 'Power up relay 02 on the right'],
  third: ['Ligue o relé 03 no observatório', 'Power up relay 03 in the observatory'],
  send: ['Use TX para pedir resgate', 'Use TX to call for rescue'],
  sending: ['Enviando sinal    {signal}%', 'Sending signal    {signal}%'],
  use: ['E   ·   Usar painel', 'E   ·   Use panel'],
  online: ['Relé já conectado', 'Relay already online'],
  power: ['Energia auxiliar ligada', 'Auxiliary power online'],
  access: ['Acesso liberado. Siga as luzes azuis.', 'Access granted. Follow the blue lights.'],
  ready: ['Antena pronta. Procure o painel TX.', 'Antenna ready. Find the TX panel.'],
  log1: [
    'Registro 01   /   A tempestade em Nix derrubou a antena. A nave de resgate ainda está em órbita.',
    'Log 01   /   The storm on Nix knocked out the antenna. The rescue ship is still in orbit.',
  ],
  log2: [
    'Registro 02   /   O sinal TX pode levar os dois arquivos. Há outro registro na eclusa de entrada.',
    'Log 02   /   TX can send both files. The other log is at the entrance airlock.',
  ],
  rescued: ['Sinal recebido! Resgate a caminho.', 'Signal received! Rescue is on the way.'],
  recovered: [
    'Resgate confirmado. Os dois registros de Nix foram salvos!',
    'Rescue confirmed. Both Nix logs were saved!',
  ],
}

export function boreal(p: Project): Project {
  p.goal = '@controls'
  p.translations = {
    locales: ['pt-BR', 'en'],
    rows: Object.entries(signs).map(([key, values]) => ({ key, values: [...values] })),
  }
  p.shadows = false
  const scene = p.scenes[0]
  scene.name = 'Estação Boreal'
  scene.background = '#030a1b'
  scene.ambient = '#b8d7ff'
  scene.power = 1.15
  const camera = scene.entities.find((e) => e.id === scene.camera)!
  camera.position = vec(0, 1.55, 7.6)
  camera.rotation = vec()
  camera.camera = part('camera', { projection: 'perspective', fov: 66 })
  const sun = scene.entities.find((e) => e.light)!
  sun.name = 'Luz refletida pelo planeta'
  sun.position = vec(-7, 9, 6)
  sun.light = part('light', { type: 'sun', power: 1.65, color: '#c0d4ff' })

  function image(name: string, data: string) {
    const key = id()
    p.assets.push({ id: key, name: name + '.png', kind: 'image', data })
    return key
  }
  // As nervuras e chapas usam luz pintada. As luzes dinâmicas iluminam o piso e os equipamentos.
  const plating: Surface = { asset: image('Chapa naval', metal), ...lit }
  const rib = '#30425a'
  const caution: Surface = { asset: image('Faixa de segurança', mark), ...lit }
  const haze: Surface = { asset: image('Difusor', glow), ...lit, opacity: 0.36 }
  const floor: Surface = { asset: image('Piso modular', deck), roughness: 0.45, metalness: 0.2, tile: 9 }
  const orbit: Surface = { asset: image('Gigante de gelo', planet), ...lit }
  const glass: Surface = { asset: image('Mostrador', screen), ...lit }
  const shutter: Surface = { asset: image('Fecho naval', hatch), ...lit }
  function script(name: string, code: string) {
    const key = id()
    p.scripts.push({ id: key, name: name + '.cs', code })
    return (values: Record<string, CSharpValue>) => ({ id: id(), script: key, enabled: true, values })
  }
  const relay = script('BorealRelay', relaySource)
  const mission = script('BorealMission', missionSource)
  const antenna = script('BorealAntenna', antennaSource)
  const archive = script('BorealArchive', archiveSource)

  function add(name: string, position: Vec, properties: Partial<Entity> = {}) {
    const result = entity(name, { position, ...properties })
    scene.entities.push(result)
    return result
  }
  function group(parent: Entity, name: string, position: Vec = vec()) {
    return add(name, position, { parent: parent.id })
  }
  function shape(
    parent: Entity,
    name: string,
    kind: Shape,
    position: Vec,
    scale: Vec,
    color: string,
    surface: Surface = {},
    rotation: Vec = vec(),
  ) {
    return add(name, position, {
      parent: parent.id,
      scale,
      rotation,
      mesh: part('mesh', { shape: kind, color, cast: false, ...surface }),
    })
  }
  const box = (
    parent: Entity,
    name: string,
    at: Vec,
    size: Vec,
    color: string,
    surface?: Surface,
    angles?: Vec,
  ) => shape(parent, name, 'box', at, size, color, surface, angles)
  const face = (
    parent: Entity,
    name: string,
    at: Vec,
    w: number,
    h: number,
    color: string,
    surface?: Surface,
    angles?: Vec,
  ) => shape(parent, name, 'plane', at, [w, h, 1], color, surface, angles)
  const text = (parent: Entity, label: string, at: Vec, w: number, h: number, color = ice) =>
    shape(parent, 'Inscrição ' + label, 'text', at, [w, h, 1], color, { ...lit, text: label })
  const body = (name: string, at: Vec, size: Vec, offset: Vec = vec()) =>
    add(name, at, { collider: part('collider', { size, offset }) })

  add('Operadora de rádio', [0, 0.85, 7.6], {
    tag: 'player',
    controller: part('controller', { mode: 'first', speed: 4, jump: 0, eye: 0.7, sensitivity: 0.18 }),
    collider: part('collider', { type: 'dynamic', size: [0.72, 1.7, 0.72], gravity: 1, rotationLocks: 7 }),
  })

  // Os consoles são corpos na raiz. Suas peças visuais usam coordenadas locais.
  function consoleUnit(label: string, x: number, z: number) {
    const tx = label === 'TX'
    const panel = body(tx ? 'TX · Transmissor' : 'Relé ' + label, [x, 0, z], [2.1, 2.6, 1.84], [0, 1.3, 0])
    panel.tag = 'boreal-panel'
    panel.sound = part('sound', { tone: tx ? 'jump' : 'chime', spatial: true, volume: 0.6 })
    const tone = tx ? cyan : amber
    face(
      panel,
      'Sombra de contato',
      [0, 0.01, 0],
      3.6,
      2.5,
      '#000411',
      { ...haze, opacity: 0.9 },
      [-90, 0, 0],
    )
    box(panel, 'Base', [0, 0.16, 0], [2, 0.32, 1.1], steel, machined)
    box(panel, 'Pedestal', [0, 0.53, -0.1], [1.53, 0.66, 0.83], '#91a9bc', plating)
    box(panel, 'Moldura', [0, 1.53, -0.04], [1.96, 1.77, 0.65], steel, machined)
    face(panel, 'Vidro', [0, 1.55, 0.292], 1.57, 1.57, '#ffffff', glass)
    box(panel, 'Teclado', [0, 0.655, 0.21], [1.84, 0.13, 0.66], dark, lit, [-12, 0, 0])
    face(panel, 'Zona de manutenção', [0, 0.405, 0.32], 1.31, 0.105, '#ffffff', caution)
    const indicator = group(panel, 'Indicador ' + label)
    for (const side of [-1, 1]) {
      box(panel, 'Guarda lateral', [side * 0.968, 1.49, 0], [0.16, 1.82, 0.78], dark, lit)
      box(indicator, 'Lâmina de status', [side * 0.968, 1.54, 0.405], [0.048, 1.39, 0.035], tone, lit)
    }
    shape(indicator, 'Anel de estado', 'torus', [0, 1.55, 0.32], [1.12, 1.12, 0.55], tone, lit)
    box(indicator, 'Luz superior', [0, 2.42, 0], [1.32, 0.06, 0.34], tone, lit)
    face(indicator, 'Reflexo', [0, 2.445, 0.4], 2.33, 0.72, tone, haze)
    text(panel, label, [0, 1.55, 0.35], 2.65, 0.74)
    return { panel, indicator }
  }
  const terminals = [consoleUnit('01', -4, 2.35), consoleUnit('02', 4, 2.35), consoleUnit('03', -4, -6.1)]
  const tx = consoleUnit('TX', 0, -6.1)
  for (const [i, t] of terminals.entries())
    t.panel.components = [relay({ channel: i + 1, transmitter: tx.panel.id, indicator: t.indicator.id })]

  const rotor = group(tx.panel, 'Antena · eixo', [0, 3.9, -0.22])
  rotor.light = part('light', { color: '#42ecff', power: 8, range: 5 })
  shape(rotor, 'Bobina externa', 'torus', vec(), [2.5, 2.5, 0.7], cyan, lit)
  shape(rotor, 'Bobina polar', 'torus', vec(), [1.92, 1.92, 0.78], ice, lit, [0, 55, 31])
  shape(rotor, 'Núcleo', 'crystal', vec(), [0.64, 1.1, 0.63], '#86eeff', {
    emission: '#168abc',
    metalness: 0.25,
  })
  for (const side of [-1, 1])
    box(rotor, 'Contato', [side * 1.15, 0, 0.015], [0.21, 0.36, 0.22], steel, machined)
  face(rotor, 'Halo', [0, 0, 0.1], 3.35, 3.35, cyan, { ...haze, opacity: 0.43 })
  rotor.particles = part('particles', {
    color: '#c4faff',
    end: '#36ccff',
    count: 55,
    lifetime: 2,
    spread: 1.75,
    size: 0.048,
    velocity: [0, 0.32, 0],
  })

  const gate = body('Comporta do observatório', [0, 0, -1.65], [4.55, 1.92, 0.27], [0, 0.96, 0])
  gate.sound = part('sound', { tone: 'tap', volume: 0.46 })
  box(gate, 'Chapa móvel', [0, 0.96, 0], [4.55, 1.92, 0.26], dark, machined)
  face(gate, 'Aviso', [0, 0.33, 0.136], 4.5, 0.19, '#ffffff', caution)
  face(gate, 'Trava', [0, 1.14, 0.136], 4.53, 1.23, '#ffffff', shutter)
  box(gate, 'Linha de vedação', [0, 1.89, 0], [4.56, 0.06, 0.28], amber, lit)
  text(gate, 'BOREAL', [0, 1.14, 0.14], 3.08, 0.62)
  for (const side of [-1, 1]) {
    const separator = body('Divisória lateral', [side * 3.44, 0.96, -1.65], [2.35, 1.92, 0.6])
    box(separator, 'Blindagem', vec(), [2.35, 1.92, 0.6], '#6d88a0', plating)
    box(separator, 'Pistão', [-side * 1.08, 0.1, 0], [0.35, 2.16, 0.85], steel, machined)
    box(separator, 'Guia', [-side * 1.08, 0.14, 0.44], [0.065, 1.78, 0.04], cyan, lit)
  }

  function recorder(index: number, x: number, z: number) {
    const log = body('Gravador 0' + index, [x, 0, z], [1.87, 2.06, 0.64], [0, 1.03, 0])
    log.tag = 'boreal-panel'
    log.sound = part('sound', { tone: 'tap', volume: 0.46 })
    const enclosure = group(log, 'Caixa de dados')
    if (index === 1) enclosure.rotation[1] = 180
    if (index === 2) box(enclosure, 'Suporte', [0, 0.6, 0], [0.86, 1.2, 0.47], '#6d88a0', plating)
    box(enclosure, 'Gabinete', [0, 1.55, 0], [1.86, 0.98, 0.51], steel, machined)
    face(enclosure, 'Tela', [0, 1.55, 0.26], 1.74, 0.84, '#0b172a', lit)
    text(enclosure, 'LOG 0' + index, [0, 1.55, 0.27], 2.08, 0.46, '#e7d8ff')
    const reader = box(enclosure, 'Leitor', [0, 1.22, 0.28], [1.36, 0.039, 0.045], '#cf8cff', lit)
    log.components = [archive({ reader: reader.id, entry: '@log' + index })]
  }
  recorder(1, 0, 8.79)
  recorder(2, 4, -6.1)

  const visor = add('Visor da operadora', vec())
  function label(
    name: string,
    caption: string,
    x: number,
    y: number,
    w: number,
    h: number,
    color: string,
    active = true,
  ) {
    return add(name, vec(), {
      parent: visor.id,
      active,
      ui: part('ui', {
        text: caption,
        x,
        y,
        width: w,
        height: h,
        size: 19,
        color,
        background: '#061624',
        opacity: 0.87,
      }),
    })
  }
  label('Relés ativos', '@count', 13.5, 6, 22, 6.2, ice)
  const objective = label('Objetivo', '@restore', 80, 6, 35, 6.2, '#ffdaa4')
  const prompt = label('Interação', '@use', 50, 66, 17, 5.6, ice, false)
  const progress = label('Sinal', '{signal}', 50, 67, 38, 2, cyan, false)
  progress.ui!.type = 'bar'
  tx.panel.components = [
    mission({ gate: gate.id, objective: objective.id, prompt: prompt.id, progress: progress.id }),
    antenna({ rotor: rotor.id, indicator: tx.indicator.id }),
  ]

  // Uma caixa física cobre o piso inteiro. As ranhuras, marcas e luzes não precisam de física.
  const deckBody = body('Convés pressurizado', [0, -0.16, 0], [16, 0.32, 20])
  face(deckBody, 'Piso modular', [0, 0.16, 0], 16, 20, '#b7cae0', floor, [-90, 0, 0])
  for (const side of [-1, 1]) {
    box(deckBody, 'Canal de cabos', [side * 1.57, 0.167, 0], [0.36, 0.04, 19.98], '#091828', lit)
    box(deckBody, 'Trilha do observatório', [side * 1.57, 0.192, 0], [0.046, 0.012, 19.98], cyan, lit)
    face(
      deckBody,
      'Reflexo da trilha',
      [side * 1.57, 0.202, 0],
      0.8,
      24,
      cyan,
      { ...haze, opacity: 0.26 },
      [-90, 0, 0],
    )
    box(deckBody, 'Faixa de segurança', [side * 4.1, 0.17, 0], [0.053, 0.02, 19.98], amber, lit)
    for (const z of [-3.75, 0.4, 3.15, 5.25]) {
      box(deckBody, 'Direção', [side * 0.205, 0.178, z], [0.49, 0.016, 0.095], '#9bcdd6', lit, [
        0,
        -side * 28,
        0,
      ])
    }
  }
  const hull = add('Estrutura do hangar', vec())
  for (const side of [-1, 1]) {
    const rail = body(side < 0 ? 'Corrimão oeste' : 'Corrimão leste', [side * 4.48, 0.6, 0], [0.24, 1.2, 20])
    box(rail, 'Soleira', [0, -0.45, 0], [0.26, 0.3, 19.9], dark, lit)
    box(rail, 'Corrimão', [0, 0.21, 0], [0.16, 0.12, 19.85], rib, lit)
    box(rail, 'Linha âmbar', [-side * 0.086, 0.21, 0], [0.017, 0.032, 19.85], amber, lit)
    for (const z of [-9.7, -6, -2, 2, 6, 9.7])
      box(rail, 'Montante', [0, -0.16, z], [0.17, 0.85, 0.17], rib, lit)
    box(hull, 'Rodapé', [side * 7.5, 0.5, 0], [0.7, 1, 20], '#7388a8', plating)
    box(hull, 'Longarina', [side * 7.35, 5.64, 0], [0.65, 0.55, 20], dark, lit)
    box(hull, 'Luz da escotilha', [side * 7.01, 5.65, 0], [0.04, 0.1, 20], cyan, lit)
    box(hull, 'Calha superior', [side * 3.3, 6.77, 0], [0.65, 0.42, 20], dark, lit)
    box(hull, 'Luz superior', [side * 3.3, 6.54, 0], [0.21, 0.038, 20], ice, lit)
    for (const z of [-9.6, -4.3, 1, 6.3, 9.6]) {
      box(hull, 'Costela', [side * 7.42, 3.08, z], [0.55, 5.9, 0.56], rib, lit)
      box(hull, 'Diagonal', [side * 5.3, 6.13, z], [4.8, 0.56, 0.63], rib, lit, [0, 0, -side * 16])
      box(hull, 'Abraçadeira', [side * 7.42, 1.47, z], [0.76, 1.41, 0.92], '#8293ac', plating)
    }
    const pipe = group(hull, 'Tanque de ar', [side * 6, 0.02, -0.9])
    shape(pipe, 'Tubo de pressão', 'cylinder', [0, 2.75, 0], [1.22, 5.5, 1.22], '#15506c', {
      emission: '#0c455b',
    })
    for (const h of [0.52, 2.9, 5.03]) {
      shape(pipe, 'Flange', 'cylinder', [0, h, 0], [1.51, 0.52, 1.51], steel, machined)
      shape(pipe, 'Faixa luminosa', 'cylinder', [0, h + 0.29, 0], [1.34, 0.085, 1.34], cyan, lit)
    }
    box(pipe, 'Coluna de plasma', [-side * 0.57, 2.77, 0.26], [0.068, 3.92, 0.15], cyan, lit)
    face(
      hull,
      'Reflexo da baliza',
      [side * 3.76, 0.013, 4.67],
      5.5,
      7.2,
      '#ff9240',
      { ...haze, opacity: 0.25 },
      [-90, 0, 0],
    )
  }
  add('Luz de acesso', [0, 3, 1.4], {
    parent: hull.id,
    light: part('light', { power: 42, range: 8, color: '#53ddff' }),
  })
  for (const z of [-9.6, -4.3, 1, 6.3, 9.6]) {
    box(hull, 'Travessa', [0, 6.9, z], [6.8, 0.38, 0.52], rib, lit)
    box(hull, 'Luminária', [0, 6.68, z], [3.5, 0.07, 0.26], ice, lit)
  }
  const aft = body('Eclusa de entrada', [0, 3.36, 9.73], [15, 6.72, 0.46])
  box(aft, 'Parede dupla', vec(), [15, 6.72, 0.45], '#6380a3', { ...plating, tile: 3 })
  for (const side of [-1, 1]) {
    box(aft, 'Folha', [side * 1.2, -1.19, -0.42], [2.35, 4.37, 0.42], '#95a6bc', plating)
    box(aft, 'Trava', [side * 2.37, -1.15, -0.64], [0.087, 4.29, 0.15], amber, lit)
  }
  const forward = body('Janela panorâmica', [0, 3.3, -9.76], [15, 6.6, 0.35])
  box(forward, 'Proteção inferior', [0, -2.72, 0], [15, 1.16, 0.49], rib, lit)
  box(forward, 'Luz de bordo', [0, -2.1, 0.14], [15, 0.049, 0.24], cyan, lit)
  for (const side of [-1, 1]) {
    box(forward, 'Moldura diagonal', [side * 7.3, 0.45, 0], [0.3, 6, 0.35], rib, lit, [0, 0, -side * 15])
  }

  const sky = add('Órbita de Nix', vec())
  face(sky, 'Nix e sua lua', [-14, 9, -43], 25.6, 16, '#ffffff', orbit)
  // A nave em espera deriva lentamente diante da janela do observatório.
  const ship = group(sky, 'Nave de resgate', [13, 7.5, -44])
  ship.rotation = [-9, -35, -13]
  ship.animator = part('animator', {
    duration: 14,
    pingpong: true,
    keys: [
      { track: 'x', time: 0, value: 13, ease: 'smooth' },
      { track: 'x', time: 14, value: 16, ease: 'smooth' },
      { track: 'y', time: 0, value: 7.5, ease: 'smooth' },
      { track: 'y', time: 14, value: 9.2, ease: 'smooth' },
    ],
  })
  box(ship, 'Asa', [0, 0, -0.38], [8.6, 0.35, 1.85], '#596f8b', lit)
  box(ship, 'Cabine', [0, 0.32, 0], [2.78, 1.64, 4.08], '#e1f5ff', plating)
  box(ship, 'Para-brisa', [0, 0.67, 2.04], [2.3, 0.48, 0.15], cyan, lit)
  box(ship, 'Mastro', [0, 1.45, -1], [0.21, 1.7, 0.28], steel, lit)
  box(ship, 'Farol', [0, 2.38, -1], [0.28, 0.22, 0.35], amber, lit)
  for (const side of [-1, 1]) {
    shape(
      ship,
      'Propulsor',
      'cylinder',
      [side * 3.48, 0, -0.3],
      [1.53, 4.58, 1.53],
      '#a5bacd',
      machined,
      [90, 0, 0],
    )
    shape(ship, 'Luz de navegação', 'circle', [side * 3.48, 0, 2.01], [1.15, 1.15, 1], amber, lit)
    shape(ship, 'Entrada de ar', 'circle', [side * 3.48, 0, 2.03], [0.91, 0.91, 1], dark, lit)
  }
  for (const [x, y, z, spread] of [
    [0, 6, -48, 60],
    [-37, 8, 0, 44],
    [37, 8, 0, 44],
    [0, 34, 0, 42],
  ]) {
    add('Campo estelar', [x, y, z], {
      parent: sky.id,
      particles: part('particles', {
        color: '#fff4cf',
        end: '#92c9ff',
        count: 870,
        lifetime: 80,
        spread,
        size: 0.11,
        velocity: vec(),
      }),
    })
  }
  return p
}
