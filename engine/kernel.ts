import bytes from './core.wasm'
import prelude from './api.lua'
import type { Entity, Vec } from './model'
import { colliderOffset, colliderRotation, colliderSupport } from './collider-pose'
import { orientation } from './angular-math'
import { HingeFrames } from './hinge'
import {
  centerOffset,
  defaultMaxLinearVelocity,
  effectiveMass,
  fitCapsule,
  hasPivot,
  maskAngular,
  massProperties,
  materialCombinations,
  shapeCode,
  simulated,
} from './body-access'
import { CollisionFilters, filterCapacity } from './collision-filters'
import type { Input } from './input'
import type { QueryCore } from './query-core'
import type { AnimationCore } from './animation'

type Bridge = (verb: string, text: string, x: number, y: number, z: number) => number
// Identificadores de native/simulation.cpp. O C++ determina a ordem de execução.
export enum Phase {
  Begin = 1,
  Input = 2,
  Controllers = 3,
  Scripts = 4,
  Update = 5,
  Navigation = 6,
  Pack = 7,
  Contacts = 8,
  Score = 9,
  Late = 10,
  Cleanup = 11,
  Camera = 12,
  Transition = 13,
}
export type PhaseHandler = (phase: Phase, frame: number, time: number, contacts: number) => number | void
// O build Windows injeta o hospedeiro x64. Scripts Lua legados mantêm sua VM isolada.
declare const SOMNIUM_WINDOWS_KERNEL: (abi: Core, phase: PhaseHandler) => Core
export const kernelBackend = typeof SOMNIUM_WINDOWS_KERNEL === 'function' ? 'C++ x64' : 'C++ WebAssembly'
const modes = { top: 0, platform: 1, walk: 2, fly: 3, first: 4 }
// Body em native/physics.cpp. Contém 36 floats, 24 doubles, 24 floats da
// dobradiça e um double para o coeficiente de atrito estático.
const bodyStride = 110
const physicsSettingsSize = 6
const spinStart = 18
const angularCapacity = 128
const angularStride = 12
const joints = { fixed: 1, distance: 2, rope: 3, spring: 4, hinge: 5 }
export interface Core extends QueryCore, AnimationCore {
  memory: WebAssembly.Memory
  _initialize(): void
  step_seconds(): number
  clock_advance(accumulator: number, elapsed: number): number
  clock_remainder(): number
  clock_dropped(): number
  simulate(playing: number, pending: number, frame: number, dimensions: number, gravity: number): void
  motion_buffer(): number
  control(
    mode: number,
    axis: number,
    body: number,
    face: number,
    speed: number,
    jumpSpeed: number,
    x: number,
    y: number,
    lift: number,
    jump: number,
  ): void
  camera_look(dx: number, dy: number, sensitivity: number, horizontal: number, vertical: number): void
  camera_first(eye: number): void
  camera_follow(smoothing: number, x: number, y: number, z: number, ox: number, oy: number, oz: number): void
  agent_plan(frame: number, cached: number, distance: number, range: number, stop: number): number
  agent_steer(
    axis: number,
    body: number,
    distance: number,
    stop: number,
    speed: number,
    x: number,
    y: number,
  ): void
  body_buffer(): number
  body_stride(): number
  surface_buffer(): number
  surface_impact(
    index: number,
    nx: number,
    nz: number,
    bounce: number,
    friction: number,
    threshold: number,
  ): number
  angular_buffer(): number
  angular_capacity(): number
  angular_stride(): number
  angular_integrate(count: number, dimensions: number, dt: number): number
  filter_buffer(): number
  filter_capacity(): number
  pair_buffer(): number
  contact_buffer(): number
  physics_settings_buffer(): number
  physics_settings_size(): number
  grid_buffer(): number
  pair_overflow(): number
  route(w: number, h: number, a: number, b: number): number
  physics(n: number, d: number, dt: number, g: number): number
  lua_input(): number
  lua_message(): number
  script_new(): number
  script_close(ptr: number): void
  script_load(ptr: number, helper: number): number
  script_tick(ptr: number, event: number, dt: number): number
}
const module = new WebAssembly.Module(bytes)
const encoder = new TextEncoder(),
  decoder = new TextDecoder()
