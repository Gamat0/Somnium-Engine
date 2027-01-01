// SPDX-License-Identifier: MIT
import { entity, id, object, part, vec } from '../engine/model'
import type { Entity, Material, Project, Rule } from '../engine/model'
import { assignMaterial } from '../engine/materials'
import spin from '../art/components/Giro.cs'
import rescue from '../art/components/LimiteDeQueda.cs'
import atelier from '../art/components/Atelie.cs'
import moon from '../build/art/regolith.png'
import porcelain from '../build/art/porcelain.png'
import checker from '../build/art/checker.png'

export function prism(p: Project) {
  p.editorTools = [{ id: id(), name: 'Atelie.cs', code: atelier }]
  const scene = p.scenes[0]
  scene.name = 'Prisma_Scene'
  scene.sky = 'lagoon'
  scene.background = '#1dacc1'
  scene.ambient = '#42d6ff'
  scene.power = 1.35
  scene.editorView = {
    fitAspect: 1.37,
    position: vec(6.82, 4.92, 1.68),
    rotation: vec(-7.45, 33.2, 0),
    camera: part('camera', { projection: 'perspective', fov: 60 }),
  }
  p.goal = 'WASD ou setas para mover   ·   Espaço para pular   ·   Colete os quatro cristais'
  const [camera, sun] = scene.entities.splice(0)
  camera.name = 'Câmera de jogo'
  camera.position = vec(0, 16, 14)
  camera.rotation = vec(-49, 0, 0)
  camera.camera!.fov = 52
  sun.name = 'Luz direcional'
  sun.position = vec(-0.84, 1, 0.44)
  sun.light = part('light', { type: 'sun', power: 4.28, color: '#fff5db', shadows: true })
  const add = (e: Entity) => {
    scene.entities.push(e)
    return e
  }
  const texture = (name: string, data: string) => {
    const asset = { kind: 'image' as const, id: id(), name: name + '.png', data }
    p.assets.push(asset)
    return asset.id
  }
  const material = (name: string, color: string, other: Partial<Material> = {}) => {
    const m: Material = {
      id: id(),
      name: 'Material_' + name,
      color,
      emission: '#000000',
      roughness: 0.68,
      metalness: 0,
      opacity: 1,
      asset: '',
      unlit: false,
      tile: 1,
      tileY: 1,
      offsetUV: [0, 0],
      relief: 0,
      occlusion: 1,
      alphaCut: 0,
      receive: true,
      ...other,
    }
    p.materials.push(m)
    return m
  }
  const coat = (e: Entity, m: Material) => {
    assignMaterial(e.mesh!, m)
    return add(e)
  }
  const mint = material('Abacate', '#2dc144', { emission: '#168a1d' })
  material('Aço', '#c9dcde', { metalness: 0.88, roughness: 0.3 })
  const gold = material('Amarelo', '#ffff62', { emission: '#b8aa08' })
  const blue = material('Azul_Escuro', '#17395f')
  const bright = material('Azul_Claro', '#46a9ff', { emission: '#29d4fa' })
  material('Areia', '#dba978')
  material('Ardósia', '#556577')
  const tile = material('Cerâmica', '#ffffff', { asset: texture('Cerâmica', porcelain), tile: 4, tileY: 4 })
  material('Coral', '#fc774c')
  const amber = material('Damasco', '#ff9c27')
  const glow = material('Dourado', '#fffba1', { emission: '#ffe537', roughness: 0.23 })
  material('Jade', '#269297')
  material('Lua', '#ffffff', {
    asset: texture('Regolito', moon),
    roughness: 0.709,
    tile: 4,
    tileY: 4,
    relief: 0.85,
  })
  const flame = material('Laranja', '#ff6727')
  material('Lavanda', '#bc88e2')
  material('Turquesa', '#28e8ed')
  const red = material('Vermelho', '#ff253e')
  material('Xadrez', '#ffffff', { asset: texture('Xadrez', checker) })
  const rotate = { name: 'Giro.cs', code: spin, id: id() },
    restart = { name: 'LimiteDeQueda.cs', code: rescue, id: id() }
  p.scripts.push(rotate, restart)
  const rule = (when: Rule['when'], action: Rule['action'], value = '', test = 'player'): Rule => ({
    when,
    action,
    value,
    test,
    once: true,
    target: '',
  })

  add(sun)
  coat(
    object('Piso', 'box', vec(0, -0.2, 0), vec(20, 0.4, 20), '#ffffff', {
      locked: true,
      collider: part('collider'),
    }),
    tile,
  )
  const positions = [
    [-3.4, -3.1],
    [-3.4, 4.6],
    [8.1, 4.6],
    [8.1, -3.1],
  ]
  const colors = [mint, amber, flame, red]
  positions.forEach(([x, z], i) => {
    const block = coat(
      object(
        '0' + (i + 1) + '_Bloco_' + ['Verde', 'Âmbar', 'Laranja', 'Vermelho'][i],
        'box',
        vec(x, 0.46, z),
        vec(0.88, 0.92, 0.88),
        '#ffffff',
        {
          rotation: vec(0, i === 0 ? 61 : 0, 0),
          collider: part('collider'),
        },
      ),
      colors[i],
    )
    coat(
      object('Tampa iluminada', 'box', vec(0, 0.499, 0), vec(1.001, 0.022, 1.001), '#ffffff', {
        parent: block.id,
        locked: true,
      }),
      i === 0 ? gold : glow,
    )
  })
  const group = add(entity('Colecionáveis'))
  positions.forEach(([x, z], i) => {
    // Os sensores ficam na raiz da cena. O grupo organiza os cristais visuais.
    const crystal = coat(
      object('Prisma ' + (i + 1), 'crystal', vec(x, 1.68, z), vec(0.31, 0.65, 0.31), '#ffe648', {
        parent: group.id,
        rotation: vec(0, 20, 0),
        components: [{ id: id(), script: rotate.id, enabled: true, values: { velocidade: 90 } }],
        animator: part('animator', {
          duration: 1.25,
          pingpong: true,
          keys: [
            { time: 0, track: 'y', value: 1.68, ease: 'smooth' },
            { time: 1.25, track: 'y', value: 1.83, ease: 'smooth' },
          ],
        }),
      }),
      glow,
    )
    crystal.mesh!.cast = false
    add(
      entity('Coletar ' + (i + 1), {
        position: vec(x, 1.67, z),
        collider: part('collider', { sensor: true, size: vec(0.88, 1.28, 0.88) }),
        sound: part('sound', { tone: 'chime' }),
        rules: [
          rule('enter', 'sound'),
          rule('enter', 'add', '1'),
          { ...rule('enter', 'destroy'), target: crystal.id },
          rule('enter', 'destroy'),
        ],
      }),
    )
  })
  const hero = coat(
    object('Explorador', 'capsule', vec(-3.4, 0.61, 8), vec(0.74, 1.18, 0.74), '#ffffff', {
      tag: 'player',
      controller: part('controller', { mode: 'walk', jump: 9.6, speed: 5.4 }),
      collider: part('collider', { type: 'dynamic', gravity: 1, rotationLocks: 7 }),
      components: [{ id: id(), script: restart.id, enabled: true, values: { altura: -4 } }],
    }),
    blue,
  )
  coat(
    object('Visor', 'sphere', vec(0, 0.17, 0.33), vec(0.92, 0.32, 0.5), '#ffffff', { parent: hero.id }),
    bright,
  )
  coat(
    object('Anel', 'torus', vec(0, -0.17, 0), vec(1.08, 0.99, 1.08), '#ffffff', {
      parent: hero.id,
      rotation: vec(90, 0, 0),
    }),
    gold,
  )
  add(
    entity('Objetivo', {
      ui: part('ui', {
        text: 'PRISMA    {score} / 4',
        x: 11,
        width: 17,
        color: '#fcffad',
        background: '#11344d',
        opacity: 0.9,
      }),
      rules: [rule('score', 'win', 'Todos os cristais recuperados!', '4')],
    }),
  )
  add(camera)
  return p
}
