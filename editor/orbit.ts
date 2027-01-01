// SPDX-License-Identifier: MIT
import { entity, part, id, scene, vec } from '../engine/model'
import type { Asset, CSharpComponent, Project, Vec } from '../engine/model'
import cosmos from '../build/art/cosmos.png'
import ship from '../build/art/ship.png'
import drone from '../build/art/drone.png'
import Entrada from '../art/orbit/Entrada.cs'
import Piloto from '../art/orbit/Piloto.cs'
import Ondas from '../art/orbit/Ondas.cs'
import Pulso from '../art/orbit/Pulso.cs'
import Sonda from '../art/orbit/Sonda.cs'

const sources = { Entrada, Piloto, Ondas, Pulso, Sonda }

// O projeto inclui os cinco arquivos .cs editáveis, com os mesmos vínculos criados pelo Inspetor.
export function orbit(p: Project) {
  const title = p.scenes[0],
    game = scene('Setor 7', '2D')
  title.name = 'Entrada'
  p.scenes.push(game)
  function component(name: keyof typeof sources): CSharpComponent[] {
    const script = id()
    p.scripts.push({ id: script, name: name + '.cs', code: sources[name] })
    return [{ id: id(), script, enabled: true, values: {} }]
  }
  const art = (name: string, data: string): Asset => ({ id: id(), name, kind: 'image', data })
  const bg = art('Órbita.png', cosmos),
    craft = art('Piloto.png', ship),
    enemy = art('Sonda.png', drone)
  p.assets.push(bg, craft, enemy)
  const sprite = (name: string, asset: Asset, position: Vec, scale: Vec) =>
    entity(name, {
      position,
      scale,
      mesh: part('mesh', { shape: 'sprite', asset: asset.id, color: '#ffffff', unlit: true, cast: false }),
    })
  const label = (name: string, text: string, x: number, y: number, size: number, width: number) =>
    entity(name, {
      ui: part('ui', { text, x, y, width, size, height: 14, opacity: 0, align: 'left' }),
    })
  const space = () => sprite('Galáxia', bg, vec(0, 0, -4), vec(160 / 9, 10, 1))
  const dust = () =>
    entity('Poeira estelar', {
      position: vec(0, 4, -1),
      particles: part('particles', {
        color: '#ffe3fe',
        end: '#a0ebff',
        velocity: vec(0, -2, 0),
        size: 0.025,
        count: 155,
        lifetime: 7,
        spread: 18,
      }),
    })

  const btn = entity('Começar', {
    ui: part('ui', {
      type: 'button',
      text: 'Iniciar missão     →',
      x: 19,
      y: 69,
      width: 20,
      height: 9,
      background: '#f6c0a4',
      color: '#281836',
      opacity: 1,
      size: 22,
    }),
    components: component('Entrada'),
  })
  const menuShip = sprite('Nave', craft, vec(3.5, -1, 1), vec(2.4, 2.7, 1))
  menuShip.rotation[2] = -27
  menuShip.animator = part('animator', {
    duration: 1.85,
    loop: true,
    pingpong: true,
    keys: [
      { time: 0, track: 'y', value: -1, ease: 'smooth' },
      { time: 1.85, track: 'y', value: -0.4, ease: 'smooth' },
    ],
  })
  title.entities.push(
    space(),
    dust(),
    menuShip,
    label('Marca', 'S O M N I U M    /    A R C A D E', 28, 23, 19, 40),
    label('Título', 'ÓRBITA ZERO', 36, 36, 81, 56),
    label('Missão', 'Intercepte {meta} sondas antes que atravessem o setor.', 36, 47, 24, 56),
    label('Controles', 'A / D   Mover      ·      Espaço   Disparar', 34, 54, 18, 52),
    label('Placar', 'Recorde    {best}', 22, 81, 18, 28),
    btn,
  )

  const hero = sprite('Piloto', craft, vec(0, -3.65, 1), vec(1.15, 1.24, 1))
  hero.tag = 'player'
  hero.controller = part('controller', { mode: 'platform', speed: 7.5, jump: 0 })
  hero.collider = part('collider', {
    type: 'dynamic',
    shape: 'sphere',
    size: vec(0.7, 0.7, 1),
    layer: 1,
    mask: 4,
  })
  hero.sound = part('sound', { tone: 'tap', volume: 0.27 })
  hero.components = component('Piloto')
  const waves = entity('Ondas', { components: component('Ondas') })
  game.entities.push(
    space(),
    dust(),
    hero,
    waves,
    label('Contagem', 'Sondas    {score} / {meta}', 15, 7, 24, 26),
    label('Vidas', 'Escudo   {health}', 92, 7, 24, 16),
  )

  const pulse = entity('Pulso', {
    tag: 'disparo',
    position: vec(0, 0, 1),
    scale: vec(0.125, 0.45, 1),
    mesh: part('mesh', { shape: 'plane', color: '#a8fbff', unlit: true }),
    collider: part('collider', {
      type: 'kinematic',
      layer: 2,
      mask: 4,
      sensor: true,
      velocity: vec(0, 11, 0),
    }),
    particles: part('particles', {
      size: 0.03,
      lifetime: 0.07,
      spread: 0.32,
      count: 5,
      velocity: vec(0, -6, 0),
    }),
    components: component('Pulso'),
  })
  const bot = sprite('Sonda', enemy, vec(), vec(1.1, 1, 1))
  bot.collider = part('collider', {
    type: 'kinematic',
    layer: 4,
    mask: 3,
    sensor: true,
    velocity: vec(0, -2.05, 0),
    size: vec(0.92, 0.75, 1),
  })
  bot.sound = part('sound', { tone: 'chime', volume: 0.34 })
  bot.components = component('Sonda')
  p.prefabs.push({ id: id(), name: 'Pulso', entities: [pulse] }, { id: id(), name: 'Sonda', entities: [bot] })
  return p
}
