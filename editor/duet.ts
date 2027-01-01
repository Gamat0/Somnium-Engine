// SPDX-License-Identifier: MIT
import { project, entity, object, part, id, vec, validate, problems } from '../engine/model'
import type { Entity, Shape, Vec } from '../engine/model'
import flight from '../art/components/Farol.cs'

// A mesma pista para o teclado dividido e para o anfitrião da sala.
export function duetStudy(model: string) {
  const p = project('Faróis do Céu', '3D')
  const scene = p.scenes[0]
  const [camera, sun] = scene.entities.splice(0)
  scene.name = 'Estação das marés'
  scene.sky = 'lagoon'
  scene.background = '#70cde4'
  scene.ambient = '#c6dcff'
  scene.power = 1.25
  scene.fog = 0.012
  p.goal =
    'WASD ou setas para voar      •      Espaço ou Enter para acenar      •      F6   Multiplayer no Windows'
  camera.position = vec(0, 11.8, 12)
  camera.rotation = vec(-44, 0, 0)
  camera.camera!.fov = 32
  scene.editorView = {
    position: vec(0, 12.2, 12.3),
    rotation: vec(-44, 0, 0),
    camera: part('camera', { projection: 'perspective', fov: 39 }),
  }
  sun.position = vec(-3, 9, 4)
  sun.light = part('light', { type: 'sun', color: '#fff0d8', power: 2.5, shadows: true })
  const script = { id: id(), name: 'Farol.cs', code: flight }
  p.scripts.push(script)
  const glb = {
    id: id(),
    name: 'Guia.glb',
    kind: 'model' as const,
    data: 'data:model/gltf-binary;base64,' + model,
  }
  p.assets.push(glb)
  const add = (o: Entity) => {
    scene.entities.push(o)
    return o
  }
  add(
    entity('Equipe', {
      components: [
        {
          id: id(),
          script: script.id,
          enabled: true,
          values: { velocidade: 4, alcance: 0.78, segundos: 1.2 },
        },
      ],
    }),
  )
  add(camera)
  add(sun)
  add(entity('Sinal', { sound: part('sound', { tone: 'chime', volume: 0.3 }) }))
  const floor = add(entity('Estação flutuante'))
  const world = add(entity('Arquipélago'))
  const ivory = '#e0edf0',
    navy = '#11263c',
    slate = '#2e526e',
    gold = '#ffa635'
  const colors = ['#30e5ff', '#ff9825', '#6cf292', '#e891ff']
  function piece(
    parent: Entity,
    name: string,
    shape: Shape,
    pos: Vec,
    size: Vec,
    color: string,
    rotation = vec(),
    emission = '',
  ) {
    const o = add(object(name, shape, pos, size, color, { parent: parent.id, rotation }))
    o.mesh!.roughness = 0.44
    o.mesh!.metalness = color === navy ? 0.42 : 0.1
    if (emission) {
      o.mesh!.emission = emission
      o.mesh!.cast = false
    }
    return o
  }
  for (const [i, x] of [-3, 3, -1, 1].entries()) {
    const bot = add(
      object('Piloto ' + (i + 1), 'model', vec(x, 0.78, 2.5), vec(0.69, 0.69, 0.69), '#ffffff', {
        active: i < 2,
      }),
    )
    bot.mesh!.asset = glb.id
    bot.mesh!.clip = 'VOAR'
    const tint = colors[i]
    add(
      entity('Nome ' + (i + 1), {
        active: i < 2,
        ui: part('ui', {
          type: 'label',
          x: [14, 86, 38, 62][i],
          y: 5,
          width: 21,
          height: 5.3,
          size: 17,
          color: tint,
          background: '#09192c',
          opacity: 0.91,
          text: i === 0 ? 'J1    WASD' : 'J2    Setas',
        }),
      }),
    )
    piece(
      bot,
      'Identificação ' + (i + 1),
      'torus',
      vec(0, -0.99, 0),
      vec(1.92, 1.92, 1.22),
      tint,
      vec(90, 0, 0),
      tint,
    )
    piece(
      bot,
      'Marcador ' + (i + 1),
      'cone',
      vec(0, 1.5, 0),
      vec(0.29, 0.32, 0.29),
      tint,
      vec(0, 0, 180),
      tint,
    )
  }
  piece(floor, 'Casco', 'box', vec(0, -0.65, 0), vec(12.9, 1.04, 8.67), navy)
  piece(floor, 'Filete', 'box', vec(0, -0.31, 0), vec(13.03, 0.12, 8.8), gold, vec(), '#bc4108')
  piece(floor, 'Borda', 'box', vec(0, -0.13, 0), vec(13.2, 0.23, 8.96), ivory)
  piece(floor, 'Pista', 'box', vec(0, -0.021, 0), vec(12.74, 0.073, 8.52), navy)
  for (let i = -3; i <= 3; i++)
    for (let j = -2; j <= 2; j++) {
      const cell = piece(
        floor,
        'Painel',
        'box',
        vec(i * 1.77, 0.015, j * 1.64),
        vec(1.733, 0.038, 1.6),
        Math.abs(i + j) % 2 ? '#254863' : '#23425f',
      )
      cell.mesh!.cast = false
    }
  for (let j = 0; j < 2; j++) {
    const sign = j === 0 ? -1 : 1
    const color = colors[j],
      x = 3 * sign,
      height = 0.11
    piece(
      floor,
      'Faixa de luz',
      'box',
      vec(6.25 * sign, 0.046, 0),
      vec(0.052, 0.034, 8.08),
      color,
      vec(),
      color,
    )
    for (let k = 0; k < 8; k++)
      piece(floor, 'Escala', 'box', vec(6 * sign, 0.055, k - 3.5), vec(0.28, 0.036, 0.055), ivory)
    piece(floor, 'Guia de pouso', 'box', vec(x, 0.047, 0), vec(0.055, 0.02, 6.8), color, vec(), color)
    piece(floor, 'Berço', 'cylinder', vec(x, 0.042, 2.5), vec(1.84, 0.055, 1.84), navy)
    piece(floor, 'Círculo de partida', 'torus', vec(x, 0.06, 2.5), vec(1.7, 1.7, 0.55), slate, vec(90, 0, 0))
    piece(floor, 'Farol ' + (j + 1), 'cylinder', vec(x, height, -2.7), vec(1.92, 0.14, 1.92), ivory)
    piece(floor, 'Lente', 'cylinder', vec(x, 0.19, -2.7), vec(1.69, 0.046, 1.69), navy)
    piece(floor, 'Halo', 'torus', vec(x, 0.22, -2.7), vec(1.55, 1.55, 0.78), color, vec(90, 0, 0), color)
    piece(floor, 'Sinalizador', 'cylinder', vec(x, 0.22, -2.7), vec(0.56, 0.043, 0.56), color, vec(), color)
    const beam = piece(
      floor,
      'Feixe ' + (j + 1),
      'cylinder',
      vec(x, 1.48, -2.7),
      vec(1.32, 2.61, 1.32),
      color,
      vec(),
      color,
    )
    beam.mesh!.opacity = 0.26
    beam.active = false
    for (let k = 0; k < 2; k++) {
      const cx = k === 0 ? x : sign * 1.4,
        cz = k === 0 ? 0.5 : -1
      const g = piece(
        floor,
        'Núcleo ' + (j * 2 + k + 1),
        'crystal',
        vec(cx, 0.74, cz),
        vec(0.61, 1.03, 0.61),
        '#ffcc4f',
        vec(0, 32, 0),
        '#f87a04',
      )
      g.mesh!.cast = true
      piece(
        floor,
        'Coletor',
        'torus',
        vec(cx, 0.075, cz),
        vec(0.91, 0.91, 0.54),
        gold,
        vec(90, 0, 0),
        '#e88a04',
      )
      add(
        entity('Reflexo ' + (j * 2 + k + 1), {
          parent: g.id,
          position: vec(0, -0.25, 0),
          light: part('light', { power: 1.13, range: 1.95, color: '#ffbe4d' }),
        }),
      )
    }
    for (const side of [-1, 1]) {
      const zz = side * 3.84,
        xx = sign * 5.86
      piece(floor, 'Motor', 'cylinder', vec(xx, -0.63, zz), vec(1.38, 1.76, 1.38), slate)
      piece(floor, 'Tampa', 'cylinder', vec(xx, 0.27, zz), vec(1.46, 0.18, 1.46), ivory)
      piece(floor, 'Engrenagem', 'cylinder', vec(xx, 0.39, zz), vec(1.15, 0.14, 1.15), navy)
      piece(floor, 'Turbina', 'torus', vec(xx, 0.47, zz), vec(0.97, 0.97, 0.84), color, vec(90, 0, 0), color)
      piece(floor, 'Centro', 'cylinder', vec(xx, 0.48, zz), vec(0.35, 0.11, 0.35), gold)
    }
    for (let k = 0; k < 10; k++)
      piece(
        floor,
        'Marca de acesso',
        'box',
        vec((k + 0.65) * sign * 0.53, 0.052, 3.95),
        vec(0.258, 0.036, 0.16),
        k % 2 ? gold : ivory,
        vec(0, 28 * sign, 0),
      )
    for (let k = 0; k < 4; k++)
      piece(
        floor,
        'Baliza',
        'box',
        vec((k + 1) * sign * 1.35, 0.12, -4.21),
        vec(0.51, 0.22, 0.17),
        color,
        vec(),
        color,
      )
  }
  for (let k = 0; k < 24; k++) {
    const a = (Math.PI * k) / 12,
      r = 10 + ((k * 3) % 7)
    const px = Math.cos(a) * r,
      pz = Math.sin(a) * r - 3
    const base = add(entity('Nuvem ' + (k + 1), { parent: world.id, position: vec(px, -2.2 - (k % 4), pz) }))
    for (const [x, y, z, w] of [
      [0, 0, 0, 3.9],
      [-2, -0.4, 0.3, 2.6],
      [1.7, -0.3, 0.9, 3.1],
    ]) {
      const cloud = piece(
        base,
        'Vapor',
        'sphere',
        vec(x, y, z),
        vec(w, w * 0.6, w),
        '#e4f5ff',
        vec(),
        '#6b8fac',
      )
      cloud.mesh!.cast = false
    }
    if (k % 2 === 0) piece(world, 'Pico', 'cone', vec(px, -6, pz - 2.5), vec(6, 10 + (k % 3), 6), '#497f99')
  }
  scene.volumes = [
    {
      name: 'Sol entre nuvens',
      enabled: true,
      weight: 1,
      local: false,
      center: vec(),
      radius: 5,
      falloff: 1,
      exposure: 0.1,
      contrast: 0.03,
      saturation: 0.07,
      temperature: 0,
      vignette: 0.15,
      distortion: 0,
      fringe: 0,
      grain: 0,
      tint: '#ffffff',
      filmic: 0.51,
      bloom: 0.23,
      threshold: 1.02,
      spread: 1.2,
    },
  ]
  const result = validate(p)
  const issues = problems(result)
  if (issues.length) throw Error(issues.join('\n'))
  return result
}
