// SPDX-License-Identifier: MIT
// node scripts/skybox-example.mjs --cover
// Omita --cover para gerar sem abrir um navegador em segundo plano.
// Um estudo portátil de luz direcional. Cada modelo e o C# ficam no próprio arquivo.
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import { build } from 'esbuild'
import { Color, Triangle, Vector3 } from 'three'
import assert from 'node:assert/strict'

const out = 'build/skybox-demo/'
mkdirSync(out, { recursive: true })
await build({
  entryPoints: ['engine/model.ts'],
  outfile: out + 'model.mjs',
  bundle: true,
  format: 'esm',
  platform: 'node',
})
const { project, part, entity, object, validate, problems } = await import('../build/skybox-demo/model.mjs')
const title = 'Farol da Enseada'
const demo = project(title, '3D', 'space')
demo.template = 'skybox'
const s = demo.scenes[0]
const [camera, sun] = s.entities
camera.position = [0, 4.75, 13]
camera.camera.offset = [...camera.position]
camera.camera.fov = 54
camera.rotation = [-5, 0, 0]
camera.tag = 'MainCamera'
sun.name = 'Sol'
sun.position = [-3.4, 5.65, -1]
sun.rotation = [-9.992, -154.92, 0]
Object.assign(sun.light, { color: '#ffd8b3', power: 4.42 })
sun.components = [{ id: 'relogio', script: 'ciclo', enabled: true, values: {} }]
demo.scripts = [
  { id: 'ciclo', name: 'CicloSolar.cs', code: readFileSync('art/components/CicloSolar.cs', 'utf8') },
]
Object.assign(s, {
  name: 'Ponta da Brisa',
  sun: sun.id,
  sunSize: 4.6,
  skyClouds: 0.3,
  skyHaze: 0.25,
  skyExposure: -0.36,
  ambient: '#e3f5ff',
  ambientGround: '#e6d4e3',
  background: '#badef2',
  power: 2.35,
  fog: 0.011,
  fogColor: '#badef2',
  editorView: {
    position: [...camera.position],
    rotation: [...camera.rotation],
    camera: structuredClone(camera.camera),
    fitAspect: 16 / 9,
  },
})

let seed = 18709
const rand = (a = 0, b = 1) => {
  seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0
  return a + ((b - a) * seed) / 4294967296
}
const pick = (items) => items[Math.floor(rand(0, items.length))]
const tau = 2 * Math.PI
const xyz = (x, y, z) => [x, y, z].map((v) => +v.toFixed(4))
const add = (e) => {
  s.entities.push(e)
  return e
}
const group = (name, position = [0, 0, 0], parent) =>
  add(entity(name, { position, parent: parent?.id || '' }))
const solid = (parent, name, shape, position, scale, color, rotation = [0, 0, 0], fields = {}) =>
  add(
    object(name, shape, position, scale, color, {
      parent: parent.id,
      rotation,
      mesh: part('mesh', { shape, color, ...fields }),
    }),
  )
const box = (p, n, at, size, color, rotation, extra) => solid(p, n, 'box', at, size, color, rotation, extra)
const paint = (hex) => new Color(hex).toArray()

