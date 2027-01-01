// SPDX-License-Identifier: MIT
// Variação jogável do Prisma que mantém a lógica e as colisões na cena principal.
import { project, scene, entity, object, id, vec, part, validate, problems } from '../engine/model'
import { prism } from './prism'
import lanterns from '../art/components/Lanternas.cs'

export function forestStudy() {
  const p = prism(project('Bosque das Lanternas', '3D', 'prism'))
  const base = p.scenes[0],
    grove = scene('Arvoredo', '3D'),
    lights = scene('Lanternas', '3D')
  base.name = 'Praça'
  base.power = 0.68
  base.background = '#19284c'
  base.sky = 'clear'
  base.fog = 0.016
  base.ambient = '#b8bcea'
  base.volumes = [
    {
      name: 'Entardecer',
      enabled: true,
      weight: 1,
      local: false,
      center: vec(),
      radius: 5,
      falloff: 1,
      exposure: 0.1,
      contrast: 0.05,
      saturation: 0.04,
      temperature: 0,
      vignette: 0.19,
      distortion: 0,
      fringe: 0,
      grain: 0,
      tint: '#fff8fb',
      filmic: 0.52,
      bloom: 0.51,
      threshold: 0.86,
      spread: 1.65,
    },
  ]
  p.goal = 'Quatro cristais no bosque    ·    WASD e Espaço    ·    L acende ou apaga as lanternas'
  const tile = p.materials.find((m) => m.name === 'Material_Cerâmica')!
  tile.color = '#53668a'
  tile.roughness = 0.44
  tile.metalness = 0.19
  const sun = base.entities.find((e) => e.light)!.light!
  sun.color = '#a5ccff'
  sun.power = 1.21
  const camera = base.entities.find((e) => e.camera)!
  camera.position = vec(0, 17.6, 15.4)
  base.editorView = {
    position: vec(12, 14, 21),
    rotation: vec(-31, 30, 0),
    camera: part('camera', { projection: 'perspective', fov: 53 }),
  }
  const command = { id: id(), name: 'Lanternas.cs', code: lanterns }
  p.scripts.push(command)
  base.entities.push(
    entity('Iluminação da praça', {
      components: [{ id: id(), script: command.id, enabled: true, values: { cena: 'Lanternas' } }],
    }),
  )
  for (const related of [grove, lights]) {
    related.background = base.background
    related.power = base.power
    related.ambient = base.ambient
    related.entities = related.entities.filter((e) => !e.light)
    related.entities[0].name = 'Câmera de estudo'
    related.entities[0].position = [...camera.position]
    related.entities[0].rotation = [...camera.rotation]
    related.entities[0].camera = { ...camera.camera! }
    related.editorView = structuredClone(base.editorView)
  }
  p.scenes.push(grove, lights)
  base.additive = [
    { scene: grove.id, offset: vec() },
    { scene: lights.id, offset: vec() },
  ]

  let state = 1921
  function random() {
    state = (state * 1664525 + 1013904223) >>> 0
    return state / 4294967296
  }
  const shore = object('Lago', 'box', vec(0, -0.74, 0), vec(110, 0.14, 100), '#14476c')
  shore.mesh!.roughness = 0.21
  shore.mesh!.metalness = 0.32
  grove.entities.push(shore)
  const trunkColors = ['#234959', '#253c50', '#3e3e52']
  const colors = [
    ['#0e8b7f', '#27b898', '#57d0ae'],
    ['#145d7a', '#278697', '#61bfb5'],
    ['#173c65', '#1e617d', '#358eae'],
  ]
  for (let i = 0; i < 36; i++) {
    const side = i % 4
    const d = 12.1 + random() * 2.9
    const along = -14 + Math.floor(i / 4) * 3.5 + (random() - 0.5) * 1.4
    const x = [-d, d, along, along][side],
      z = [along, along, -d, d][side]
    const k = Math.floor(random() * 3),
      scale = (side === 3 ? 0.5 : 1) * (0.65 + random() * 0.8)
    const tree = entity('Pinheiro ' + String(i + 1).padStart(2, '0'), {
      position: vec(x, -0.43, z),
      scale: vec(scale, scale, scale),
      rotation: vec(0, random() * 60, 0),
    })
    grove.entities.push(tree)
    const parent = tree.id
    grove.entities.push(
      object('Ilha', 'crystal', vec(0, -0.46, 0), vec(3.75, 2, 3.45), '#344468', { parent }),
    )
    grove.entities.push(
      object('Tronco', 'cylinder', vec(0, 0.98, 0), vec(0.37, 1.95, 0.37), trunkColors[k], { parent }),
    )
    for (let j = 0; j < 3; j++) {
      const w = 2.8 - 0.54 * j
      const leaf = object(
        'Copa ' + (j + 1),
        'cone',
        vec(0, 1.85 + j * 0.75, 0),
        vec(w, 2.3 - j * 0.2, w),
        colors[k][j],
        { parent, rotation: vec(0, j * 17, 0) },
      )
      leaf.mesh!.emission = ['#021823', '#032537', '#053639'][j]
      grove.entities.push(leaf)
    }
  }
  for (let i = 0; i < 19; i++) {
    const x = random() * 48 - 24,
      z = -17 - random() * 11,
      h = 2 + random() * 10,
      w = 6 + random() * 7
    grove.entities.push(
      object('Encosta ' + i, 'crystal', vec(x, -0.34, z), vec(w, h * 2, w * 0.7), '#344577', {
        rotation: vec(0, random() * 150, 0),
      }),
    )
  }
  for (const side of [-1, 1]) {
    for (const sign of [-1, 1]) {
      const x = side * 9.78,
        z = sign * 9.78
      for (const horizontal of [true, false]) {
        const rail = object(
          'Borda de cobre',
          'box',
          vec(horizontal ? x / 2 : x, 0.07, horizontal ? z : z / 2),
          horizontal ? vec(9.76, 0.14, 0.12) : vec(0.12, 0.14, 9.76),
          '#bd794f',
        )
        rail.mesh!.metalness = 0.45
        grove.entities.push(rail)
      }
    }
  }
  // Rosa dos ventos embutida no piso. Não interfere na física do Prisma.
  const compass = entity('Rosa dos ventos')
  grove.entities.push(compass)
  const inlay = (
    name: string,
    x: number,
    z: number,
    y: number,
    w: number,
    d: number,
    angle: number,
    accent = false,
  ) => {
    const strip = object(name, 'box', vec(x, y, z), vec(w, 0.009, d), accent ? '#e5bd75' : '#87b4c9', {
      parent: compass.id,
      rotation: vec(0, angle, 0),
    })
    strip.mesh!.cast = false
    strip.mesh!.metalness = 0.46
    strip.mesh!.emission = accent ? '#684320' : '#1e3d51'
    grove.entities.push(strip)
  }
  for (let i = 0; i < 16; i++) {
    const a = (i * Math.PI) / 8,
      x = Math.sin(a),
      z = Math.cos(a)
    const angle = i * 22.5
    inlay('Aro', x * 2.18, z * 2.18, 0.009, 0.866, 0.045, angle)
    if (i % 2 === 0) {
      const length = i % 4 === 0 ? 1.82 : 1.27
      inlay('Agulha', x * (0.22 + length / 2), z * (0.22 + length / 2), 0.019, 0.063, length, angle, true)
      inlay('Estrela', x * length, z * length, 0.032, 0.195, 0.195, angle + 45, true)
    }
  }
  inlay('Centro', 0, 0, 0.026, 0.38, 0.38, 45, true)
  const places = [
    [-9, -9],
    [-4.5, -9],
    [0, -9],
    [4.5, -9],
    [9, -9],
    [-9, 9],
    [-5.6, 9],
    [0, 9],
    [4.5, 9],
    [9, 9],
    [-9.3, -6],
    [-9.3, 0],
    [-9.3, 6.75],
    [9.3, -6],
    [9.3, 0],
    [9.3, 6.75],
  ]
  for (const [i, [x, z]] of places.entries()) {
    const cold = i % 4 === 2
    const color = cold ? '#32e9fd' : '#ffac4a'
    const lamp = entity('Lampião ' + (i + 1), { position: vec(x, 0, z) })
    const parent = lamp.id
    const glass = object('Vidro', 'box', vec(0, 0.96, 0), vec(0.42, 0.55, 0.42), color, { parent })
    glass.mesh!.emission = cold ? '#73ffff' : '#ffdb82'
    const finial = object('Coroa', 'cone', vec(0, 1.41, 0), vec(0.98, 0.4, 0.98), '#c48b48', { parent })
    lights.entities.push(
      lamp,
      object('Base', 'box', vec(0, 0.33, 0), vec(0.61, 0.66, 0.61), '#44516b', { parent }),
      glass,
      finial,
      entity('Chama', {
        parent,
        position: vec(0, 1.11, 0),
        light: part('light', { type: 'point', power: 4.6, color, range: 5.2 }),
      }),
    )
  }
  for (const block of base.entities.filter((o) => o.name.includes('_Bloco_'))) {
    lights.entities.push(
      entity('Sinal • ' + block.name, {
        position: vec(block.position[0], 2.07, block.position[2]),
        light: part('light', { type: 'point', power: 2.3, color: block.mesh!.color, range: 4.4 }),
        particles: part('particles', {
          color: '#fff5b4',
          end: '#fdb948',
          size: 0.066,
          count: 24,
          spread: 1.1,
          lifetime: 2.2,
          velocity: vec(0, 0.6, 0),
        }),
      }),
    )
  }
  const checked = validate(p)
  const issues = problems(checked)
  if (issues.length) throw Error(issues.join('\n'))
  return checked
}