export class Kernel {
  // Velocidade mínima de aproximação normal para haver restituição.
  bounceThreshold = 0
  gravityX = 0
  gravityZ = 0
  maxTranslationSpeed2D?: number
  // Se definido durante FixedUpdate, já substitui o Y capturado por simulate.
  gravityYOverride?: number
  private physicsInput?: Float32Array
  readonly filters = new CollisionFilters()
  readonly hinges = new HingeFrames()
  private filterData?: Uint32Array
  private angularDelta?: Map<Entity, Vec>
  private a: Core
  private dispatch?: PhaseHandler
  private pose?: Float64Array
  private current: Bridge = () => 0
  private scripts = new Map<string, number>()
  constructor() {
    const wasi: Record<string, WebAssembly.ImportValue> = {}
    for (const imp of WebAssembly.Module.imports(module))
      if (imp.module === 'wasi_snapshot_preview1') wasi[imp.name] = () => 8 // BADF
    wasi.proc_exit = () => {
      throw Error('A máquina Lua parou.')
    }
    wasi.clock_time_get = (_: number, __: bigint, ptr: number) => {
      new DataView(this.a.memory.buffer).setBigUint64(ptr, BigInt(Date.now()) * 1000000n, true)
      return 0
    }
    const phase: PhaseHandler = (id, frame, time, contacts) => {
      if (!this.dispatch) throw Error('Fase fora do passo de simulação.')
      return this.dispatch(id, frame, time, contacts) ?? 0
    }
    this.a = new WebAssembly.Instance(module, {
      wasi_snapshot_preview1: wasi,
      somnium: {
        phase,
        command: (v: number, t: number, x: number, y: number, z: number) => {
          if (![x, y, z].every(Number.isFinite)) return 0
          return this.current(this.read(v, 256), this.read(t, 4096), x, y, z)
        },
      },
    }).exports as unknown as Core
    this.a._initialize()
    if (
      this.a.body_stride?.() !== bodyStride ||
      this.a.angular_stride?.() !== angularStride ||
      this.a.angular_capacity?.() !== angularCapacity ||
      this.a.filter_capacity?.() !== filterCapacity ||
      this.a.physics_settings_size?.() !== physicsSettingsSize
    )
      throw Error('Atualize o núcleo com npm run core.')
    if (typeof SOMNIUM_WINDOWS_KERNEL === 'function') this.a = SOMNIUM_WINDOWS_KERNEL(this.a, phase)
  }
  get queries(): QueryCore {
    return this.a
  }
  get animations(): AnimationCore {
    return this.a
  }
  get stepSeconds() {
    return this.a.step_seconds()
  }
  advance(clock: { accumulator: number; dropped: number }, elapsed: number) {
    const count = this.a.clock_advance(clock.accumulator, elapsed)
    clock.accumulator = this.a.clock_remainder()
    clock.dropped += this.a.clock_dropped()
    return count
  }
  simulate(
    playing: boolean,
    pending: boolean,
    frame: number,
    dimensions: number,
    gravity: number,
    run: PhaseHandler,
  ) {
    if (this.dispatch) throw Error('Passo de simulação já em andamento.')
    this.dispatch = run
    try {
      this.a.simulate(+playing, +pending, frame, dimensions, gravity)
    } finally {
      this.dispatch = undefined
      this.angularDelta = undefined
    }
  }
  private motion(e: Entity) {
    // Reobtenha a vista quando a VM Lua fizer a memória WebAssembly crescer.
    const buffer = this.a.memory.buffer
    if (this.pose?.buffer !== buffer) this.pose = new Float64Array(buffer, this.a.motion_buffer(), 9)
    const data = this.pose
    data.set(e.position)
    data.set(e.rotation, 3)
    if (e.collider) data.set(e.collider.velocity, 6)
    else data.fill(0, 6)
    return data
  }
  private apply(e: Entity, data: Float64Array) {
    for (let k = 0; k < 3; ++k) {
      e.position[k] = data[k]
      e.rotation[k] = data[k + 3]
      if (e.collider) e.collider.velocity[k] = data[k + 6]
    }
  }
  control(e: Entity, input: Input, axis: 1 | 2, grounded: boolean) {
    const c = e.controller!,
      data = this.motion(e)
    this.a.control(
      modes[c.mode],
      axis,
      +!!e.collider,
      +c.face,
      c.speed,
      c.jump,
      input.movement('x'),
      input.movement('y'),
      +input.has('jump') - +input.has('ShiftLeft'),
      +(grounded && input.has('jump', true)),
    )
    this.apply(e, data)
  }
  look(e: Entity, input: Input) {
    const data = this.motion(e)
    this.a.camera_look(
      input.look[0],
      input.look[1],
      e.controller!.sensitivity,
      input.rightStick[0] + (+input.has('KeyL') - +input.has('KeyJ')),
      input.rightStick[1] + (+input.has('KeyK') - +input.has('KeyI')),
    )
    this.apply(e, data)
  }
  firstPerson(camera: Entity, player: Entity) {
    const data = this.motion(player)
    this.a.camera_first(player.controller!.eye)
    for (let k = 0; k < 3; ++k) {
      camera.position[k] = data[k]
      camera.rotation[k] = data[k + 3]
    }
  }
  follow(camera: Entity, target: Entity) {
    const c = camera.camera!,
      data = this.motion(camera)
    this.a.camera_follow(c.smoothing, ...target.position, ...c.offset)
    this.apply(camera, data)
  }
  steer(
    e: Entity,
    target: Entity,
    obstacles: Entity[],
    axis: 1 | 2,
    frame: number,
    distance: number,
    cached?: Vec,
  ): Vec {
    const a = e.agent!
    const plan = this.a.agent_plan(frame, +!!cached, distance, a.range, a.stop)
    const direction: Vec =
      plan === 0 && cached ? cached : plan > 0 ? this.navigate(e, target, obstacles, axis) : [0, 0, 0]
    const data = this.motion(e)
    this.a.agent_steer(axis, +!!e.collider, distance, a.stop, a.speed, direction[0], direction[axis])
    this.apply(e, data)
    return direction
  }
  private read(p: number, max: number) {
    const bytes = new Uint8Array(this.a.memory.buffer, p, Math.min(max, this.a.memory.buffer.byteLength - p))
    const end = bytes.indexOf(0)
    return decoder.decode(end < 0 ? bytes : bytes.subarray(0, end))
  }
  private write(s: string) {
    const bytes = encoder.encode(s)
    if (bytes.length >= 131072 || s.includes('\0')) throw Error('Script muito grande ou inválido.')
    const target = new Uint8Array(this.a.memory.buffer, this.a.lua_input(), bytes.length + 1)
    target.set(bytes)
    target[bytes.length] = 0
  }
  check(code: string) {
    this.write(code)
    const p = this.a.script_new()
    if (!p) throw Error('Memória insuficiente para verificar o script.')
    try {
      if (this.a.script_load(p, 2)) throw Error(this.read(this.a.lua_message(), 1024))
    } finally {
      this.a.script_close(p)
    }
  }
  load(id: string, code: string, fn: Bridge) {
    if (this.scripts.size >= 128) throw Error('Limite de 128 scripts por cena.')
    const p = this.a.script_new()
    if (!p) throw Error('Memória insuficiente para o script.')
    this.scripts.set(id, p)
    this.current = fn
    try {
      for (const [index, src] of [prelude, code].entries()) {
        this.write(src)
        if (this.a.script_load(p, Number(index === 0))) throw Error(this.read(this.a.lua_message(), 1024))
      }
    } catch (err) {
      this.close(id)
      throw err
    }
  }
  tick(id: string, event: number, value: string, dt: number, fn: Bridge) {
    const p = this.scripts.get(id)
    if (!p) return
    this.current = fn
    if (event >= 2) this.write(value)
    if (this.a.script_tick(p, event, dt)) throw Error(this.read(this.a.lua_message(), 1024))
  }
  close(id: string) {
    const p = this.scripts.get(id)
    if (p) {
      this.a.script_close(p)
      this.scripts.delete(id)
    }
  }
  dispose() {
    for (const id of this.scripts.keys()) this.close(id)
    this.bounceThreshold = this.gravityX = this.gravityZ = 0
    this.gravityYOverride = undefined
    this.maxTranslationSpeed2D = undefined
    this.filters.clear()
    this.angularDelta = undefined
    this.current = () => 0
  }
  step(
    objects: Entity[],
    d: number,
    dt: number,
    gravity: number,
    ground: Set<string>,
    pairs: Set<string>,
    record?: import('./contact-frame').ContactFrame['record'],
  ) {
    try {
      if (d === 2 && objects.some((e) => !simulated(e, '2D')))
        objects = objects.filter((e) => simulated(e, '2D'))
      const n = this.a.physics(this.pack(objects, d), d, dt, gravity)
      this.unpack(objects, d, n, ground, pairs, dt, record)
    } finally {
      this.angularDelta = undefined
    }
  }
  // As forças já foram convertidas em variações de velocidade pelo World.
  // A identidade do objeto evita transferir um impulso a outro com o mesmo ID.
  addAngularDelta(e: Entity, delta: Vec) {
    if (!e.active || e.collider?.type !== 'dynamic') return
    if (!delta.every(Number.isFinite)) throw Error('Variação angular inválida.')
    if (!delta[0] && !delta[1] && !delta[2]) return
    const changes = (this.angularDelta ??= new Map())
    const previous = changes.get(e)
    if (previous) {
      for (let i = 0; i < 3; ++i) previous[i] += delta[i]
    } else changes.set(e, [...delta])
  }
  private writeSpin(e: Entity, d: number, offset: Vec, data: Float64Array, j: number, turning = false) {
    const c = e.collider!
    data.fill(0, j, j + 24)
    if (!e.active || (c.type !== 'dynamic' && !(d === 2 && c.type === 'kinematic'))) return
    const mode = d === 2 ? '2D' : '3D'
    let delta = c.type === 'dynamic' ? this.angularDelta?.get(e) : undefined
    data.set(e.rotation, j)
    let locks = c.rotationLocks ?? 0
    let velocity = c.angularVelocity
    if (d === 3 && locks && locks !== 7) {
      // Projete na base principal aqui. A máscara nativa opera nos eixos do
      // mundo e não deve bloquear novamente o resultado da projeção.
      velocity = maskAngular(e, '3D', [
        (velocity?.[0] ?? 0) + (delta?.[0] ?? 0),
        (velocity?.[1] ?? 0) + (delta?.[1] ?? 0),
        (velocity?.[2] ?? 0) + (delta?.[2] ?? 0),
      ])
      delta = undefined
      locks = 0
    }
    for (let k = 0; k < 3; ++k) {
      data[j + 3 + k] = velocity?.[k] ?? 0
      data[j + 9 + k] = delta?.[k] ?? 0
    }
    data[j + 6] = c.type === 'kinematic' || turning ? 0 : (c.angularDamping ?? 0.05)
    data[j + 7] = c.maxAngularVelocity ?? (d === 2 ? -1 : 50)
    data[j + 8] = locks
    const { moments, rotation } = massProperties(e, mode)
    if (c.type === 'dynamic') {
      const mask = c.rotationLocks ?? 0
      for (let k = d === 2 ? 2 : 0; k < 3; ++k) {
        if (moments[k] > 0 && !(mask & (1 << k))) data[j + 12 + k] = 1 / moments[k]
      }
    }
    if (d === 3 && rotation) data.set(orientation(rotation), j + 15)
    else data[j + 18] = 1
    const pivot = hasPivot(e) ? centerOffset(e, mode) : undefined
    for (let k = 0; k < d; ++k) data[j + 19 + k] = offset[k] - (pivot?.[k] ?? 0)
    if (d === 3 && c.solverIterations) {
      data[j + 22] = c.solverIterations
      data[j + 23] = c.solverVelocityIterations ?? 1
    }
  }
  pack(objects: Entity[], d: number, settings?: import('./physics-settings').PhysicsSettings,
    surfaces?: ReadonlyMap<string, Entity>) {
    if (objects.length > 8192) throw Error('Limite de 8192 colisores excedido.')
    const a = this.a,
      data = new Float32Array(a.memory.buffer, a.body_buffer(), objects.length * bodyStride),
      spins = new Float64Array(data.buffer, data.byteOffset, data.length / 2)
    if (this.filterData?.buffer !== a.memory.buffer)
      this.filterData = new Uint32Array(a.memory.buffer, a.filter_buffer(), filterCapacity)
    this.filters.pack(objects, d, this.filterData)
    // PhysicsSettings em native/physics.cpp. Cada passo consome todos os valores.
    if (this.physicsInput?.buffer !== a.memory.buffer)
      this.physicsInput = new Float32Array(a.memory.buffer, a.physics_settings_buffer(), physicsSettingsSize)
    this.physicsInput[0] = this.bounceThreshold
    this.physicsInput[1] = this.gravityX
    this.physicsInput[2] = this.gravityZ
    this.physicsInput[3] = this.gravityYOverride ?? 0
    this.physicsInput[4] = +(this.gravityYOverride !== undefined)
    this.physicsInput[5] =
      d === 2 && this.maxTranslationSpeed2D !== undefined ? Math.max(0.0001, this.maxTranslationSpeed2D) : 0
    let indices: Map<string, number> | undefined
    let i = 0
    for (const e of objects) {
      const c = e.collider!
      const offset = c.offset[0] || c.offset[1] || c.offset[2] ? colliderOffset(e, d) : c.offset
      this.writeSpin(e, d, offset, spins, i / 2 + spinStart, d === 2 && settings?.turning2D(e))
      for (let k = 0; k < 3; k++) {
        data[i + k] = e.position[k] + offset[k]
        data[i + 3 + k] = Math.max(0.001, Math.abs(c.size[k] * e.scale[k]) * 0.5)
        data[i + 6 + k] = c.type === 'static' ? 0 : c.velocity[k]
      }
      const shape = shapeCode(c, d)
      if (shape === 1) {
        const r =
          d === 2 ? Math.min(data[i + 3], data[i + 4]) : Math.min(data[i + 3], data[i + 4], data[i + 5])
        data[i + 3] = data[i + 4] = data[i + 5] = r
      } else if (shape >= 2) fitCapsule(data, i + 3, d, shape - 2)
      data[i + 16] = shape
      data[i + 9] = c.type === 'dynamic' ? 1 / effectiveMass(e, d === 2 ? '2D' : '3D') : 0
      data[i + 10] = c.bounce
      data[i + 11] = settings?.suspendsGravity(e) ? 0 : c.gravity
      // 1 acompanha todo o percurso. 2 usa a pose inicial nos eventos de sensor.
      data[i + 12] = c.sensor && d === 3 && settings?.initialTriggers3D ? 2 : +c.sensor
      data[i + 13] = d === 3 && settings && !settings.detects(e) ? 0 : c.layer
      data[i + 14] = c.mask
      // A saída de apoio é livre na entrada. O sinal distingue o limite
      // 3D (inclusive -0) dos valores 0 e 1 deixados pelo passo anterior.
      // Na integração 2D por alvo, -1 identifica MovePosition e -2 a base estática.
      // A entrada é consumida antes dos contatos. A saída continua sendo 0 ou 1.
      const moving = d === 2 && settings?.moving2D(e)
      data[i + 15] = d === 3 ? -Math.abs(c.maxLinearVelocity ?? defaultMaxLinearVelocity) : 0
      if (d === 2 && this.maxTranslationSpeed2D !== undefined)
        data[i + 15] = c.type === 'static' ? -2 : moving ? -1 : 0
      data[i + 17] = c.friction ?? 0
      spins[i / 2 + 54] = c.staticFriction ?? c.friction ?? 0
      data[i + 18] = moving ? 0 : (c.drag ?? 0)
      data[i + 19] = c.locks ?? 0
      data[i + 29] = c.continuous ? (d === 3 && c.speculative ? 3 : 1) : 0
      data[i + 30] = materialCombinations.indexOf(c.frictionCombine ?? 'default')
      data[i + 31] = materialCombinations.indexOf(c.bounceCombine ?? 'default')
      if (e.rotation[0] || e.rotation[1] || e.rotation[2]) data.set(colliderRotation(e, d), i + 32)
      else {
        data[i + 32] = data[i + 33] = data[i + 34] = 0
        data[i + 35] = 1
      }
      data[i + 20] = 0
      // Um alvo removido ou inativo suspende a junta enquanto estiver ausente.
      const joint = c.joint
      if (joint && c.type === 'dynamic') {
        if (joint.target && !indices) indices = new Map(objects.map((o, n) => [o.id, n + 1]))
        // Terrenos e malhas estáticos não entram na tabela de primitivas. Resolva
        // a junta no mundo sem inserir uma caixa no espaço vazio da superfície.
        const surface = joint.target ? surfaces?.get(joint.target) : undefined
        const target = joint.target && !surface ? indices?.get(joint.target) : 0
        if (target !== undefined) {
          data[i + 20] = joints[joint.kind]
          data[i + 21] = target
          data.set(joint.anchor, i + 22)
          if (surface && joint.kind !== 'hinge') {
            const offset = colliderOffset(surface, d)
            for (let k = 0; k < d; k++) data[i + 22 + k] += surface.position[k] + offset[k]
          }
          // A junta 5 usa o espaço de distance para devolver o impulso angular do motor.
          data[i + 25] = joint.kind === 'hinge' ? 0 : joint.distance
          data[i + 26] = joint.stiffness
          data[i + 27] = joint.damper
          data[i + 28] = +joint.connected
          if (joint.kind === 'hinge') {
            this.hinges.pack(e, target ? objects[target - 1] : surface, joint, d, data, i, !!surface)
          }
        }
      }
      i += bodyStride
    }
    return objects.length
  }
  unpack(
    objects: Entity[],
    d: number,
    n: number,
    ground: Set<string>,
    pairs: Set<string>,
    dt = this.stepSeconds,
    record?: (x: string, y: string, data: Float32Array, offset: number) => void,
  ) {
    this.angularDelta = undefined
    if (n < 0 || !(dt >= 0 && dt <= 0.1)) throw Error('Passo de física inválido')
    const a = this.a,
      data = new Float32Array(a.memory.buffer, a.body_buffer(), objects.length * bodyStride),
      spins = new Float64Array(data.buffer, data.byteOffset, data.length / 2)
    const indices = new Int32Array(a.memory.buffer, a.pair_buffer(), n * 2)
    const details = record && n ? new Float32Array(a.memory.buffer, a.contact_buffer(), n * 16) : null
    ground.clear()
    for (let i = 0; i < objects.length; i++) {
      const e = objects[i],
        c = e.collider!
      if (c.type !== 'static') {
        if (dt > 0 && e.active && (c.type === 'dynamic' || d === 2)) {
          const j = (i * bodyStride) / 2 + spinStart
          // O solucionador já integrou a orientação. A posição transmitida
          // é o centro da forma, portanto desfaça o deslocamento na pose final.
          for (let k = 0; k < 3; ++k) e.rotation[k] = spins[j + k]
          if (c.angularVelocity || spins[j + 3] || spins[j + 4] || spins[j + 5]) {
            const velocity = (c.angularVelocity ??= [0, 0, 0])
            for (let k = 0; k < 3; ++k) velocity[k] = spins[j + 3 + k]
          }
        }
        const offset = c.offset[0] || c.offset[1] || c.offset[2] ? colliderOffset(e, d) : c.offset
        for (let k = 0; k < d; k++) {
          const center = data[i * bodyStride + k]
          // Sem movimento, não introduza deriva na origem ao desfazer
          // um deslocamento rotacionado que o núcleo arredondou para float.
          if (!offset[k] || Math.fround(e.position[k] + offset[k]) !== center)
            e.position[k] = center - offset[k]
          c.velocity[k] = data[i * bodyStride + k + 6]
        }
      }
      if (c.joint?.kind === 'hinge') {
        const row = i * bodyStride
        if (data[row + 20] === 5) this.hinges.unpack(c.joint, data[row + 104], data[row + 25])
        else this.hinges.unpack(c.joint, undefined)
      }
      if (data[i * bodyStride + 15]) ground.add(e.id)
    }
    for (let j = 0; j < indices.length; j += 2) {
      // Várias linhas de um mapa representam um único objeto para os eventos.
      const x = objects[indices[j]].id.split('@', 1)[0],
        y = objects[indices[j + 1]].id.split('@', 1)[0]
      if (x !== y) {
        pairs.add(x < y ? x + ':' + y : y + ':' + x)
        if (details && details[j * 8 + 15]) record!(x, y, details, j * 8)
      }
    }
    if (a.pair_overflow()) throw Error('Muitos contatos no mesmo passo de física.')
  }
  // Só durante a entrega de contatos, com os índices do último lote 3D.
  surfaceImpact(e: Entity, index: number, nx: number, nz: number, bounce: number, friction: number,
    point?: Vec, ny = 1, staticFriction = friction) {
    const a = this.a
    const c = e.collider!
    const result = new Float64Array(a.memory.buffer, a.surface_buffer(), 19)
    // O núcleo terminou o passo. Para o terreno, use a pose no instante da
    // colisão e o ponto real da aresta quando o apoio cobre apenas parte da face.
    const offset = colliderOffset(e, 3)
    const pivot = hasPivot(e) ? centerOffset(e, '3D') : undefined
    result.set(c.velocity)
    result.set(c.angularVelocity ?? [0, 0, 0], 3)
    result.set(colliderRotation(e, 3), 6)
    for (let k = 0; k < 3; ++k) {
      result[10 + k] = offset[k] - (pivot?.[k] ?? 0)
      result[13 + k] = point ? point[k] - e.position[k] - offset[k] : 0
    }
    result[16] = point ? 1 : 0
    result[17] = ny
    result[18] = staticFriction
    if (!a.surface_impact(index, nx, nz, bounce, friction, this.bounceThreshold))
      throw Error('Contato com a superfície inválido.')
    for (let i = 0; i < 3; ++i) c.velocity[i] = result[i]
    if (c.angularVelocity || result[3] || result[4] || result[5]) {
      const spin = (c.angularVelocity ??= [0, 0, 0])
      for (let i = 0; i < 3; ++i) spin[i] = result[i + 3]
    }
  }
  navigate(agent: Entity, target: Entity, obstacles: Entity[], axis: 1 | 2): Vec {
    const a = agent.agent!,
      pos = agent.position,
      goal = target.position
    const cell = a.grid,
      n = Math.min(255, 2 * Math.ceil(a.range / cell) + 3),
      mid = (n - 1) / 2
    const rel = (v: number, i: number) => Math.round((v - pos[i]) / cell) + mid
    const x = rel(goal[0], 0),
      y = rel(goal[axis], axis)
    if (x < 0 || x >= n || y < 0 || y >= n) return [0, 0, 0]
    const grid = new Uint8Array(this.a.memory.buffer, this.a.grid_buffer(), n * n)
    grid.fill(0)
    const self = colliderSupport(agent, axis + 1)
    for (const o of obstacles) {
      const c = o.collider!
      if (c.sensor || o === agent || o === target || c.type === 'dynamic') continue
      const { half, offset } = colliderSupport(o, axis + 1)
      const delta = (k: number) => o.position[k] + offset[k] - pos[k] - self.offset[k]
      if (axis === 2 && Math.abs(delta(1)) >= half[1] + self.half[1] - 0.01) continue
      const limit = (k: number, s: number) => mid + (delta(k) + s * (half[k] + self.half[k] - 0.001)) / cell
      const left = Math.max(0, Math.ceil(limit(0, -1))),
        right = Math.min(n - 1, Math.floor(limit(0, 1)))
      if (right >= left)
        for (
          let j = Math.max(0, Math.ceil(limit(axis, -1)));
          j <= Math.min(n - 1, Math.floor(limit(axis, 1)));
          j++
        )
          grid.fill(1, j * n + left, j * n + right + 1)
    }
    const start = mid * n + mid,
      end = y * n + x
    const dest = this.a.route(n, n, start, end)
    const v: Vec = [0, 0, 0]
    if (dest >= 0) {
      v[0] = dest === end ? goal[0] - pos[0] : ((dest % n) - mid) * cell
      v[axis] = dest === end ? goal[axis] - pos[axis] : (Math.floor(dest / n) - mid) * cell
    }
    return v
  }
}

// Apenas operações síncronas sem estado de cena. Cada World mantém seu próprio Kernel.
export const sharedKernel = new Kernel()