// Triângulos independentes guardam as arestas planas. Normais geométricas
// explícitas também permitem que o material receba sombras em WebGL 2.
class Facets {
  pos = []
  rgb = []
  tri(a, b, c, color, mul = 1) {
    this.pos.push(...a, ...b, ...c)
    const rgb = (typeof color === 'string' ? paint(color) : color).map((x) => Math.min(1, x * mul))
    this.rgb.push(...rgb, ...rgb, ...rgb)
  }
  quad(a, b, c, d, color, variation = 0) {
    this.tri(a, b, c, color, rand(1 - variation, 1 + variation))
    this.tri(a, c, d, color, rand(1 - variation, 1 + variation))
  }
  belt(ring, top, color, variation = 0) {
    for (let i = 0; i < ring.length; i++) {
      const j = (i + 1) % ring.length
      this.quad(ring[i], top[i], top[j], ring[j], color, variation)
    }
  }
  cap(ring, center, color, variation = 0) {
    for (let i = 0; i < ring.length; i++)
      this.tri(ring[i], center, ring[(i + 1) % ring.length], color, rand(1 - variation, 1 + variation))
  }
  asset(key, name, roughness = 0.91, metal = 0) {
    const position = Buffer.from(new Float32Array(this.pos).buffer)
    const colors = Buffer.from(new Float32Array(this.rgb).buffer)
    const count = this.pos.length / 3
    const min = [Infinity, Infinity, Infinity],
      max = [-Infinity, -Infinity, -Infinity]
    for (let i = 0; i < this.pos.length; i++) {
      const v = Math.fround(this.pos[i])
      min[i % 3] = Math.min(min[i % 3], v)
      max[i % 3] = Math.max(max[i % 3], v)
    }
    const normals = new Float32Array(this.pos.length)
    const tri = new Triangle()
    const n = new Vector3()
    for (let i = 0; i < this.pos.length; i += 9) {
      tri.a.fromArray(this.pos, i)
      tri.b.fromArray(this.pos, i + 3)
      tri.c.fromArray(this.pos, i + 6)
      tri.getNormal(n)
      if (!n.lengthSq()) n.set(0, 1, 0)
      for (const k of [0, 3, 6]) n.toArray(normals, i + k)
    }
    const bin = Buffer.concat([position, colors, Buffer.from(normals.buffer)])
    const json = JSON.stringify({
      asset: { version: '2.0', generator: 'Somnium' },
      scene: 0,
      scenes: [{ nodes: [0] }],
      nodes: [{ mesh: 0, name }],
      meshes: [{ primitives: [{ attributes: { POSITION: 0, COLOR_0: 1, NORMAL: 2 }, material: 0 }] }],
      materials: [
        {
          name,
          doubleSided: true,
          pbrMetallicRoughness: { metallicFactor: metal, roughnessFactor: roughness },
        },
      ],
      buffers: [{ byteLength: bin.length }],
      bufferViews: [
        { buffer: 0, byteLength: position.length, target: 34962 },
        { buffer: 0, byteOffset: position.length, byteLength: colors.length, target: 34962 },
        {
          buffer: 0,
          byteOffset: position.length + colors.length,
          byteLength: normals.byteLength,
          target: 34962,
        },
      ],
      accessors: [
        { bufferView: 0, type: 'VEC3', componentType: 5126, count, min, max },
        { bufferView: 1, type: 'VEC3', componentType: 5126, count },
        { bufferView: 2, type: 'VEC3', componentType: 5126, count },
      ],
    })
    const text = Buffer.from(json + ' '.repeat((4 - (Buffer.byteLength(json) % 4)) % 4))
    const header = Buffer.from(
      new Uint32Array([0x46546c67, 2, 28 + text.length + bin.length, text.length, 0x4e4f534a]).buffer,
    )
    const data = Buffer.concat([
      header,
      text,
      Buffer.from(new Uint32Array([bin.length, 0x004e4942]).buffer),
      bin,
    ])
    demo.assets.push({
      id: key,
      name: name + '.glb',
      kind: 'model',
      data: 'data:model/gltf-binary;base64,' + data.toString('base64'),
    })
    return key
  }
}
const model = (p, key, name, pos = [0, 0, 0], scale = [1, 1, 1], yaw = 0, cast = true) =>
  solid(p, name, 'model', pos, scale, '#ffffff', [0, yaw, 0], { asset: key, cast })
const ring = (x, y, z, rx, rz, n = 12) =>
  Array.from({ length: n }, (_, i) => [x + rx * Math.cos((i * tau) / n), y, z + rz * Math.sin((i * tau) / n)])

const ivory = '#fff4d6',
  crimson = '#f14e37',
  garnet = '#ba3529',
  dark = '#152942',
  navy = '#264862',
  brass = '#efae47'
