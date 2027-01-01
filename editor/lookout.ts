// SPDX-License-Identifier: MIT
import { entity, part, vec, id, materialSchema } from '../engine/model'
import type { Entity, Project, Shape, Vec, Material, CSharpValue } from '../engine/model'
import { assignMaterial } from '../engine/materials'
import clock from '../art/lookout/RelogioSolar.cs'
import solar from '../art/lookout/MiranteSolar.cs'
import rescue from '../art/lookout/RetornoAoCais.cs'
import villa from '../art/lookout/fachada.png'
import dial from '../art/lookout/mostrador.png'
import star from '../art/lookout/estrela.png'
import ceramic from '../art/lookout/mosaico.png'
import wave from '../art/lookout/mar.png'
import glow from '../art/lookout/aura.png'
import dome from '../art/lookout/cupula.png'
import trim from '../art/lookout/friso.png'

const signs: Record<string, string[]> = {
  controls: [
    'WASD andar   •   Botão direito + mouse ou IJKL mirar   •   E usar   •   H dica',
    'WASD move   •   Right mouse + drag or IJKL aim   •   E use   •   H hint',
  ],
  alinhe: ['Aponte as agulhas para as estrelas   ·   H dica', 'Point the hands at the stars   ·   H hint'],
  dica: [
    'Giros restantes     Oeste {oeste}    ·    Leste {leste}',
    'Turns left     West {oeste}    ·    East {leste}',
  ],
  engrenagens: ['Cada giro move a outra agulha meia volta.', 'Each turn moves the other hand half a turn.'],
  encaixe: ['As estrelas se alinharam!', 'The stars have aligned!'],
  subindo: ['A ponte está subindo', 'The bridge is rising'],
  atravesse: ['Atravesse a ponte e acenda o astrolábio', 'Cross the bridge and light the astrolabe'],
  acendendo: ['Captando luz solar    {luz}%', 'Collecting sunlight    {luz}%'],
  girar: ['E   ·   Girar agulha', 'E   ·   Turn hand'],
  ativar: ['E   ·   Acender o sol', 'E   ·   Light the sun'],
  volta: ['De volta ao cais. Seu progresso foi mantido.', 'Back at the pier. Your progress is safe.'],
  fim: ['O farol do Mirante voltou a guiar os barcos!', 'The beacon guides the ships once again!'],
}
for (const [index, hour] of [6, 9, 12, 3].entries()) {
  signs['oeste' + index] = ['OESTE    ' + hour + 'h   /   9h', 'WEST    ' + hour + 'h   /   9h']
  signs['leste' + index] = ['LESTE    ' + hour + 'h   /   3h', 'EAST    ' + hour + 'h   /   3h']
}
type Mesh = NonNullable<Entity['mesh']>
export function lookout(p: Project): Project {
  p.goal = '@controls'
  p.translations = {
    locales: ['pt-BR', 'en'],
    rows: Object.entries(signs).map(([key, values]) => ({ key, values: [...values] })),
  }
  p.shadows = true
  const s = p.scenes[0],
    [cam, sun] = s.entities
  s.name = 'Mirante do Sol'
  s.sky = 'lagoon'
  s.background = '#74d9e2'
  s.ambient = '#c4e3ff'
  s.ambientGround = '#e6c9ad'
  s.power = 1.38
  s.fog = 0.013
  s.fogColor = '#8ae4ed'
  cam.position = vec(0, 1.6, 10.2)
  cam.rotation = vec()
  cam.camera = part('camera', { projection: 'perspective', fov: 61 })
  s.editorView = {
    position: [0, 3.2, 12.8],
    rotation: [0, 0, 0],
    camera: part('camera', { projection: 'perspective', fov: 48 }),
  }
  sun.position = [-14, 21, 11]
  sun.light = part('light', { type: 'sun', power: 3.2, shadows: true, color: '#ffe6bb' })
  s.volumes = [
    {
      name: 'Luz de verão',
      enabled: true,
      weight: 1,
      local: false,
      center: vec(),
      radius: 5,
      falloff: 1,
      exposure: 0.05,
      contrast: 0.06,
      saturation: 0.05,
      temperature: 0.025,
      vignette: 0.18,
      distortion: 0,
      fringe: 0,
      grain: 0,
      tint: '#ffffff',
      filmic: 0.4,
      bloom: 0.17,
      threshold: 0.96,
      spread: 1.2,
    },
  ]
  function script(name: string, code: string) {
    const script = id()
    p.scripts.push({ id: script, name: name + '.cs', code })
    return (values: Record<string, CSharpValue>) => ({ id: id(), script, enabled: true, values })
  }
  const turn = script('RelogioSolar', clock),
    engine = script('MiranteSolar', solar),
    reset = script('RetornoAoCais', rescue)
  function add(name: string, position: Vec, parent?: Entity, props: Partial<Entity> = {}) {
    const o = entity(name, { position, parent: parent?.id ?? '', ...props })
    s.entities.push(o)
    return o
  }
  function body(name: string, at: Vec, size: Vec, offset = vec()) {
    return add(name, at, undefined, { collider: part('collider', { size, offset }) })
  }
  function mat(name: string, color: string, options: Partial<Mesh> = {}, data?: string) {
    if (data) {
      const asset = id()
      p.assets.push({ id: asset, name: name + '.png', data, kind: 'image' })
      options.asset = asset
    }
    const material = materialSchema.parse({ id: id(), name, ...part('mesh', { color, ...options }) })
    p.materials.push(material)
    return material
  }
  const stone = mat('Pedra de cal', '#ffe9c7'),
    gold = mat('Latão polido', '#ffbb54', { metalness: 0.34, roughness: 0.32, emission: '#4f2807' }),
    teal = mat('Esmalte petróleo', '#07566b'),
    clay = mat('Terracota', '#d65b38'),
    leaf = mat('Cipreste', '#14785f'),
    rose = mat('Primavera', '#e63a68'),
    inlay = mat('Friso de azulejo', '#ffffff', { tile: 5, tileY: 1 }, trim),
    roof = mat('Cobre esmaltado', '#ffffff', { tile: 12, tileY: 1, roughness: 0.38 }, dome),
    house = mat('Casario caiado', '#ffffff', {}, villa),
    water = mat('Mar de verão', '#ffffff', { unlit: true, tile: 18 }, wave),
    mosaic = mat('Ladrilho', '#ffffff', { tile: 6, tileY: 4 }, ceramic),
    face = mat('Mostrador celeste', '#ffffff', { unlit: true }, dial),
    mark = mat('Estrela guia', '#ffffff', { unlit: true }, star),
    aura = mat('Halo de luz', '#ffe180', { unlit: true, opacity: 0.7, alphaMode: 'additive' }, glow),
    light = mat('Luz solar', '#ffdb65', { emission: '#ffe071', emissionIntensity: 2.4 })
  function shape(
    parent: Entity,
    name: string,
    kind: Shape,
    at: Vec,
    scale: Vec,
    m: Material,
    rotation = vec(),
    cast = true,
  ) {
    const mesh = part('mesh', { shape: kind, cast })
    assignMaterial(mesh, m)
    return add(name, at, parent, { mesh, scale, rotation })
  }
  const box = (parent: Entity, name: string, at: Vec, size: Vec, m: Material, rot = vec()) =>
    shape(parent, name, 'box', at, size, m, rot)
  const column = (parent: Entity, name: string, at: Vec, width: number, height: number, m: Material) =>
    shape(parent, name, 'cylinder', at, [width, height, width], m)
  const ring = (parent: Entity, name: string, at: Vec, width: number, m: Material, rot = vec()) =>
    shape(parent, name, 'torus', at, [width, width, width * 0.45], m, rot)
  const plane = (parent: Entity, name: string, at: Vec, w: number, h: number, m: Material, rot = vec()) =>
    shape(parent, name, 'plane', at, [w, h, 1], m, rot, false)
  const flat = vec(-90, 0, 0)
  add('Guardião do farol', [0, 0.85, 10.2], undefined, {
    tag: 'player',
    controller: part('controller', { mode: 'first', speed: 4.2, jump: 0, eye: 0.75, sensitivity: 0.19 }),
    collider: part('collider', { type: 'dynamic', size: [0.68, 1.7, 0.68], gravity: 1, rotationLocks: 7 }),
    components: [reset({})],
  })
  const hud = add('Guia do mirante', vec())
  function label(name: string, text: string, x: number, w: number, y = 6, active = true) {
    return add(name, vec(), hud, {
      active,
      ui: part('ui', {
        text,
        x,
        y,
        width: w,
        height: 6.5,
        size: 19,
        color: '#ffe7af',
        background: '#072a40',
        opacity: 0.9,
      }),
    })
  }
  const objective = label('Objetivo', '@alinhe', 50, 44),
    west = label('Visor oeste', '@oeste0', 13, 21),
    east = label('Visor leste', '@leste0', 87, 21),
    prompt = label('Interação', '@girar', 50, 22, 66, false),
    charge = label('Carga', '{luz}', 50, 34, 67, false)
  charge.ui!.type = 'bar'
  charge.ui!.height = 2
  function floor(name: string, position: Vec, width: number, depth: number) {
    const floor = body(name, position, [width, 1, depth], [0, -0.5, 0])
    box(floor, 'Falésia', [0, -3, 0], [width - 0.35, 5.8, depth - 0.35], stone)
    box(floor, 'Rodapé', [0, -0.42, 0], [width, 0.35, depth], teal)
    box(floor, 'Cornija', [0, -0.15, 0], [width, 0.26, depth], stone)
    plane(floor, 'Ladrilhos', vec(), width, depth, mosaic, flat)
    return floor
  }
  const dock = floor('Cais dos relógios', [0, 0, 6.5], 16, 11)
  const island = floor('Ilha do farol', [0, 0, -9.5], 11, 9)
  const bridge = body('Ponte das marés', [0, -4, -2], [3.8, 0.48, 6], [0, -0.24, 0])
  bridge.sound = part('sound', { tone: 'chime', volume: 0.65 })
  box(bridge, 'Tabuleiro', [0, -0.24, 0], [3.8, 0.48, 6], stone)
  for (const side of [-1, 1]) {
    box(bridge, 'Borda de latão', [1.77 * side, 0.02, 0], [0.15, 0.05, 6], gold)
    box(bridge, 'Linha de luz', [1.58 * side, 0.02, 0], [0.045, 0.04, 6], light)
    plane(dock, 'Caminho das estrelas', [side * 1.82, 0.012, 0], 11, 0.42, inlay, [-90, 0, 90])
    box(dock, 'Filete', [side * 1.53, 0.014, 0], [0.05, 0.02, 11], gold)
  }
  for (let i = -2; i <= 2; i++) plane(bridge, 'Estrela do caminho', [0, 0.015, i], 0.55, 0.55, mark, flat)
  const shadow = mat('Sombra de contato', '#150e1c', {
    unlit: true,
    opacity: 0.62,
    alphaMode: 'blend',
    asset: aura.asset,
  })
  const altar = body('Astrolábio', [0, 0, -10.4], [2.35, 3.35, 2.35], [0, 1.67, 0])
  altar.tag = 'astrolabio'
  altar.sound = part('sound', { tone: 'chime', volume: 0.72 })
  plane(altar, 'Sombra', [0, 0.013, 0], 4.8, 4.8, shadow, flat)
  column(altar, 'Estrado', [0, 0.16, 0], 2.55, 0.32, stone)
  column(altar, 'Pedestal', [0, 0.57, 0], 1.26, 0.64, teal)
  column(altar, 'Filete inferior', [0, 0.39, 0], 1.4, 0.075, gold)
  column(altar, 'Diadema', [0, 0.9, 0], 1.65, 0.16, gold)
  const rotor = add('Meridiano', [0, 2.12, 0], altar, {
    light: part('light', { color: '#ffc463', power: 3, range: 6 }),
  })
  ring(rotor, 'Eclíptica', vec(), 2.55, gold)
  ring(rotor, 'Equador', vec(), 2.2, gold, [70, 0, 25])
  ring(rotor, 'Órbita', vec(), 1.85, light, [0, 62, 0])
  shape(rotor, 'Sol', 'sphere', vec(), [0.88, 0.88, 0.88], light)
  plane(altar, 'Clarão', [0, 2.12, 0.1], 3, 3, aura)
  const sunrise = add('Aurora', [0, 2.12, 0], altar, {
    active: false,
    particles: part('particles', {
      count: 130,
      velocity: [0, 1.45, 0],
      size: 0.09,
      spread: 2,
      lifetime: 2.6,
      color: '#fff6c5',
      end: '#ff9b22',
    }),
  })
  column(sunrise, 'Raio de luz', [0, 5, 0], 0.18, 10, light)
  function instrument(side: number) {
    const left = side < 0
    const panel = body(
      left ? 'Relógio oeste' : 'Relógio leste',
      [side * 4.2, 0, 3.3],
      [2.16, 2.72, 1.22],
      [0, 1.36, 0],
    )
    panel.tag = 'relogio'
    panel.sound = part('sound', { tone: 'tap', volume: 0.7 })
    panel.components = [turn({ astrolabio: altar.id, oeste: left })]
    plane(panel, 'Sombra', [0, 0.014, 0], 4, 3.7, shadow, flat)
    column(panel, 'Base', [0, 0.14, 0], 2, 0.28, stone)
    column(panel, 'Plinto', [0, 0.38, 0], 1.48, 0.27, teal)
    column(panel, 'Aro', [0, 0.53, 0], 1.6, 0.12, gold)
    shape(panel, 'Caixa', 'cylinder', [0, 1.6, 0], [2.06, 0.54, 2.06], teal, [90, 0, 0])
    ring(panel, 'Moldura', [0, 1.6, 0.26], 2.24, gold)
    shape(panel, 'Relógio', 'circle', [0, 1.6, 0.291], [1.97, 1.97, 1], face, vec(), false)
    plane(panel, 'Alvo', [side * 0.702, 1.6, 0.325], 0.46, 0.46, mark)
    ring(panel, 'Moldura traseira', [0, 1.6, -0.265], 2.18, gold)
    plane(panel, 'Insígnia da casa', [0, 1.6, -0.294], 1.53, 1.53, mark, [0, 180, 0])
    const hand = add(left ? 'Agulha oeste' : 'Agulha leste', [0, 1.6, 0.39], panel)
    box(hand, 'Haste', [0, -0.27, 0], [0.074, 0.58, 0.05], light)
    shape(hand, 'Seta', 'cone', [0, -0.5, 0], [0.2, 0.25, 0.09], light, [0, 0, 180])
    shape(hand, 'Pivô', 'sphere', vec(), [0.26, 0.26, 0.19], gold)
    return hand
  }
  const left = instrument(-1),
    right = instrument(1)
  altar.components = [
    engine({
      ponteiroOeste: left.id,
      ponteiroLeste: right.id,
      ponte: bridge.id,
      meridiano: rotor.id,
      aurora: sunrise.id,
      objetivo: objective.id,
      painelOeste: west.id,
      painelLeste: east.id,
      aviso: prompt.id,
      carga: charge.id,
    }),
  ]
  // Pórtico com aduelas radiais. A passagem livre mede 4 m.
  const pavilion = add('Pavilhão solar', [0, 0, -9.65])
  for (const side of [-1, 1]) {
    for (const back of [-1, 1]) {
      const shaft = body(
        'Coluna do templo',
        [side * 2.55, 0, -9.65 + back * 2.55],
        [0.94, 5.5, 0.94],
        [0, 2.75, 0],
      )
      plane(shaft, 'Sombra', [0, 0.014, 0], 2.65, 2.65, shadow, flat)
      column(shaft, 'Fuste', [0, 2.5, 0], 0.68, 4.75, stone)
      for (const sign of [-1, 1]) {
        box(shaft, 'Ábaco', [0, 2.57 + sign * 2.37, 0], [1.09, 0.38, 1.09], stone)
        column(shaft, 'Capitel', [0, 2.57 + sign * 2, 0], 0.97, 0.38, teal)
        column(shaft, 'Douramento', [0, 2.57 + sign * 1.76, 0], 0.85, 0.15, gold)
      }
    }
    const flowerbed = body('Jardim de primavera', [side * 6.95, 0, 6.4], [1.85, 0.8, 8.2], [0, 0.4, 0])
    box(flowerbed, 'Jardineira', [0, 0.32, 0], [1.85, 0.64, 8.2], stone)
    box(flowerbed, 'Borda esmaltada', [0, 0.6, 0], [1.94, 0.18, 8.3], teal)
    box(flowerbed, 'Murta', [0, 0.78, 0], [1.74, 0.34, 8.05], leaf)
    for (let i = 0; i < 10; i++) {
      const cluster = shape(
        flowerbed,
        'Buganvília',
        'sphere',
        [-side * (0.38 + Math.cos(i) * 0.23), 1.05 + 0.12 * Math.sin(i), i * 0.81 - 3.68],
        [0.95, 0.63, 1.14],
        i % 3 === 1 ? leaf : rose,
      )
      cluster.rotation = [0, 0, i * 45]
    }
    for (const [x, z, h] of [
      [6.94, 3.2, 5.8],
      [7.18, 5.45, 4.3],
      [6.96, 9.5, 5],
      [4.55, -7.7, 4.9],
      [4.17, -11, 6.4],
    ]) {
      const tree = body('Cipreste', [side * x, 0, z], [0.94, h, 0.94], [0, h / 2, 0])
      column(tree, 'Vaso', [0, 0.36, 0], 1.16, 0.72, clay)
      shape(tree, 'Copa', 'sphere', [0, h * 0.51 + 0.41, 0], [1.25, h, 1.25], leaf)
    }
    for (const [base, x, z] of [
      [dock, 3.6, -5.19],
      [island, 3.7, 4.2],
    ] as const) {
      const ledge = add('Balaustrada', [x * side, 0, z], base)
      box(ledge, 'Parapeito', [0, 0.29, 0], [3, 0.58, 0.54], stone)
      box(ledge, 'Corrimão', [0, 0.63, 0], [3, 0.14, 0.61], teal)
      const block = body('Mureta', [x * side, 0.35, base.position[2] + z], [3, 0.7, 0.6])
      column(block, 'Pilarete', [-1.45 * side, 0.25, 0], 0.61, 1.2, stone)
      column(block, 'Lanterna', [-1.45 * side, 0.88, 0], 0.42, 0.25, gold)
      shape(block, 'Vidro', 'sphere', [-1.45 * side, 1.2, 0], [0.48, 0.48, 0.48], light)
    }
  }
  for (const yaw of [0, 90, 180, 270]) {
    const arch = add('Arco de pedra', vec(), pavilion, { rotation: [0, yaw, 0] })
    for (let i = -5; i <= 5; i++) {
      const a = (i * Math.PI) / 11
      box(
        arch,
        'Aduela',
        [2.53 * Math.sin(a), 2.84 + 2.27 * Math.cos(a), 2.55],
        [0.87, i === 0 ? 0.91 : 0.69, i === 0 ? 0.94 : 0.69],
        i === 0 ? gold : stone,
        [0, 0, i === 0 ? 0 : (-i * 180) / 11],
      )
    }
    box(arch, 'Viga dourada', [0, 5.7, 2.55], [6.28, 0.1, 1.13], gold)
    for (const side of [-1, 1]) {
      box(arch, 'Cunhal', [side * 2.52, 5.22, 2.55], [1.15, 0.88, 1.15], teal)
      plane(arch, 'Rosa dos ventos', [side * 2.52, 5.22, 3.14], 0.65, 0.65, mark)
    }
    box(arch, 'Arquitrave', [0, 5.34, 2.55], [6.18, 0.63, 0.96], stone)
    plane(arch, 'Friso', [0, 5.35, 3.04], 6.17, 0.43, inlay)
  }
  column(pavilion, 'Tambor', [0, 5.87, 0], 6.59, 0.62, teal)
  column(pavilion, 'Cornija dourada', [0, 6.2, 0], 6.75, 0.19, gold)
  shape(pavilion, 'Cúpula', 'sphere', [0, 6.04, 0], [6.25, 4.68, 6.25], roof)
  column(pavilion, 'Lanternim', [0, 8.49, 0], 0.65, 0.44, gold)
  ring(pavilion, 'Emblema do sol', [0, 9.14, 0], 1.24, gold)
  shape(pavilion, 'Pérola', 'sphere', [0, 9.14, 0], [0.59, 0.59, 0.59], light)
  // Contrapeso sob a abóbada, alinhado à esfera armilar.
  column(pavilion, 'Coroa suspensa', [0, 3.83, 0], 2.16, 0.22, gold)
  column(pavilion, 'Lente', [0, 3.69, 0], 1.32, 0.13, light)
  const coast = add('Arquipélago', vec())
  plane(coast, 'Oceano', [0, -3.25, 0], 188, 188, water, flat)
  const cliff = mat('Rocha costeira', '#56868f')
  for (const [x, z, k] of [
    [-19, -29, 1.1],
    [27, -41, 1.45],
    [-24, 22, 1.24],
    [23, 15, 0.85],
    [2, 40, 1.72],
  ]) {
    const village = add('Ilha dos pescadores', [x, -3.24, z], coast, { scale: [k, k, k] })
    shape(village, 'Ilhota', 'sphere', vec(), [18, 7, 10], cliff, vec(), false)
    for (let i = -2; i <= 2; i++) {
      const h = 2.9 + Math.sin(i * 2 + z * 0.5)
      box(village, 'Casa', [i * 2.1, h * 0.5 + 2.4, Math.cos(i) * 2], [2.12, h, 2.53], house)
      shape(
        village,
        'Telhado',
        'cone',
        [i * 2.1, h + 2.97, Math.cos(i) * 2],
        [3.25, 1.35, 3.3],
        clay,
        [0, 45, 0],
        false,
      )
    }
  }
  const boat = add('Veleiro', [-9, -3, -11], coast, {
    animator: part('animator', {
      duration: 10,
      pingpong: true,
      keys: [
        { track: 'x', time: 0, value: -9, ease: 'smooth' },
        { track: 'x', time: 10, value: -15, ease: 'smooth' },
      ],
    }),
  })
  shape(boat, 'Casco', 'sphere', vec(), [4, 1.18, 1.65], clay)
  column(boat, 'Mastro', [0, 1.64, 0], 0.09, 3.91, teal)
  shape(boat, 'Vela', 'cone', [0.3, 2.16, 0], [2.77, 3, 0.33], stone, [0, 0, 10])
  plane(coast, 'Brilho do sol', [-15, 11, -32], 25, 25, aura)
  shape(coast, 'Sol do meio-dia', 'circle', [-15, 11, -32], [5.2, 5.2, 1], light, vec(), false)

  return p
}
