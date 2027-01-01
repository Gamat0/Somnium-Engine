// SPDX-License-Identifier: MIT
import { entity, id, object, part, problems, project, validate, vec } from '../engine/model'
import type { Project, Shape, Vec } from '../engine/model'
import profiles from '../art/components/Perfis.cs'
import impacts from '../art/components/Impacto.cs'
import { orbitStudy } from './orbit-study'
export { torqueStudy } from './torque-study'
export { pendulumStudy } from './pendulum-study'

function check(p: Project) {
  const result = validate(p)
  const issues = problems(result)
  if (issues.length) throw Error(issues.join('\n'))
  return result
}

// Monta as cenas e os materiais editáveis do Laboratório de luz.
export function pipelineStudy(data: unknown) {
  const p = validate(data)
  p.goal =
    '1 Materiais  •  2 URP  •  3 HDRP  •  4 Órbita  •  M Emissão  •  C Cor  •  V Volume  •  H Exposição  •  T Cinema'
  const script = { id: id(), name: 'Perfis.cs', code: profiles }
  p.scripts.push(script)
  for (const s of p.scenes) {
    // Esta amostra foi convertida antes da associação de volumes com objetos.
    for (const volume of s.volumes ?? []) {
      const owner = s.entities.find((e) => e.name === volume.name)
      if (owner) volume.owner = owner.id
    }
    s.entities.unshift(
      entity('Comparar perfis', { components: [{ id: id(), script: script.id, enabled: true, values: {} }] }),
    )
    // Reservar a faixa inferior para a legenda e as teclas sem tocar nos materiais importados.
    const camera = s.entities.find((e) => e.id === s.camera)!
    camera.rotation = vec(-9.8, 0, 0)
    camera.camera!.fov = 39
    s.background = '#26394c'
    for (const mesh of s.entities.filter((e) => e.mesh)) {
      const top = mesh.position[1] > 0
      const title = mesh.name.replace('-', '  ·  ').replace('SimpleLit', 'Simple Lit')
      const x = 50 + mesh.position[0] * (top ? 8 : 7.65)
      s.entities.push(
        entity('Legenda ' + mesh.name, {
          ui: part('ui', {
            type: 'label',
            text: title,
            x,
            y: top ? 42 : 76,
            size: 17,
            width: 16,
            height: 4.5,
            color: '#edfbff',
            background: '#0b1c2b',
            opacity: 0.87,
            align: 'center',
          }),
        }),
      )
    }
  }
  orbitStudy(p, script.id)
  return check(p)
}