const white = '#fffdf2',
  bark = '#925f3b',
  slate = '#53697a'
const lantern = '#ffd866'
const glow = { emission: '#ffb330', emissionIntensity: 2.8, cast: false }
const head = group('Farol de Ponta da Brisa', [5.15, 1.74, -2.8])
function drum(p, n, y, d, h, c, extra = {}) {
  return solid(p, n, 'cylinder', [0, y, 0], [d, h, d], c, undefined, extra)
}
drum(head, 'Embasamento', 0.18, 3.05, 0.42, slate)
drum(head, 'Soleira', 0.43, 2.8, 0.17, ivory)
const tower = new Facets()
const levels = [
  [0.5, 1.22],
  [2.08, 1.065],
  [3.11, 0.97],
  [4.21, 0.88],
  [5.18, 0.79],
]
for (let i = 1; i < levels.length; i++) {
  const [a, ra] = levels[i - 1],
    [b, rb] = levels[i]
  tower.belt(ring(0, a, 0, ra, ra, 18), ring(0, b, 0, rb, rb, 18), i % 2 ? ivory : crimson)
}
model(head, tower.asset('torre', 'Torre listrada'), 'Torre listrada')
drum(head, 'Cornija', 5.16, 1.94, 0.18, ivory)
drum(head, 'Passadiço', 5.32, 2.62, 0.2, dark)
drum(head, 'Guarnição', 5.46, 1.72, 0.14, crimson)
drum(head, 'Lanterna', 6.02, 1.28, 1.05, lantern, glow)
drum(head, 'Cobertura', 6.61, 1.94, 0.16, dark)
solid(head, 'Cúpula', 'cone', [0, 7.08, 0], [1.86, 0.83, 1.86], crimson)
drum(head, 'Para-raios', 7.62, 0.072, 0.55, brass)
solid(head, 'Remate', 'sphere', [0, 7.57, 0], [0.24, 0.24, 0.24], brass)
solid(head, 'Corrimão', 'torus', [0, 5.98, 0], [2.42, 2.42, 0.64], dark, [90, 0, 0])
for (let i = 0; i < 10; i++) {
  const a = (i * tau) / 10,
    v = (r, y) => xyz(r * Math.sin(a), y, r * Math.cos(a))
  box(head, 'Balaústre ' + (i + 1), v(1.16, 5.7), [0.042, 0.59, 0.042], navy)
  if (i % 2 === 0 || i === 5) box(head, 'Montante ' + (i + 1), v(0.68, 6.0), [0.071, 1.14, 0.071], dark)
}
box(head, 'Portal', [0, 1.18, 1.14], [0.73, 1.38, 0.23], white)
box(head, 'Porta', [0, 1.15, 1.22], [0.56, 1.33, 0.1], dark)
box(head, 'Maçaneta', [0.18, 1.1, 1.29], [0.067, 0.067, 0.061], brass)
for (let i = 0; i < 3; i++)
  box(head, 'Degrau ' + (i + 1), [0, 0.41 - 0.152 * i, 1.53 + 0.3 * i], [0.96, 0.18, 0.37], ivory)
for (const [j, y, r] of [
  [1, 2.63, 1.01],
  [2, 3.67, 0.93],
  [3, 4.69, 0.83],
]) {
  const a = (-30 * Math.PI) / 180
  box(head, 'Vigia ' + j, xyz(r * Math.sin(a), y, r * Math.cos(a)), [0.23, 0.47, 0.13], dark, [0, -30, 0])
  box(
    head,
    'Vidro ' + j,
    xyz((r + 0.07) * Math.sin(a), y, (r + 0.07) * Math.cos(a)),
    [0.13, 0.37, 0.025],
    lantern,
    [0, -30, 0],
    { ...glow, emissionIntensity: 0.55 },
  )
}
add(
  entity('Luz do farol', {
    parent: head.id,
    position: [-0.44, 6.05, 1.07],
    light: part('light', { type: 'point', color: '#ff9a29', power: 12, range: 4.3 }),
  }),
)

