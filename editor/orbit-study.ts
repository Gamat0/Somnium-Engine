// SPDX-License-Identifier: MIT
import { entity, id, object, part, scene, vec } from '../engine/model'
import type { Project, Shape, Vec } from '../engine/model'
import { createMaterial } from '../engine/materials'
import type { MaterialGraph } from '../engine/graph'
import dust from '../build/art/orbit-dust.png'

// Uma cena de estudo determinística. O disco ocupa um plano 3D. A ocultação
// da metade de trás vem da profundidade preservada entre as duas câmeras.
export function orbitStudy(p: Project, script: string) {
  const s = scene('Órbita de âmbar', '3D')
  s.background = '#080d22'
  s.ambient = '#b4d0ff'
  s.ambientGround = '#8156a5'
  s.power = 0.8
  const [eye, sun] = s.entities
  eye.name = 'Base • Planeta'
  eye.tag = 'MainCamera'
  eye.position = vec(0, 0, 17)
  eye.rotation = vec()
  sun.position = vec(-5, 6, 3)
  sun.light = part('light', { type: 'sun', color: '#fff0d7', power: 2.4, shadows: false })
  const lens = part('camera', {
    pipelineData: 'urp',
    renderType: 'base',
    cullingMask: 1,
    size: 9,
    nearClip: 0.1,
    farClip: 55,
    postProcessing: true,
    fxaa: true,
  })
  eye.camera = lens
  function overlay(name: string, mask: number, clearDepth: boolean) {
    const camera = entity(name, {
      position: vec(0, 0, 17),
      camera: {
        ...lens,
        renderType: 'overlay',
        cullingMask: mask,
        clearDepth,
        postProcessing: false,
        fxaa: false,
      },
    })
    s.entities.push(camera)
    return camera.id
  }
  lens.cameraStack = [overlay('Overlay • Anéis', 2, false), overlay('Overlay • Sondas', 4, true)]
  function filter(name: string, op: 'gray' | 'invert') {
    const graph: MaterialGraph = {
      output: 'out',
      nodes: [
        { id: 'source', op: 'base', x: 46, y: 104 },
        { id: 'out', op, a: 'source', x: 306, y: 104 },
      ],
    }
    return { material: createMaterial(p, part('mesh', { graph }), name).id, enabled: false, intensity: 1 }
  }
  lens.screenPasses = [filter('Órbita • Monocromático', 'gray'), filter('Órbita • Negativo', 'invert')]
  s.entities.push(
    entity('Painel de órbita', { components: [{ id: id(), script, enabled: true, values: {} }] }),
  )
  const group = (name: string, rotation = vec(), parent = '') => {
    const e = entity(name, { rotation, parent })
    s.entities.push(e)
    return e.id
  }
  function body(
    name: string,
    shape: Shape,
    p: Vec,
    size: Vec,
    color: string,
    layer = 0,
    parent = '',
    lit = false,
  ) {
    const e = object(name, shape, p, size, color, { renderLayer: layer, parent })
    Object.assign(e.mesh!, { cast: false, receive: false, unlit: !lit, roughness: 0.73, metalness: 0 })
    s.entities.push(e)
    return e
  }
  const sky = group('Fundo • Campo de estrelas')
  const backdrop = body('Halo de luz', 'plane', vec(0, 0, -7), vec(16.2, 9.1, 1), '#ffffff', 0, sky)
  backdrop.mesh!.graph = {
    output: 'light',
    nodes: [
      { id: 'uv', op: 'uv', x: 30, y: 35 },
      { id: 'mid', op: 'color', color: '#bcbc00', x: 30, y: 180 },
      { id: 'delta', op: 'subtract', a: 'uv', b: 'mid', x: 235, y: 30 },
      { id: 'dist', op: 'length', a: 'delta', x: 440, y: 30 },
      { id: 'radius', op: 'invert', a: 'dist', x: 640, y: 30 },
      { id: 'halo', op: 'power', a: 'radius', value: 3.5, x: 840, y: 30 },
      { id: 'tint', op: 'color', color: '#39558b', x: 840, y: 190 },
      { id: 'light', op: 'multiply', a: 'halo', b: 'tint', x: 1040, y: 30 },
    ],
  }
  let seed = 8471
  const random = () => (seed = (seed * 16807) % 2147483647) / 2147483647
  for (let i = 0; i < 130; i++) {
    const x = (random() - 0.5) * 16,
      y = (random() - 0.5) * 9
    if (x * x + y * y < 6) continue
    const diameter = 0.018 + random() ** 5 * 0.085
    const color = ['#f9d8a9', '#a6c8ff', '#8faff5', '#ffffff'][i % 4]
    body('Estrela ' + (i + 1), 'circle', vec(x, y, -5), vec(diameter, diameter, 1), color, 0, sky)
    if (i % 11 === 0) {
      body('Raio vertical', 'crystal', vec(x, y, -4.9), vec(0.027, 0.32, 0.02), color, 0, sky)
      body('Raio horizontal', 'crystal', vec(x, y, -4.9), vec(0.21, 0.024, 0.02), color, 0, sky)
    }
  }
  const axis = group('Sistema • Inclinação', vec(0, 0, -16))
  const planet = body('Âmbar', 'sphere', vec(), vec(5.25, 5.04, 5.25), '#ffbb68', 0, axis, true)
  planet.mesh!.graph = {
    output: 'bands',
    nodes: [
      { id: 'base', op: 'base', x: 20, y: 10 },
      { id: 'uv', op: 'uv', x: 20, y: 175 },
      { id: 'v', op: 'y', a: 'uv', x: 222, y: 170 },
      { id: 'wave', op: 'sine', a: 'v', value: 36, x: 430, y: 170 },
      { id: 'fine', op: 'sine', a: 'v', value: 121, x: 430, y: 320 },
      { id: 'clouds', op: 'mix', a: 'wave', b: 'fine', value: 0.28, x: 650, y: 180 },
      { id: 'dark', op: 'color', color: '#9a3847', x: 650, y: 345 },
      { id: 'shade', op: 'mix', a: 'clouds', b: 'dark', value: 0.55, x: 850, y: 180 },
      { id: 'stripes', op: 'multiply', a: 'base', b: 'shade', x: 1060, y: 25 },
      { id: 'bands', op: 'mix', a: 'base', b: 'stripes', value: 0.8, x: 1270, y: 25 },
    ],
  }
  s.entities.push(
    entity('Luz de contorno', {
      position: vec(3, 1, -1),
      light: part('light', { type: 'point', range: 9, color: '#fe6d64', power: 46 }),
    }),
  )
  const orbits = group('Plano dos anéis', vec(69, 0, 0), axis)
  const belt = body('Anéis de poeira', 'plane', vec(), vec(12.6, 12.6, 1), '#ffffff', 1, orbits)
  const texture = { id: id(), name: 'Anéis de poeira.png', kind: 'image' as const, data: dust }
  p.assets.push(texture)
  Object.assign(belt.mesh!, { asset: texture.id, alphaCut: 0.18, alphaMode: 'opaque', cullFace: 'none' })
  for (let i = 0; i < 62; i++) {
    const a = random() * Math.PI * 2,
      r = 5.25 + random() * 0.62,
      d = 0.023 + random() * 0.078
    body(
      'Fragmento ' + (i + 1),
      'crystal',
      vec(r * Math.cos(a), r * Math.sin(a), random() * 0.16),
      vec(d, d, d),
      '#bdd8f8',
      1,
      orbits,
    )
  }
  const probes = group('Sondas de pesquisa')
  for (const [name, x, y, r] of [
    ['Íris', -4.93, 1.05, 0.185],
    ['Éter', 4.88, -1.48, 0.15],
    ['Lume', 2.86, 1.95, 0.115],
  ] as const) {
    body(name, 'circle', vec(x, y, 4), vec(r, r, 1), '#fff3cb', 2, probes)
    body('Sinal • ' + name, 'torus', vec(x, y, 4), vec(r * 2.5, r * 2.5, 0.025), '#5efce5', 2, probes)
    body('Antena • ' + name, 'box', vec(x, y + 0.49, 4), vec(0.018, 0.48, 0.01), '#75eede', 2, probes)
    s.entities.push(
      entity('Legenda • ' + name, {
        ui: part('ui', {
          type: 'label',
          text: name.toUpperCase(),
          x: 50 + x * 6.25,
          y: 50 - ((y + 0.95) * 100) / 9,
          width: 7,
          height: 3.6,
          size: 14,
          background: '#0b1930',
          color: '#91fff1',
          opacity: 0.88,
          align: 'center',
        }),
      }),
    )
  }
  s.entities.push(
    entity('Atalhos de câmera', {
      ui: part('ui', {
        type: 'label',
        text: 'X  Anéis   ·   Z  Profundidade   ·   G  Cinza   ·   N  Negativo   ·   I  Intensidade   ·   Espaço  Perfis',
        x: 50,
        y: 6,
        width: 73,
        height: 5.2,
        size: 17,
        color: '#edf7ff',
        background: '#11203e',
        opacity: 0.96,
        align: 'center',
      }),
    }),
  )
  p.scenes.push(s)
}