export function impactStudy() {
  const p = project('Laboratório de impactos', '3D')
  p.goal =
    'Espaço   Disparar    •    I   Alternar parede azul    •    R   Repor    •    O traço claro prevê a parada'
  const s = p.scenes[0]
  s.name = 'Túnel de impacto'
  s.gravity = 0
  s.background = '#091528'
  s.ambient = '#c9e1ff'
  s.power = 1.4
  const [camera, sun] = s.entities
  camera.position = vec(0, 1.6, 15)
  camera.rotation = vec(-7.6, 0, 0)
  camera.camera!.fov = 34
  s.editorView = {
    position: vec(0, 1.6, 15),
    rotation: vec(-7.6, 0, 0),
    camera: part('camera', { projection: 'perspective', fov: 43 }),
  }
  sun.position = vec(-5, 8, 6)
  sun.light = part('light', { type: 'sun', color: '#fff6ee', power: 2, shadows: true })
  const study = { id: id(), name: 'Impacto.cs', code: impacts }
  p.scripts.push(study)
  const decor = entity('Bancada')
  s.entities.push(decor)
  function add(
    name: string,
    pos: Vec,
    size: Vec,
    color: string,
    shape: Shape = 'box',
    glow = false,
    physical = false,
  ) {
    const o = object(name, shape, pos, size, color, { parent: physical ? '' : decor.id })
    o.mesh!.roughness = 0.38
    o.mesh!.metalness = 0.2
    if (glow) {
      o.mesh!.emission = color
      o.mesh!.cast = false
    }
    s.entities.push(o)
    return o
  }
  const navy = '#0b2039',
    slate = '#26435b',
    white = '#bfdbe9'
  // Sem colisor. O script reposiciona a marca pelo centro da cápsula azul.
  add('Parada prevista', vec(-0.27, 0, 0), vec(0.044, 1.28, 0.035), '#c5faff', 'box', true)
  add('Chassi', vec(0, 0, -1.02), vec(14.62, 7.06, 0.52), slate)
  add('Face', vec(0, 0, -0.75), vec(14.42, 6.85, 0.12), navy)
  for (const sign of [-1, 1]) {
    add('Linha de contorno', vec(0, sign * 3.29, -0.635), vec(14, 0.034, 0.055), white)
    for (const x of [-6.96, 6.96])
      add('Rebite', vec(x, sign * 3.12, -0.53), vec(0.16, 0.16, 0.16), white, 'sphere')
  }
  for (let i = 0; i < 3; i++) {
    const n = i + 1,
      y = (1 - i) * 2.11
    const color = ['#ff6038', '#12caff', '#3cffad'][i]
    const label = ['coral', 'azul', 'verde'][i]
    const shot = add('Cápsula ' + label, vec(-5.8, y, 0), vec(0.46, 1.02, 0.46), color, 'capsule', true, true)
    shot.collider = part('collider', {
      type: 'dynamic',
      shape: 'capsule',
      capsuleAxis: 'y',
      continuous: i > 0,
      drag: 0,
      gravity: 0,
      bounce: 0,
    })
    shot.components = [{ id: id(), script: study.id, enabled: true, values: { velocidade: 1200 } }]
    // O deslocamento livre em 1/60 s é 20. A barreira mede 0,08.
    const sensor = add('Sensor ' + n, vec(-2, y, 0), vec(0.087, 1.28, 0.76), '#425775', 'box', false, true)
    sensor.collider = part('collider', { sensor: true })
    const wall = add('Parede ' + n, vec(0, y, 0), vec(0.08, 1.35, 0.85), white, 'box', false, true)
    wall.collider = part('collider', { bounce: i === 2 ? 0.72 : 0, bounceCombine: 'maximum' })
    for (const [x, w] of [
      [-6.35, 0.18],
      [5, 2],
    ]) {
      const block = add(
        (x < 0 ? 'Retorno ' : 'Coletor ') + n,
        vec(x, y, 0),
        vec(w, 1.36, 0.75),
        slate,
        'box',
        false,
        true,
      )
      block.collider = part('collider', { bounce: 0 })
    }
    add('Trilho ' + n, vec(-0.4, y, -0.545), vec(12.7, 1.65, 0.24), '#183755')
    add('Faixa ' + n, vec(-1.24, y, -0.393), vec(10.5, 0.042, 0.05), color, 'box', true)
    for (let k = 0; k < 23; k++) {
      const x = -5.75 + k * 0.445
      add(
        'Graduação',
        vec(x, y - 0.622, -0.39),
        vec(0.034, k % 5 === 0 ? 0.245 : 0.126, 0.09),
        k % 5 === 0 ? white : '#6588a8',
      )
    }
    for (let k = 0; k < 5; k++) {
      const band = add(
        'Amortecedor',
        vec(4.35 + 0.33 * k, y, 0.4),
        vec(0.14, 1.12, 0.06),
        k % 2 ? navy : color,
      )
      band.rotation = vec(0, 0, -13)
    }
    for (let k = 0; k < n; k++)
      add(
        'Pista ' + n,
        vec(6.48 + 0.255 * (k - i * 0.5), y, -0.33),
        vec(0.085, 0.75, 0.035),
        color,
        'box',
        true,
      )
    for (const x of [-2, 0])
      for (const d of [-1, 1]) add('Batente', vec(x, y + d * 0.72, 0.08), vec(0.34, 0.123, 1.05), white)
    for (let k = 0; k < 3; k++)
      for (const d of [-1, 1]) {
        const chev = add(
          'Sentido',
          vec(-4.36 + 0.4 * k, y + d * 0.122, -0.33),
          vec(0.11, 0.35, 0.08),
          color,
          'box',
          true,
        )
        chev.rotation = vec(0, 0, d * 40)
      }
  }
  return check(p)
}