const land = group('Falésia da enseada')
const coast = (z) => 1.08 - 0.31 * z + 0.7 * Math.sin(z * 0.69) + Math.max(-z - 4, 0) ** 2 * 0.078
const pathX = (z) => 5.07 - z * 0.19 - 0.056 * z * z
const floor = 1.74
const cliff = new Facets()
const green = '#90c75d'
const lip = []
for (let i = 0; i <= 42; i++) {
  const z = 13 - i * 0.625
  lip.push([coast(z) + rand(-0.12, 0.12), floor, z])
}
const border = [...lip, [22, floor, -13.25], [22, floor, 13]]
const shift = (h, x) => border.map(([a, y, z]) => [a + x + rand(-0.14, 0.14), h + rand(-0.08, 0.08), z])
const rim = shift(1.48, -0.13)
const face = shift(0.65, -0.23)
cliff.belt(rim, border, '#739749', 0.18)
cliff.belt(face, rim, '#8c796e', 0.27)
cliff.belt(shift(-0.61, -0.87), face, '#475674', 0.2)
for (let i = 1; i < lip.length; i++) {
  const p = lip[i - 1],
    q = lip[i]
  const row = ([x, y, z]) => {
    const center = Math.max(pathX(z), x + 1.82)
    return [
      x,
      (x + center - 0.94) / 2,
      center - 0.94,
      center + 0.94,
      Math.max(12, center + 1.5),
      Math.max(16, center + 3),
      22,
    ].map((v) => [v, y, z])
  }
  const a = row(p),
    b = row(q)
  for (let j = 0; j < a.length - 1; j++) {
    const c = j === 2 && p[2] >= -0.62 && p[2] < 9.5 ? '#f3c784' : j === 0 ? '#9bcb5f' : green
    cliff.quad(a[j], a[j + 1], b[j + 1], b[j], c, 0.08)
  }
}
model(land, cliff.asset('costao', 'Costão e trilha'), 'Costão e trilha')
const stones = new Facets()
const palette = ['#3f566d', '#667487', '#566173', '#806d6a', '#7b8589']
function stone(g, x, y, z, w, h, d, tone) {
  const n = 7,
    base = ring(x, y - 0.23 * h, z, w, d, n)
  const top = ring(x - 0.14 * w, y + 0.83 * h, z + 0.21 * d, 0.61 * w, 0.64 * d, n).map(([a, b, c]) => [
    a + rand(-0.19, 0.19) * w,
    b + rand(-0.17, 0.16) * h,
    c + rand(-0.1, 0.1) * d,
  ])
  g.belt(base, top, tone, 0.21)
  g.cap(top, [x, y + h, z], tone, 0.23)
}
for (let i = 0; i < 65; i++) {
  const z = rand(-10, 9),
    r = rand(0.18, 0.91)
  stone(
    stones,
    coast(z) - rand(0.2, 2.5),
    -0.08,
    z,
    r,
    r * rand(0.6, 1.65),
    r * rand(0.7, 1.32),
    pick(palette),
  )
}
for (let i = 0; i < 50; i++) {
  const z = rand(-5, 9),
    x = coast(z) + rand(0.2, 2.3)
  if (Math.abs(x - pathX(z)) < 1.05) continue
  const r = rand(0.07, 0.31)
  stone(stones, x, floor, z, r, r * 0.8, r * 0.9, pick(palette))
}
model(land, stones.asset('pedras', 'Blocos de granito'), 'Blocos de granito')
const fence = group('Cerca de madeira', [0, floor, 0], land)
let prev
for (let i = 0; i < 10; i++) {
  const z = 7.8 - i * 1.32,
    x = coast(z) + 0.53
  box(fence, 'Mourão ' + (i + 1), xyz(x, 0.39, z), [0.148, 0.91, 0.148], bark, [
    0,
    rand(-10, 10),
    rand(-3, 3),
  ])
  box(fence, 'Topo ' + (i + 1), xyz(x, 0.86, z), [0.164, 0.054, 0.164], ivory)
  if (prev) {
    const dx = prev[0] - x,
      dz = prev[1] - z
    for (const y of [0.28, 0.64])
      box(
        fence,
        'Travessa ' + i,
        xyz(x + dx * 0.5, y, z + dz * 0.5),
        [0.073, 0.12, Math.hypot(dx, dz)],
        '#c38d58',
        [0, (Math.atan2(dx, dz) * 360) / tau, 0],
      )
  }
  prev = [x, z]
}

