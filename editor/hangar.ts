// SPDX-License-Identifier: MIT
// Cena independente para inspecionar o modelo, os materiais e os dois clipes
// que o importador do editor reuniu no GLB. O jogo não precisa do FBX original.
import { project, entity, object, part, id, vec, validate, problems } from '../engine/model'
import type { Entity, Shape, Vec } from '../engine/model'
import pilot from '../art/components/Piloto.cs'

export function hangarStudy(model: string) {
  const p = project('Hangar do Lume', '3D')
  const s = p.scenes[0],
    [camera, sun] = s.entities.splice(0)
  s.name = 'Hangar 07'
  s.background = '#468bb3'
  s.sky = 'lagoon'
  s.ambient = '#cde8fc'
  s.power = 1.35
  s.fog = 0.019
  p.goal = 'A e D giram    ·    W e S ajustam a altura    ·    Espaço para acenar    ·    R para voltar'
  camera.name = 'Câmera do hangar'
  camera.position = vec(0, 1.93, 5.25)
  camera.rotation = vec(-5.8, 0, 0)
  camera.camera!.fov = 37
  s.editorView = {
    position: vec(1.2, 2.12, 5.9),
    rotation: vec(-7, 11.5, 0),
    camera: part('camera', { projection: 'perspective', fov: 38 }),
  }
  sun.name = 'Sol da manhã'
  sun.position = vec(-4, 7, 5)
  sun.light = part('light', { type: 'sun', power: 2.9, shadows: true, color: '#ffefd5' })
  const file = {
    id: id(),
    kind: 'model' as const,
    name: 'Guia.glb',
    data: 'data:model/gltf-binary;base64,' + model,
  }
  p.assets.push(file)
  const script = { id: id(), name: 'Piloto.cs', code: pilot }
  p.scripts.push(script)
  const add = (e: Entity) => {
    s.entities.push(e)
    return e
  }
  const robot = object('Lume', 'model', vec(0, 1.49, 0), vec(1, 1, 1), '#ffffff', {
    components: [
      {
        id: id(),
        script: script.id,
        enabled: true,
        values: { giro: 105, subida: 1.2, mistura: 0.32, saudacao: 'ACENAR' },
      },
    ],
  })
  robot.mesh!.asset = file.id
  robot.mesh!.clip = 'VOAR'
  add(robot)
  add(camera)
  add(sun)
  const pad = add(entity('Plataforma de voo'))
  const portal = add(entity('Pórtico'))
  const bay = add(entity('Baía das nuvens'))
  const lights = add(entity('Iluminação'))
  const navy = '#143047',
    slate = '#3a6376',
    ivory = '#dce4dc',
    gold = '#ff9518',
    teal = '#00828d',
    mint = '#62ffff'
  function piece(
    parent: Entity,
    name: string,
    shape: Shape,
    pos: Vec,
    size: Vec,
    color: string,
    rotation = vec(),
    glow = '',
  ) {
    const e = add(object(name, shape, pos, size, color, { parent: parent.id, rotation }))
    const m = e.mesh!
    m.metalness = color === navy ? 0.35 : 0.12
    m.roughness = 0.39
    if (glow) {
      m.emission = glow
      m.cast = false
    }
    return e
  }
  const disc = (name: string, y: number, r: number, h: number, tint: string, glow = '') =>
    piece(pad, name, 'cylinder', vec(0, y, 0), vec(r, h, r), tint, vec(), glow)
  disc('Base', -0.34, 6.1, 0.5, navy)
  disc('Anel de alerta', -0.137, 6.17, 0.072, gold)
  disc('Pista', -0.08, 6.1, 0.13, ivory)
  disc('Borda', -0.01, 4.28, 0.043, teal)
  disc('Rebaixo', 0.012, 4.13, 0.032, slate)
  disc('Faixa de aproximação', 0.035, 3.72, 0.026, mint, '#33c9f4')
  disc('Deck', 0.051, 3.59, 0.024, navy)
  disc('Centro', 0.065, 2.88, 0.02, slate)
  disc('Alvo', 0.079, 1.65, 0.02, teal)
  disc('Gerador', 0.09, 1.32, 0.018, navy)
  disc('Carga', 0.102, 1.0, 0.02, mint, '#23c4df')
  for (let i = 0; i < 32; i++) {
    const t = (i * 2 * Math.PI) / 32
    piece(
      pad,
      'Baliza ' + (i + 1),
      'box',
      vec(Math.sin(t) * 2.42, 0.004, Math.cos(t) * 2.42),
      vec(i % 4 ? 0.06 : 0.21, 0.025, i % 4 ? 0.2 : 0.49),
      i % 4 ? slate : gold,
      vec(0, (t * 180) / Math.PI, 0),
    )
  }
  for (const k of [-1, 1]) {
    const side = k < 0 ? 'Oeste' : 'Leste'
    piece(
      portal,
      'Suporte ' + side,
      'box',
      vec(k * 3.24, 1.66, -1.8),
      vec(0.46, 4.9, 0.78),
      navy,
      vec(0, 0, -k * 12),
    )
    piece(
      portal,
      'Porcelana ' + side,
      'box',
      vec(k * 3.26, 1.7, -1.35),
      vec(0.51, 4.8, 0.28),
      ivory,
      vec(0, 0, -k * 12),
    )
    piece(
      portal,
      'Guia ' + side,
      'box',
      vec(k * 2.94, 1.75, -1.49),
      vec(0.058, 4.74, 0.1),
      mint,
      vec(0, 0, -k * 12),
      '#30bed9',
    )
    for (let i = 0; i < 3; i++)
      piece(
        portal,
        'Sinal ' + side + ' ' + i,
        'box',
        vec(k * (2.99 + i * 0.031), 0.56 + i * 0.15, -1.173),
        vec(0.46, 0.08, 0.033),
        i === 0 ? gold : teal,
        vec(0, 0, -k * 12),
      )
    for (let i = 0; i < 3; i++) {
      const x = k * (2.17 + 0.35 * i),
        z = -1.62 + 0.6 * i
      piece(pad, 'Luz de borda', 'cylinder', vec(x, 0.13, z), vec(0.185, 0.28, 0.185), navy)
      piece(pad, 'Sinalizador', 'cylinder', vec(x, 0.32, z), vec(0.132, 0.13, 0.132), gold, vec(), '#fb6905')
    }
    const light = entity('Reflexo ' + side, {
      parent: lights.id,
      position: vec(1.7 * k, 1.83, -0.9),
      light: part('light', { color: k === 1 ? '#76eaff' : '#ffe6a2', power: 3.3, range: 3.2 }),
    })
    add(light)
  }
  add(
    entity('Luz do gerador', {
      parent: lights.id,
      position: vec(0, 0.36, 0.12),
      light: part('light', { color: '#4ceeff', power: 1.15, range: 1.55 }),
    }),
  )
  for (let i = 0; i < 17; i++) {
    const x = (i - 8) * 3.2,
      z = -16 - ((i * 5) % 11)
    const h = 0.6 + ((i * 11) % 5) * 0.54
    const y = -1.9 + Math.abs(x) * 0.055
    piece(
      bay,
      'Agulha ' + (i + 1),
      'cone',
      vec(x, y - 4.9 + h * 0.35, z),
      vec(7.5 + h, 11 + h, 7.5 + h),
      i % 2 ? '#4e8aa3' : '#6bacbc',
    )
    const cloud = add(
      entity('Nuvem ' + (i + 1), {
        parent: bay.id,
        position: vec(x - 1.7, y - 0.6 + Math.sin(i * 11) * 0.46, z + 4),
      }),
    )
    for (const [u, v, r] of [
      [0, 0, 1.5],
      [-1.45, -0.19, 0.87],
      [1.26, -0.27, 1.09],
    ]) {
      const shape = piece(
        cloud,
        'Vapor',
        'sphere',
        vec(u, v, 0),
        vec(2.44 * r, 1.42 * r, 1.74 * r),
        '#edfaff',
      )
      shape.mesh!.cast = false
      shape.mesh!.emission = '#5888a1'
    }
  }
  for (let i = 0; i < 3; i++) {
    const x = [-5.17, 5.35, 4.74][i],
      y = [2.72, 2.28, 3.54][i],
      z = [-10, -11, -13][i]
    const balloon = add(
      entity('Aeróstato ' + (i + 1), { parent: bay.id, position: vec(x, y, z), scale: vec(1, 0.88, 1) }),
    )
    const r = i === 2 ? 0.53 : 1
    piece(balloon, 'Balão', 'sphere', vec(), vec(r, r * 1.3, r), i === 0 ? gold : ivory)
    piece(balloon, 'Faixa', 'cylinder', vec(0, 0.03 * r, 0), vec(1.01 * r, 0.12 * r, 1.01 * r), teal)
    piece(balloon, 'Cesto', 'box', vec(0, -0.87 * r, 0), vec(0.25 * r, 0.22 * r, 0.25 * r), navy)
    for (const sign of [-1, 1])
      piece(
        balloon,
        'Cabo',
        'cylinder',
        vec(0.125 * sign * r, -0.695 * r, 0),
        vec(0.026 * r, 0.26 * r, 0.026 * r),
        slate,
        vec(0, 0, -12 * sign),
      )
  }
  s.volumes = [
    {
      name: 'Brisa',
      enabled: true,
      weight: 1,
      local: false,
      center: vec(),
      radius: 5,
      falloff: 1,
      exposure: 0.025,
      contrast: 0.04,
      saturation: 0.06,
      temperature: 0,
      vignette: 0.14,
      distortion: 0,
      fringe: 0,
      grain: 0,
      tint: '#ffffff',
      filmic: 0.45,
      bloom: 0.16,
      threshold: 0.93,
      spread: 1.15,
    },
  ]
  const result = validate(p)
  const errors = problems(result)
  if (errors.length) throw Error(errors.join('\n'))
  return result
}
