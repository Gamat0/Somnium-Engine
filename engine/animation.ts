// SPDX-License-Identifier: MIT
import { sharedKernel } from './kernel'
import { tracks } from './model'
import type { Entity, Track } from './model'

type Clip = NonNullable<Entity['animator']>
const curves = ['linear', 'smooth', 'step'] as const

// Contrato de native/animation.cpp. Cada Key ocupa quatro doubles. O resultado
// começa por tempo, sentido e término, seguidos de um valor por trilha.
export interface AnimationCore {
  memory: WebAssembly.Memory
  animation_keys(): number
  animation_capacity(): number
  animation_result(): number
  animation_cursor(time: number, duration: number, loop: number, pingpong: number): void
  animation_sample(
    start: number,
    count: number,
    time: number,
    duration: number,
    loop: number,
    pingpong: number,
  ): number
}

class Bank {
  readonly keys: Float64Array
  readonly result: Float64Array
  private next = 0
  private clips = new WeakMap<Clip['keys'], { start: number; count: number; frozen: boolean }>()
  constructor(core: AnimationCore) {
    this.keys = new Float64Array(core.memory.buffer, core.animation_keys(), core.animation_capacity() * 4)
    this.result = new Float64Array(core.memory.buffer, core.animation_result(), 3 + tracks.length)
  }

  // A região de chaves é limitada e reutilizável. A troca de cena ou uma
  // edição não mantém referências fortes aos clipes que saíram de uso.
  store(keys: Clip['keys']) {
    let block = this.clips.get(keys)
    if (!block || block.count !== keys.length) {
      if (keys.length * 4 > this.keys.length) throw Error('O clipe excede a capacidade de animação.')
      if ((this.next + keys.length) * 4 > this.keys.length) {
        this.clips = new WeakMap()
        this.next = 0
      }
      block = {
        start: this.next,
        count: keys.length,
        frozen: Object.isFrozen(keys) && keys.every(Object.isFrozen),
      }
      this.clips.set(keys, block)
      this.next += keys.length
    } else if (block.frozen) return block.start

    // A simulação também aceita objetos mutáveis. Detecte edições locais sem
    // reenviar nem ordenar as demais chaves a cada quadro.
    const data = this.keys
    for (let j = 0, i = block.start * 4; j < keys.length; j++, i += 4) {
      const key = keys[j]
      if (
        data[i] === key.time &&
        data[i + 1] === key.value &&
        tracks[data[i + 2]] === key.track &&
        curves[data[i + 3]] === key.ease
      )
        continue
      data[i] = key.time
      data[i + 1] = key.value
      data[i + 2] = tracks.indexOf(key.track)
      data[i + 3] = curves.indexOf(key.ease)
    }
    return block.start
  }
}
const banks = new WeakMap<AnimationCore, Bank>()
function bank(core: AnimationCore) {
  let b = banks.get(core)
  // Se a memória WebAssembly crescer, as vistas antigas ficam inválidas.
  if (b?.keys.buffer !== core.memory.buffer) banks.set(core, (b = new Bank(core)))
  return b
}

const index = (k: string) => 'xyz'.indexOf(k.slice(-1))
export function read(e: Entity, k: Track) {
  if (k === 'opacity') return e.mesh?.opacity ?? 1
  if (k === 'intensity') return e.light?.power ?? 0
  const v = k[0] === 's' ? e.scale : k[0] === 'r' ? e.rotation : e.position
  return v[index(k)]
}
export function write(e: Entity, k: Track, value: number) {
  if (!Number.isFinite(value)) return
  if (k === 'opacity') {
    if (e.mesh) e.mesh.opacity = Math.max(0, Math.min(1, value))
    return
  }
  if (k === 'intensity') {
    if (e.light) e.light.power = Math.max(0, value)
    return
  }
  const v = k[0] === 's' ? e.scale : k[0] === 'r' ? e.rotation : e.position
  v[index(k)] = value
}
function evaluate(e: Entity, time: number, playing: boolean, core: AnimationCore, clip = e.animator) {
  if (!clip) return false
  const b = bank(core)
  const mask = core.animation_sample(
    b.store(clip.keys),
    clip.keys.length,
    time,
    clip.duration,
    +(playing && clip.loop),
    +(playing && clip.pingpong),
  )
  if (mask < 0) throw Error('Clipe de animação inválido.')
  for (let i = 0; i < tracks.length; ++i) if (mask & (1 << i)) write(e, tracks[i], b.result[i + 3])
  return !!b.result[2]
}

export function sample(e: Entity, time: number) {
  evaluate(e, time, false, sharedKernel.animations)
}
export function animate(e: Entity, time: number, core = sharedKernel.animations, clip = e.animator) {
  return evaluate(e, time, true, core, clip)
}
export function clipCursor(elapsed: number, clip: Clip) {
  const core = sharedKernel.animations
  core.animation_cursor(elapsed, clip.duration, +clip.loop, +clip.pingpong)
  const result = bank(core).result
  return { time: result[0], reverse: !!result[1], ended: !!result[2] }
}

// A prévia só precisa copiar as propriedades que write pode alterar.
export function previewFrame(e: Entity, time: number) {
  const frame: Entity = {
    ...e,
    position: [...e.position],
    rotation: [...e.rotation],
    scale: [...e.scale],
    mesh: e.mesh && { ...e.mesh },
    light: e.light && { ...e.light },
  }
  sample(frame, time)
  return frame
}