// O script liga as balizas ao cair da noite. O suporte continua visível de dia.
const lights = group('Balizas noturnas')
lights.active = false
sun.components[0].values.balizas = lights.id
for (const [i, z] of [6.1, 3.5, 0.94, -0.72].entries()) {
  const x = pathX(z) + (i % 2 === 0 ? 1.11 : -1.11)
  const base = group('Baliza ' + (i + 1), xyz(x, floor, z), land)
  drum(base, 'Base', 0.12, 0.2, 0.24, slate)
  drum(base, 'Poste', 0.41, 0.114, 0.46, navy)
  drum(base, 'Vidro', 0.71, 0.14, 0.2, ivory)
  drum(base, 'Tampa', 0.84, 0.22, 0.072, dark)
  solid(
    lights,
    'Lâmpada ' + (i + 1),
    'cylinder',
    xyz(x, floor + 0.71, z),
    [0.148, 0.216, 0.148],
    ivory,
    undefined,
    glow,
  )
  add(
    entity('Luz da trilha ' + (i + 1), {
      parent: lights.id,
      position: xyz(x, floor + 0.69, z),
      light: part('light', { type: 'point', color: '#ffad4a', power: 2.55, range: 2.4 }),
    }),
  )
}
add(
  entity('Luz de entrada', {
    parent: lights.id,
    position: [5.1, floor + 1.7, -1.15],
    light: part('light', { type: 'point', color: '#ffab55', power: 3, range: 3.15 }),
  }),
)
const meadow = new Facets()
for (let i = 0; i < 540; i++) {
  const z = rand(-6, 9.5),
    x = rand(coast(z) + 0.14, 9)
  if (z > -0.4 && Math.abs(x - pathX(z)) < 0.87) continue
  const h = rand(0.12, 0.4),
    f = floor - 0.017
  for (let j = 0; j < 4; j++) {
    const a = rand(0, tau),
      dx = 0.075 * Math.cos(a),
      dz = 0.075 * Math.sin(a)
    const u = x + rand(-0.12, 0.12),
      v = z + rand(-0.12, 0.12)
    meadow.tri(
      [u - dx, f, v - dz],
      [u + dx, f, v + dz],
      [u + 0.08, f + h * rand(0.48, 1.2), v],
      pick(['#76b555', '#4d914c', '#c2db63', '#649e50']),
    )
  }
  if (rand() > 0.77) {
    const r = rand(0.038, 0.086)
    const edge = ring(x, f + h * 0.87, z, r, r, 5)
    const color = pick([ivory, '#ffb529', '#ffbb30', '#ff784b'])
    meadow.cap(edge, [x, f + h * 0.87 + r, z], color)
    meadow.cap([...edge].reverse(), [x, f + h * 0.87 - r * 0.89, z], color)
  }
}
for (let i = 0; i < 70; i++) {
  const z = rand(-0.4, 8.6),
    x = pathX(z) + rand(-0.87, 0.87)
  const r = rand(0.026, 0.153)
  stone(meadow, x, floor, z, r, r * 0.16, r * 0.63, pick(['#e1ab6d', '#f0deaf', '#c9985d']))
}
model(land, meadow.asset('capim', 'Capim e flores'), 'Capim e flores')
const tree = new Facets()
tree.belt(ring(0, 0, 0, 0.042, 0.042, 7), ring(0, 0.46, 0, 0.032, 0.032, 7), bark)
for (let i = 0; i < 3; i++) {
  const bottom = 0.17 + 0.18 * i,
    radius = 0.225 - 0.041 * i
  const edge = ring(0, bottom, 0, radius, radius, 8).map(([x, y, z]) => [x, y + rand(-0.038, 0.045), z])
  tree.cap(edge, [0.023 * i, bottom + 0.48, 0], ['#154e56', '#20726a', '#3b966f'][i], 0.19)
  tree.cap([...edge].reverse(), [0, bottom + 0.03, 0], '#154e56')
}
tree.asset('pinheiro', 'Pinheiro marítimo')
const woods = group('Pinhal', [0, floor, 0], land)
for (const [i, [x, z, h]] of [
  [3, -5.35, 2.7],
  [2.5, -4.8, 1.9],
  [3.9, -5.9, 2.2],
  [9.6, -3, 3],
  [10, -3.1, 3.1],
  [9.6, -0.4, 5.2],
  [8.5, 0.2, 2.65],
  [9.7, 1, 4.5],
  [7.8, 2, 3.35],
  [7.1, 2.6, 2.7],
  [7.5, 4.5, 4.3],
  [6.15, 3.9, 1.7],
  [5.31, 6, 2.55],
  [4.55, 6.8, 1.55],
  [4.6, 7.2, 1.03],
].entries())
  model(woods, 'pinheiro', 'Pinheiro ' + (i + 1), [x, 0, z], [h, h, h], rand(-40, 40))

