// SPDX-License-Identifier: MIT
import { entity, id, object, part, problems, project, validate, vec } from '../engine/model'
import type { Entity, Shape, Vec } from '../engine/model'
import code from '../art/components/Oficina.cs'

export function pendulumStudy() {
  const p = project('Oficina de luz e movimento', '3D', 'pendulum')
  p.goal = ''
  const s = p.scenes[0]
  s.name = 'Pêndulos'
  s.background = '#0c1623'
  s.gravity = -9.81
  s.ambient = '#b2d9ff'
  s.power = 0.72
  const [camera, sun] = s.entities
  camera.position = vec(0, 2.8, 15)
  camera.rotation = vec(-7, 0, 0)
  camera.camera = part('camera', { projection: 'orthographic', size: 8.1 })
  s.editorView = { position: [...camera.position], rotation: [...camera.rotation], camera: { ...camera.camera } }
  sun.position = vec(-4, 10, 6)
  sun.light = part('light', { type: 'sun', color: '#fff1d9', power: 0.84, shadows: false })
  function add(e: Entity) {
    s.entities.push(e)
    return e
  }
  function piece(name: string, shape: Shape, at: Vec, size: Vec, color: string, parent?: Entity, angle = 0) {
    const e = object(name, shape, at, size, color, { parent: parent?.id ?? '', rotation: vec(0, 0, angle) })
    Object.assign(e.mesh!, { roughness: 0.43, metalness: 0.16 })
    return add(e)
  }
  function disc(name: string, at: Vec, radius: number, depth: number, color: string, parent?: Entity) {
    const e = piece(name, 'cylinder', at, vec(radius * 2, depth, radius * 2), color, parent)
    e.rotation[0] = 90
    return e
  }
  const ink = '#182535', steel = '#536679', gold = '#ffad44', mint = '#4ce5dc', bone = '#f7eac9'
  const frame = add(entity('Estrutura'))
  piece('Painel', 'box', vec(0, 1, -1.22), vec(11, 5.4, 0.4), '#293d52', frame)
  piece('Travessa', 'box', vec(0, 3.66, -1), vec(11.25, 0.17, 0.8), steel, frame)
  for (const side of [-1, 1]) {
    piece('Montante', 'box', vec(side * 5.4, 1.03, -0.85), vec(0.18, 5.31, 0.8), ink, frame)
    piece('Acabamento', 'box', vec(side * 5.4, 1.03, -0.43), vec(0.05, 5.15, 0.025), steel, frame)
    for (const y of [-1.17, 3.22]) disc('Parafuso', vec(side * 5.03, y, -0.94), 0.085, 0.16, steel, frame)
  }
  const floor = piece('Base com malha estática', 'box', vec(0, -1.72, 0), vec(11.4, 0.34, 3.6), '#344b5f')
  floor.collider = part('collider', {
    friction: 0.3, staticFriction: 0.6,
    triangleMesh: {
      vertices: [vec(-0.5, 0.5, -0.5), vec(-0.5, 0.5, 0.5), vec(0.5, 0.5, 0.5), vec(0.5, 0.5, -0.5)],
      indices: [0, 1, 2, 0, 2, 3],
    },
  })
  piece('Friso', 'box', vec(0, -1.7, 1.81), vec(11.1, 0.042, 0.04), '#8fa7b9', frame)
  for (const side of [-1, 1]) {
    const x = side * 2.58, tone = side < 0 ? gold : mint, drive = side < 0
    const dial = add(entity(drive ? 'Escala do motor' : 'Escala da mola', { position: vec(x, 2.55, -0.97), parent: frame.id }))
    disc('Mancal', vec(0, 0, 0.5), 0.29, 1.2, ink, dial)
    for (let i = -9; i <= 9; i++) {
      const a = (i * Math.PI) / 36
      const mark = piece('Marca', 'box', vec(3.36 * Math.sin(a), -3.36 * Math.cos(a), 0.02),
        vec(i % 2 ? 0.032 : 0.059, i % 2 ? 0.12 : 0.24, 0.03), i % 2 ? steel : tone, dial, i * 5)
      mark.mesh!.cast = false
    }
    const anchor = vec(x, 2.55, 0)
    const pendulum = add(entity(drive ? 'Pêndulo a motor' : 'Pêndulo com mola', {
      position: [...anchor],
      collider: part('collider', {
        type: 'dynamic', mass: 1, gravity: drive ? 1 : 0, angularDamping: 0.12,
        size: vec(0.42, 3, 0.38), offset: vec(0, -1.5, 0), continuous: true, interpolation: 'interpolate',
        joint: {
          kind: 'hinge', target: '', anchor, pivot: vec(), axis: vec(0, 0, 1), connected: false,
          distance: 0, stiffness: 0, damper: 0, limits: true, minAngle: -44, maxAngle: 44,
          motor: drive, motorSpeed: 48, motorTorque: 90, spring: !drive, springStrength: 26,
          springDamper: 6.2, springTarget: -32, useAcceleration: true,
        },
      }),
    }))
    piece('Haste', 'box', vec(0, -1.26, 0), vec(0.18, 2.58, 0.18), bone, pendulum)
    piece('Canal', 'box', vec(0, -1.26, 0.1), vec(0.065, 1.96, 0.04), tone, pendulum)
    for (const [y, r] of [[0, 0.27], [-2.55, 0.52]]) {
      disc('Aro', vec(0, y, 0), r, 0.34, tone, pendulum)
      disc('Miolo', vec(0, y, 0.18), r * 0.76, 0.09, ink, pendulum)
      disc('Pino', vec(0, y, 0.24), r * 0.36, 0.11, tone, pendulum)
    }
    for (const i of [-1, 1])
      piece('Pé', 'box', vec(x + i * 1.76, -1.98, 0), vec(0.8, 0.23, 2.38), ink, frame)
  }
  const ball = piece('Esfera sobre a malha', 'sphere', vec(0, 1.8, 0.5), vec(0.58, 0.58, 0.58), bone)
  ball.collider = part('collider', { type: 'dynamic', shape: 'sphere', gravity: 1, bounce: 0.68, continuous: true })
  add(entity('Holofote âmbar', { position: vec(-3.7, 3.7, 4.1), rotation: vec(-24, -12, 0),
    light: part('light', { type: 'spot', color: '#ffe3b2', power: 51, range: 11, spotAngle: 78, penumbra: 0.56, shadows: true }) }))
  add(entity('Luz azul', { position: vec(3.78, 3.32, 3.1),
    light: part('light', { type: 'point', color: '#a3e5ff', power: 30, range: 9, shadows: true }) }))
  const script = { id: id(), name: 'Oficina.cs', code }
  p.scripts.push(script)
  add(entity('Comandos', { components: [{ id: id(), script: script.id, enabled: true, values: {} }] }))
  function label(name: string, text: string, x: number, y: number, width: number, size: number,
    align: 'left' | 'center' | 'right', color: string) {
    add(entity(name, { ui: part('ui', { type: 'label', text, x, y, width, height: 7, size, color, opacity: 0, align }) }))
  }
  label('Título', 'Oficina de luz e movimento', 26, 6, 44, 28, 'left', '#f7eac9')
  label('Leitura', 'Motor ligado', 72, 6, 48, 18, 'right', '#95e9df')
  label('Tecla do motor', 'ESPAÇO   ·   Alternar motor', 23, 94, 30, 18, 'center', '#ffd097')
  label('Tecla das bordas', 'L   ·   Bordas da sombra', 50, 94, 26, 18, 'center', '#e1eaf4')
  label('Tecla da força', 'S   ·   Intensidade', 77, 94, 26, 18, 'center', '#95e9df')
  const checked = validate(p)
  const issues = problems(checked)
  if (issues.length) throw Error(issues.join('\n'))
  return checked
}
