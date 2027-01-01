// SPDX-License-Identifier: MIT
// Uma VM por sessão C#. O editor pode encerrar este Worker mesmo se um Update travar.
import { World } from './world'
import { renderEntity } from './material-runtime'
import { attachClips } from './model-clips'
import type { ClipCatalog } from './model-clips'
import type { Entity, Project, Scene, LiveEntity } from './model'
import type { BuiltScripts } from './managed'
import type { Inputs, ManagedApi, Call, PlayerEvent, RemoteFrame } from './managed-api'

declare function somniumNet(runtime: string, compiler: string, call: Call): Promise<ManagedApi>

let vm: ManagedApi
let world: World
let previous: Scene | undefined
let items: Entity[] = []
let labels: string[] = []
let events: PlayerEvent[] = []
const command: Call = (...args) => world.managedCall(...args)
function event(e: PlayerEvent) {
  if (events.length < 500) events.push(e)
}

interface Start {
  project: Project
  modelClips?: ClipCatalog
  scene: string
  scripts: BuiltScripts
  language: string
  saves: [string, number][]
  playerPrefs?: string
}
function start(input: Start) {
  attachClips(input.project, input.modelClips)
  const store = new Map(input.saves)
  world = new World(input.project, input.scene, {
    playerPrefs: input.playerPrefs,
    language: input.language,
    log: (text, error) => event({ kind: 'log', text, error }),
    sound: (source) => event({ kind: 'sound', source: structuredClone(source) }),
    stopSound: (id, loopsOnly) => event({ kind: 'stop', id, loopsOnly }),
    read: (key) => store.get(key) ?? 0,
    save: (key, value) => {
      if (!key || key.length > 80 || (!store.has(key) && store.size >= 256)) return false
      if (store.get(key) !== value) {
        store.set(key, value)
        event({ kind: 'save', key, value })
      }
      return true
    },
  })
  world.attachManaged(vm, input.scripts)
  return frame(0)
}
function frame(duration: number) {
  const state: RemoteFrame = {
    cursor: world.cursor.take(),
    playerPrefs: world.playerPrefs.take(),
    motion: world.interpolation.packet(),
    score: world.score,
    health: world.health,
    time: world.time,
    frame: world.frame,
    status: world.status,
    message: world.message,
    result: world.result,
    variables: world.variables,
    events,
    duration,
  }
  events = []
  const current = world.scene.entities
  const full =
    previous !== world.scene || items.length !== current.length || items.some((e, i) => e !== current[i])
  if (full) {
    previous = world.scene
    state.scene = { ...world.scene, entities: current.map(renderEntity) }
    items = current.slice()
    labels = []
  }
  const pose = full ? undefined : new Float64Array(current.length * 12)
  for (let i = 0; i < current.length; ++i) {
    const e = state.scene?.entities[i] ?? renderEntity(current[i])
    const motion = (e as LiveEntity).modelMotion
    const surface = (e as LiveEntity).materialChanges
    const key =
      e.name +
      '\0' +
      e.tag +
      '\0' +
      e.mesh?.color +
      '\0' +
      e.ui?.text +
      '\0' +
      e.mesh?.spriteFlip +
      '\0' +
      (motion ? JSON.stringify(motion) : '') +
      '\0' +
      (surface ? JSON.stringify(surface) : '')
    if (!full && labels[i] !== key) {
      state.changed ??= []
      state.changed.push([
        i,
        e.name,
        e.tag,
        e.mesh?.color ?? '',
        e.ui?.text ?? '',
        e.mesh?.spriteFlip ?? 0,
        motion,
        surface,
      ])
    }
    labels[i] = key
    if (pose) {
      const n = i * 12
      pose.set(e.position, n)
      pose.set(e.rotation, n + 3)
      pose.set(e.scale, n + 6)
      pose[n + 9] = +e.active
      pose[n + 10] = e.mesh?.opacity ?? 1
      pose[n + 11] = e.light?.power ?? 0
    }
  }
  if (pose) state.pose = pose
  return state
}
function advance(data: Inputs) {
  const start = performance.now()
  world.language = data.language
  world.input.receive(data)
  world.cursor.report(data.cursorLock)
  for (const key of data.clicks) world.click(key)
  for (let i = 0; i < data.steps; ++i) world.step()
  return frame(performance.now() - start)
}
const worker = self as unknown as {
  addEventListener: (k: 'message', fn: (e: MessageEvent) => void) => void
  postMessage: (o: unknown, b?: Transferable[]) => void
}
worker.addEventListener('message', async ({ data }) => {
  const { op, id, payload } = data
  try {
    let result: unknown
    switch (op) {
      case 'init':
        vm = await somniumNet(payload.runtime, payload.compiler, command)
        break
      case 'compile':
        result = JSON.parse(vm.Compile(payload))
        break
      case 'editor':
        result = JSON.parse(vm.EditorTool(payload.command, payload.json))
        break
      case 'start':
        result = start(payload)
        break
      case 'tick':
        result = advance(payload)
        break
      case 'restart':
        world.restart()
        result = frame(0)
        break
      case 'stop':
        world.dispose()
        result = events
        break
      default:
        throw Error('Operação não reconhecida.')
    }
    const pose = (result as RemoteFrame | undefined)?.pose
    worker.postMessage({ id, result }, pose ? [pose.buffer] : [])
  } catch (e) {
    worker.postMessage({ id, error: String(e).slice(0, 2000) })
  }
})
