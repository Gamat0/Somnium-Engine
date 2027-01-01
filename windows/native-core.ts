// SPDX-License-Identifier: MIT
import { createRequire } from 'node:module'
import type { Core, Phase, PhaseHandler } from '../engine/kernel'

// A VM mantém o armazenamento dos projetos e do Lua legado. O módulo nativo
// processa apenas as faixas ativas. Nenhum código do jogo recebe a API do Node.
const enum Block {
  MotionIn,
  MotionOut,
  BodiesIn,
  BodiesOut,
  Contacts,
  Grid,
  Query,
  Keys,
  Sample,
  Filters,
  SpinsIn,
  SpinsOut,
  ContactData,
  PhysicsSettings,
  SurfaceMotion,
  SurfacePose,
}
const pack: Phase = 7,
  contacts: Phase = 8
interface Native extends Omit<Core, 'simulate'> {
  simulate(...args: [...Parameters<Core['simulate']>, PhaseHandler]): void
  transfer(block: Block, view: ArrayBufferView): void
  forward(pitch: number, yaw: number, result: Float64Array): void
}
const library = createRequire(import.meta.url)('./Somnium.Core.node') as { create(): Native }

export function SOMNIUM_WINDOWS_KERNEL(abi: Core, phase: PhaseHandler): Core {
  const api = library.create()
  const stride = abi.body_stride()
  if (
    api.body_stride?.() !== stride ||
    api.angular_stride?.() !== abi.angular_stride() ||
    api.angular_capacity?.() !== abi.angular_capacity() ||
    api.filter_capacity?.() !== abi.filter_capacity() ||
    api.physics_settings_size?.() !== abi.physics_settings_size() ||
    api.animation_capacity() !== abi.animation_capacity() ||
    api.step_seconds() !== abi.step_seconds()
  )
    throw Error('Versão do núcleo nativo incompatível com o projeto.')
  const body = abi.body_buffer(),
    spins = abi.angular_buffer(),
    filters = abi.filter_buffer(),
    pairs = abi.pair_buffer(),
    contactData = abi.contact_buffer(),
    settings = abi.physics_settings_buffer(),
    grid = abi.grid_buffer()
  const look = abi.query_forward(0, 0),
    query = abi.query_buffer(),
    pose = abi.motion_buffer()
  const keys = abi.animation_keys(),
    sample = abi.animation_result()
  const memory = abi.memory
  const motion = () => new Float64Array(memory.buffer, pose, 9)
  const updateMotion =
    (key: 'control' | 'camera_look' | 'camera_first' | 'camera_follow' | 'agent_steer') =>
    (...args: number[]) => {
      const data = motion()
      api.transfer(Block.MotionIn, data)
      ;(api[key] as (...args: number[]) => void)(...args)
      api.transfer(Block.MotionOut, data)
    }
  let physicsInput: Float32Array | undefined
  function send(n: number) {
    if (n < 0 || n > 8192 || !Number.isInteger(n)) throw Error('Quantidade inválida de corpos.')
    api.transfer(Block.BodiesIn, new Float32Array(memory.buffer, body, n * stride))
    const words = new Uint32Array(memory.buffer, filters, 1)[0]
    if (words) api.transfer(Block.Filters, new Uint32Array(memory.buffer, filters, words))
    if (physicsInput?.buffer !== memory.buffer)
      physicsInput = new Float32Array(memory.buffer, settings, abi.physics_settings_size())
    api.transfer(Block.PhysicsSettings, physicsInput)
    physicsInput.fill(0)
  }
  function receive(n: number, found: number) {
    if (found < 0 || found > 32768) throw Error('Passo de física inválido.')
    api.transfer(Block.BodiesOut, new Float32Array(memory.buffer, body, n * stride))
    api.transfer(Block.Contacts, new Int32Array(memory.buffer, pairs, found * 2))
    if (found) api.transfer(Block.ContactData, new Float32Array(memory.buffer, contactData, found * 16))
  }
  let count = 0
  const dispatch: PhaseHandler = (id, frame, time, total) => {
    if (id === contacts) receive(count, total)
    const result = phase(id, frame, time, total) ?? 0
    if (id === pack) {
      count = result
      send(count)
    }
    return result
  }
  const readSample = () => api.transfer(Block.Sample, new Float64Array(memory.buffer, sample, 14))
  return {
    ...abi,
    step_seconds: () => api.step_seconds(),
    clock_advance: (a, b) => api.clock_advance(a, b),
    clock_remainder: () => api.clock_remainder(),
    clock_dropped: () => api.clock_dropped(),
    control: updateMotion('control'),
    camera_look: updateMotion('camera_look'),
    camera_first: updateMotion('camera_first'),
    camera_follow: updateMotion('camera_follow'),
    agent_steer: updateMotion('agent_steer'),
    agent_plan: (...args) => api.agent_plan(...args),
    pair_overflow: () => api.pair_overflow(),
    surface_impact(...args) {
      api.transfer(Block.SurfacePose, new Float64Array(memory.buffer, abi.surface_buffer(), 19))
      if (!api.surface_impact(...args)) return 0
      api.transfer(Block.SurfaceMotion, new Float64Array(memory.buffer, abi.surface_buffer(), 6))
      return 1
    },
    angular_integrate(count, d, dt) {
      if (count < 0 || count > abi.angular_capacity() || !Number.isInteger(count)) return 0
      const data = new Float64Array(memory.buffer, spins, count * abi.angular_stride())
      api.transfer(Block.SpinsIn, data)
      if (!api.angular_integrate(count, d, dt)) return 0
      api.transfer(Block.SpinsOut, data)
      return 1
    },
    simulate: (...args) => api.simulate(...args, dispatch),
    physics(n, d, dt, g) {
      send(n)
      const found = api.physics(n, d, dt, g)
      receive(n, found)
      return found
    },
    route(w, h, a, b) {
      if (w < 1 || h < 1 || w > 256 || h > 256) return -1
      api.transfer(Block.Grid, new Uint8Array(memory.buffer, grid, w * h))
      return api.route(w, h, a, b)
    },
    query_begin: (...args) => api.query_begin(...args),
    query_rotation: (...args) => api.query_rotation(...args),
    query_capsule: (...args) => api.query_capsule(...args),
    query_box: (...args) => api.query_box(...args),
    query_test: (...args) => api.query_test(...args),
    query_buffer() {
      api.transfer(Block.Query, new Float64Array(memory.buffer, query, 7))
      return query
    },
    query_forward(pitch, yaw) {
      api.forward(pitch, yaw, new Float64Array(memory.buffer, look, 3))
      return look
    },
    animation_cursor(...args) {
      api.animation_cursor(...args)
      readSample()
    },
    animation_sample(start, n, ...args) {
      if (start < 0 || n < 0 || start + n > api.animation_capacity()) return -1
      api.transfer(Block.Keys, new Float64Array(memory.buffer, keys + start * 32, n * 4))
      const mask = api.animation_sample(0, n, ...args)
      readSample()
      return mask
    },
  }
}