const house = group('Casa do faroleiro', [7.85, floor, -4.1])
box(house, 'Paredes', [0, 0.84, 0], [2.81, 1.68, 2.5], ivory)
box(house, 'Fundação', [0, 0.17, 0], [2.91, 0.34, 2.58], slate)
const roof = new Facets()
for (const side of [-1, 1]) {
  const a = [-1.4, 1.68, side * 1.25],
    b = [1.4, 1.68, side * 1.25],
    c = [0, 2.61, side * 1.25]
  roof.tri(a, b, c, ivory)
  box(house, 'Telhado', [side * 0.79, 2.1, 0], [2, 0.16, 2.96], garnet, [0, 0, -side * 34])
  box(house, 'Janela ' + side, [side * 0.71, 0.99, 1.26], [0.74, 0.87, 0.09], dark)
  box(house, 'Vidraça ' + side, [side * 0.71, 0.99, 1.32], [0.56, 0.69, 0.05], '#ffda8c', undefined, {
    ...glow,
    emissionIntensity: 0.51,
  })
  box(house, 'Caixilho ' + side, [side * 0.71, 0.99, 1.36], [0.058, 0.71, 0.05], dark)
}
model(house, roof.asset('empena', 'Empena'), 'Empena')
box(house, 'Chaminé', [0.76, 2.47, -0.46], [0.42, 1.22, 0.46], ivory)
box(house, 'Tampa da chaminé', [0.76, 3.1, -0.46], [0.5, 0.13, 0.56], crimson)

