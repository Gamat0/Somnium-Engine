// SPDX-License-Identifier: MIT
import { project, entity, part, object, vec, validate, problems, id } from '../engine/model'
import type { Entity, Shape, Vec } from '../engine/model'
import code from '../art/components/Rotores.cs'

export function torqueStudy() {
  const p = project('Bancada de torque', '3D', 'torque')
  p.goal = ''
  p.shadows = false
  const s = p.scenes[0]
  s.name = 'Três volantes'
  s.gravity = 0
  s.background = '#08121f'
  s.ambient = '#d9ebff'
  s.power = 1.1
  const [camera, sun] = s.entities
  camera.position = vec(0, 0, 14)
  camera.rotation = vec()
  camera.camera!.projection = 'orthographic'
  camera.camera!.size = 9
  s.editorView = {
    position: vec(0, 0, 14),
    rotation: vec(),
    camera: part('camera', { projection: 'orthographic', size: 11.8 }),
  }
  sun.position = vec(-3.5, 6, 7)
  sun.light = part('light', { type: 'sun', power: 2.35, color: '#fdf4ec', shadows: false })
  const study = { id: id(), name: 'Rotores.cs', code }
  p.scripts.push(study)
  const attach = () => [{ id: id(), script: study.id, enabled: true, values: { impulso: 3.6 } }]
  function insert(e: Entity) {
    s.entities.push(e)
    return e
  }
  const board = insert(entity('Bancada')),
    hud = insert(entity('Comandos e leituras'))
  insert(entity('Controle', { components: attach() }))
  function add(
    name: string,
    parent: Entity,
    pos: Vec,
    scale: Vec,
    color: string,
    shape: Shape = 'box',
    angle = 0,
    unlit = false,
  ) {
    const e = object(name, shape, pos, scale, color, { parent: parent.id })
    e.mesh!.roughness = 0.34
    e.mesh!.metalness = 0.32
    e.mesh!.cast = false
    e.mesh!.unlit = unlit
    e.rotation[2] = angle
    return insert(e)
  }
  function disc(name: string, parent: Entity, r: number, z: number, color: string) {
    const e = add(name, parent, vec(0, 0, z), vec(2 * r, 0.11, 2 * r), color, 'cylinder')
    e.rotation[0] = 90
    return e
  }
  function line(
    name: string,
    parent: Entity,
    x: number,
    y: number,
    z: number,
    w: number,
    h: number,
    color: string,
    ang = 0,
  ) {
    return add(name, parent, vec(x, y, z), vec(w, h, 0.028), color, 'box', ang, true)
  }
  function ui(
    name: string,
    text: string,
    x: number,
    y: number,
    width: number,
    height: number,
    size: number,
    color: string,
    background = '',
    align: 'left' | 'center' | 'right' = 'center',
    button = false,
  ) {
    const e = entity(name, {
      parent: hud.id,
      ui: part('ui', {
        type: button ? 'button' : 'label',
        text,
        x,
        y,
        width,
        height,
        opacity: background ? 1 : 0,
        background: background || '#000000',
        color,
        size,
        align,
      }),
    })
    if (button) e.components = attach()
    return insert(e)
  }
  function polar(r: number, angle: number, z: number) {
    let t = (angle * Math.PI) / 180
    return vec(Math.cos(t) * r, Math.sin(t) * r, z)
  }
  const ice = '#eef6ff',
    muted = '#9cb2c9',
    navy = '#122337',
    dark = '#0a1625'
  line('Rodapé', board, 0, -2.73, -0.36, 14.9, 0.015, '#385069')
  line('Cabeçalho', board, 0, 2.96, -0.36, 14.9, 0.015, '#385069')
  for (const d of [-1, 1]) line('Seção', board, d * 2.495, 0.11, -0.45, 0.012, 5.14, '#1a3249')
  ui('Título', 'Bancada de torque', 26, 7, 47, 8, 36, ice, '', 'left')
  ui(
    'Instruções',
    'Compare o mesmo impulso em três massas diferentes.',
    32,
    12.6,
    59,
    5.3,
    17,
    muted,
    '',
    'left',
  )
  ui('Série', 'SOMNIUM     /     FÍSICA     03', 80.5, 8.4, 34, 6.5, 15, '#76e4d5', '', 'right')
  const colors = ['#46dcca', '#fcba5f', '#a79bff']
  for (let i = 0; i < 3; i++) {
    const x = (i - 1) * 4.98,
      y = 0.31,
      u = 50 + (x * 100) / 16
    const tone = colors[i],
      m = 2 ** i
    const fixed = insert(entity('Escala ' + (i + 1), { position: vec(x, y, -0.1), parent: board.id }))
    disc('Aro externo', fixed, 1.866, -0.32, '#223b54')
    disc('Cubo fixo', fixed, 1.803, -0.23, '#101e30')
    add('Filete', fixed, vec(0, 0, -0.085), vec(3.25, 3.25, 0.52), '#334f6c', 'torus')
    for (let j = 0; j < 48; j++) {
      const a = 90 - j * 7.5
      const major = j % 4 === 0
      const p = polar(1.71, a, -0.042)
      line(
        'Divisão',
        fixed,
        p[0],
        p[1],
        p[2],
        major ? 0.154 : 0.067,
        major ? 0.028 : 0.019,
        j === 0 ? tone : major ? '#94adc7' : '#496580',
        a,
      )
    }
    line('Índice', fixed, 0, 1.92, -0.25, 0.072, 0.1, tone)
    const rotor = insert(
      entity('Rotor ' + i, {
        position: vec(x, y, 0),
        collider: part('collider', {
          type: 'dynamic',
          mass: m,
          shape: 'sphere',
          size: vec(3, 3, 3),
          gravity: 0,
          locks: 7,
          rotationLocks: 3,
          interpolation: 'interpolate',
          angularDamping: 0.12,
          maxAngularVelocity: 14,
        }),
      }),
    )
    add('Volante', rotor, vec(0, 0, 0.08), vec(3.03, 3.03, 1.45), tone, 'torus')
    for (let j = 0; j < 5; j++) {
      const a = 90 + j * 72
      add('Braço', rotor, polar(0.8, a, 0.07), vec(1.17, 0.27, 0.155), j === 0 ? tone : '#47627c', 'box', a)
      add(
        'Friso',
        rotor,
        polar(0.86, a, 0.16),
        vec(0.715, 0.068, 0.035),
        j === 0 ? ice : navy,
        'box',
        a,
        true,
      )
      const p = polar(1.375, a, 0.097)
      add('Contrapeso', rotor, p, vec(0.37, 0.43, 0.175), j === 0 ? ice : tone, 'box', a)
      add('Rebite', rotor, polar(1.37, a, 0.186), vec(0.132, 0.132, 0.115), dark, 'sphere')
    }
    disc('Eixo', rotor, 0.418, 0.17, '#7a91a5')
    disc('Tampa', rotor, 0.337, 0.274, dark)
    disc('Centro', rotor, 0.205, 0.377, tone)
    line('Ranhura', rotor, 0, 0, 0.448, 0.059, 0.25, navy)
    ui('Massa ' + i, m + ' kg', u, 20.8, 15, 5.9, 23, tone)
    ui('Leitura ' + i, '0 °/s', u, 73.1, 24, 7.5, 33, ice)
  }
  ui('Impulso', 'Espaço    + Impulso', 13.25, 86.9, 19.4, 7.6, 17, '#062c31', '#63eadb', 'center', true)
  ui('Inverter', 'V    − Impulso', 32.2, 86.9, 16.5, 7.6, 17, ice, '#223850', 'center', true)
  ui('Frear', 'B    Frear', 49, 86.9, 15, 7.6, 17, ice, '#223850', 'center', true)
  ui('Modo', 'I    Interpolar', 67.65, 86.9, 20.2, 7.6, 17, ice, '#223850', 'center', true)
  ui('Reiniciar', 'R    Reiniciar', 87.6, 86.9, 17.5, 7.6, 17, ice, '#223850', 'center', true)
  ui(
    'Legenda',
    'Impulso angular de 3,6 N·m·s     /     Leituras em graus por segundo     /     Passo fixo de 60 Hz',
    50,
    95.45,
    98,
    4.6,
    15,
    muted,
  )
  const result = validate(p)
  const issues = problems(result)
  if (issues.length) throw new Error(issues.join(','))
  return result
}