const harbor = group('Mar e ilhas')
const sea = new Facets()
let previous
for (let i = 0; i <= 54; i++) {
  const z = 9 - 0.27 * i - 0.0051 * i * i - Math.max(0, i - 40) ** 2 * 0.72
  const w = Math.max(15, (14 - z) * 1.15)
  const row = Array.from({ length: 35 }, (_, j) => [
    (w * (j - 17 + rand(-0.33, 0.33))) / 17,
    rand(-0.033, 0.033),
    z + rand(-0.1, 0.1),
  ])
  if (previous) {
    const edge = new Color('#24c9c3').lerp(new Color('#1679ad'), Math.min(1, (9 - z) / 24))
    for (let j = 0; j < row.length - 1; j++) {
      const color = edge.clone().lerp(new Color('#1398b9'), rand(0, 0.24)).toArray()
      sea.quad(previous[j], previous[j + 1], row[j + 1], row[j], color, 0.065)
    }
  }
  previous = row
}
model(
  harbor,
  sea.asset('agua', 'Águas da enseada', 0.17, 0.0),
  'Águas da enseada',
  undefined,
  undefined,
  0,
  false,
)
const foam = new Facets()
for (let i = 0; i < 480; i++) {
  const z = rand(-23, 6),
    x = rand(-1, 1) * (13 - z),
    w = rand(0.13, 1.24),
    d = rand(0.02, 0.095)
  const color = pick(['#61cdd4', '#8ddce3', '#ecfff6', '#a5eae8', '#56c6d3'])
  foam.quad(
    [x - w / 2, 0.036, z],
    [x + w / 2, 0.036, z],
    [x + w * 0.25, 0.038, z - d],
    [x - w * 0.67, 0.038, z - d],
    color,
  )
}
for (let i = 0; i < 100; i++) {
  const z = rand(-8, 6),
    x = coast(z) - rand(0.3, 3.2),
    w = rand(0.17, 0.68)
  foam.cap(ring(x, 0.024, z, w, w * 0.38, 7), [x, 0.036, z], '#c1efea')
}
model(harbor, foam.asset('espuma', 'Espuma das ondas'), 'Espuma das ondas', undefined, undefined, 0, false)

const mountains = new Facets()
for (const [x, z, r, h] of [
  [-47, -46, 21, 4.9],
  [-36, -51, 16, 8.4],
  [-28, -48, 11, 6],
  [-23, -52, 11, 4.2],
  [9, -55, 12, 3.8],
  [15, -56, 9, 5.2],
  [21, -53, 11, 7],
  [35, -51, 16, 5.6],
  [46, -52, 16, 9],
]) {
  const edge = ring(x, -0.4, z, r, r * 0.46, 13)
  const walls = ring(x, h * 0.44, z, r * 0.65, r * 0.35, 13).map(([a, b, c]) => [
    a,
    b + rand(-0.28, 0.3) * h,
    c,
  ])
  mountains.belt(edge, walls, '#39718b', 0.13)
  mountains.cap(walls, [x + r * rand(-0.25, 0.33), h, z], '#598ca0', 0.13)
}
model(harbor, mountains.asset('serra', 'Serra Azul'), 'Serra Azul', undefined, undefined, 0, false)
const islands = new Facets()
for (const [x, z, r, h] of [
  [-21, -13, 4.3, 3],
  [-18, -12, 4.8, 2.2],
  [-14, -11.3, 2.7, 1.4],
  [-12, -11, 1.3, 0.83],
  [-10, -11, 1, 0.61],
  [2, -25, 5, 2.25],
  [5, -25, 4.5, 2.9],
  [9, -25, 4.9, 2.1],
  [-2, -24, 2, 0.57],
  [-3.4, -22, 0.84, 0.39],
  [-5, -23, 0.62, 0.21],
]) {
  const edge = ring(x, -0.4, z, r, r * 0.57, 9)
  const walls = ring(x, h * 0.76, z, r * 0.7, r * 0.42, 9).map(([a, b, c]) => [
    a,
    b + rand(-0.18, 0.19) * h,
    c,
  ])
  islands.belt(edge, walls, '#455c72', 0.16)
  islands.cap(walls, [x + r * 0.14, h, z], '#77ad69', 0.19)
  if (h > 1.2)
    for (let i = 0; i < 4; i++) {
      const tx = x + r * rand(-0.55, 0.55),
        ty = h * 0.77,
        tz = z + rand(-0.12, 0.45),
        th = rand(0.84, 2.81)
      islands.cap(ring(tx, ty, tz, th * 0.23, th * 0.23, 7), [tx, ty + th, tz], '#205561', 0.14)
    }
}
model(
  harbor,
  islands.asset('ilhotas', 'Ilhotas do norte'),
  'Ilhotas do norte',
  undefined,
  undefined,
  0,
  false,
)
const boat = new Facets()
boat.belt(ring(0, 0.01, 0, 0.82, 0.18, 8), ring(0, 0.31, 0, 1.24, 0.37, 8), crimson, 0.1)
boat.cap(ring(0, 0.31, 0, 1.24, 0.37, 8), [0, 0.32, 0], ivory)
boat.belt(ring(0, 0.28, 0, 0.031, 0.031, 6), ring(0, 3.18, 0, 0.024, 0.024, 6), bark)
boat.tri([0.067, 0.54, 0], [1.08, 0.46, 0], [0.067, 2.72, 0], ivory)
boat.tri([-1.07, 0.58, 0], [-0.067, 0.58, 0], [-0.067, 3.02, 0], white)
boat.tri([-0.5, 3.08, 0], [0, 3, 0], [0, 3.19, 0], crimson)
boat.asset('veleiro', 'Veleiro')
model(harbor, 'veleiro', 'Veleiro vermelho', [-4.82, 0, -2.7], [1, 1, 1], -17)
model(harbor, 'veleiro', 'Veleiro ao longe', [-2.76, 0, -16.8], [0.78, 0.78, 0.78], 27)
const gull = new Facets()
for (const side of [-1, 1]) {
  const tip = [side * 0.64, 0.11, 0],
    elbow = [side * 0.31, 0.23, 0.03]
  gull.tri([0, 0, 0], [0, 0.088, 0], elbow, navy)
  gull.tri([0, 0, 0], elbow, [side * 0.31, 0.17, 0], navy)
  gull.tri(elbow, [side * 0.31, 0.17, 0], tip, navy)
}
gull.asset('gaivota', 'Gaivota')
const flock = group('Gaivotas')
for (const [i, [x, y, z, h, a]] of [
  [-2.1, 7.18, -6, 0.94, 14],
  [-0.46, 7.74, -6, 0.69, -9],
  [-1.23, 6.58, -6, 0.55, -10],
  [-10.5, 6.1, -6, 0.62, 12],
  [-11.6, 6.5, -6, 0.4, -11],
].entries()) {
  const e = model(flock, 'gaivota', 'Gaivota ' + (i + 1), [x, y, z], [h, h, h], 0, false)
  e.rotation[2] = a
}

if (import.meta.main && process.argv.includes('--cover')) {
  // Capa do projeto no Hub a partir do mesmo Stage, sem arquivos externos.
  const { browser, watch } = await import('../tests/browser.mjs')
  const app = await browser()
  try {
    const page = await app.newPage()
    const check = watch(page)
    await page.context().setOffline(true)
    const bundle = await build({
      entryPoints: ['engine/stage.ts'],
      bundle: true,
      globalName: 'Somnium',
      write: false,
      loader: { '.hlsl': 'text' },
    })
    await page.addScriptTag({ content: bundle.outputFiles[0].text })
    demo.cover = await page.evaluate(async (project) => {
      const canvas = document.createElement('canvas')
      const stage = new Somnium.Stage(canvas, (message) => {
        throw Error(message)
      })
      try {
        stage.resize(640, 360)
        stage.sync(project.scenes[0], project)
        await Promise.all(stage.pending)
        stage.draw(0)
        return canvas.toDataURL('image/jpeg', 0.91)
      } finally {
        stage.dispose()
      }
    }, demo)
    check()
  } finally {
    await app.close()
  }
}
const doc = validate(demo)
assert.deepEqual(problems(doc), [])
export default doc
if (import.meta.main) {
  const file = out + title + '.somnium'
  writeFileSync(file, JSON.stringify(doc))
  console.log(
    file +
      ' • ' +
      s.entities.length +
      ' objetos, ' +
      doc.assets.length +
      ' modelos, ' +
      doc.scripts.length +
      ' script C#',
  )
}
