import { behaviors, parameters, API_VERSION } from '../extensions'
import { forward, raycast } from './ray'
import { managedQuery } from './queries'
import { QueryTransforms } from './query-transforms'
import { hasModelClips, modelCommand } from './model-clips'
import { bodyGet, bodySet, bodyKind, simulated } from './body-access'
import { Forces } from './force'
import { PhysicsSettings } from './physics-settings'
import { Torques } from './torque'
import { BodyInterpolation } from './body-interpolation'
import { TerrainContacts, solidTerrain } from './terrain-contact'
import { MeshContacts, solidMesh } from './mesh-contact'
import { surfaceProperty } from './mesh-query'
import { hingeCall } from './hinge-api'
import { ContactFrame } from './contact-frame'
import { translate, interfaceText } from './locale'
import { Kernel, Phase } from './kernel'
import { Input, STEP } from './input'
import { Players } from './multiplayer'
import { ScriptCursor } from './cursor'
import { PlayerPreferences } from './player-prefs'
import { animate, read, write } from './animation'
import { applySurfaceDelta, readUV, rendererSetting, setPropertyBlock, writeUV } from './material-runtime'
import { AnimationMachine, AnimatorParameters } from './state-machine'
import { LogicRuntime } from './logic'
import type { LogicTrace } from './logic'
import { activeBaseCamera, clone, instantiate, entity, importedMotion2D, importedTriggers3D, part, tracks, vec } from './model'
import { SceneSet } from './scene-set'
import { scriptBindings, unityCall } from './unity-api'
import type { Project, Scene, Entity, Rule, Track, Vec, LiveEntity } from './model'
import type { ManagedApi, RemoteFrame } from './managed-api'
import type { BuiltScripts } from './managed'

export interface Output {
  log: (message: string, error?: boolean, warning?: boolean, source?: string, stack?: string) => void
  traceLogic?: (owner: Entity, sample: LogicTrace) => void
  sound: (source: Entity) => void
  stopSound: (id?: string, loopsOnly?: boolean) => void
  language?: string
  read?: (key: string) => number
  save?: (key: string, value: number) => boolean
  playerPrefs?: string
  savePlayerPrefs?: (data: string) => void
}
const silent: Output = { log() {}, sound() {}, stopSound() {} }
const distance = (a: Entity, b: Entity, axis: 1 | 2) =>
  Math.hypot(a.position[0] - b.position[0], a.position[axis] - b.position[axis])
function numberOrZero(text: string) {
  const v = Number(text)
  return Number.isFinite(v) ? v : 0
}
function tuple(value: string): Vec {
  const a = value.trim().split(/[, ]+/).map(numberOrZero)
  return vec(a[0] || 0, a[1] || 0, a[2] || 0)
}
export function enabled(e: Entity, map: Map<string, Entity>): boolean {
  if (!e.active) return false
  let parent = e.parent
  for (let i = 0; parent; i++) {
    const obj = map.get(parent)
    if (!obj?.active || i > 64) return false
    parent = obj.parent
  }
  return true
}
export function tileBodies(e: Entity) {
  const out: Entity[] = []
  if (!e.tiles?.solid) return out
  const data = e.tiles.data
  const s = e.tiles.cell
  // Agrupa células contíguas para reduzir o custo de colisão por linha.
  for (const k of Object.keys(data)) {
    const [x, y] = k.split(',').map(Number)
    if (data[x - 1 + ',' + y]) continue
    let w = 1
    while (data[x + w + ',' + y]) w++
    out.push(
      entity(e.name, {
        id: e.id + '@' + k,
        position: vec(
          e.position[0] + (x + (w - 1) / 2) * s * e.scale[0],
          e.position[1] + y * s * e.scale[1],
          e.position[2],
        ),
        scale: vec(s * e.scale[0] * w, s * e.scale[1], 1),
        collider: part('collider'),
      }),
    )
  }
  return out
}

export class World {
  scene!: Scene
  project: Project
  readonly input: Input
  readonly cursor: ScriptCursor
  readonly players: Players
  language: string
  score = 0
  health = 3
  time = 0
  frame = 0
  status: 'playing' | 'won' | 'lost' = 'playing'
  message = ''
  until = 0
  result = ''
  variables = new Map<string, number>()
  private kernel = new Kernel()
  private torques = new Torques()
  private forces = new Forces()
  private physics = new PhysicsSettings()
  readonly interpolation = new BodyInterpolation()
  private contacts = new Set<string>()
  private readonly contactFrame = new ContactFrame()
  private sensors = new Set<string>()
  // Um par lógico pode contribuir com vários pontos ou triângulos.
  get contactCount() { return this.contacts.size - this.sensors.size }
  get sensorCount() { return this.sensors.size }
  private listenStay = false
  private listenSpeed = false
  private beforeSolve = new Map<string, Vec>()
  private spinBeforeSolve = new Map<string, Vec>()
  private ground = new Set<string>()
  private terrainContacts = new TerrainContacts()
  private readonly meshContacts = new MeshContacts()
  private readonly jointSurfaces = new Map<string, Entity>()
  private clips = new Map<string, number>()
  private machines = new Map<string, AnimationMachine>()
  private animatorParameters = new Map<string, AnimatorParameters>()
  private logic: LogicRuntime
  private started = new Set<string>()
  private muted = new Set<string>()
  private fired = new Set<Rule>()
  private clocks = new Map<Rule, number>()
  private behaviors = new Map<string, { start: Vec; time: number; values: Record<string, number> }>()
  private pendingDelete = new Set<string>()
  private pendingScene = ''
  private scenes!: SceneSet
  private map = new Map<string, Entity>()
  private tileCache = new Map<string, { key: string; bodies: Entity[] }>()
  private queryTransforms = new QueryTransforms((e) => this.physics.cancelMove2D(e))
  private steering = new Map<string, Vec>()
  private initial: string
  private out: Output
  private api?: ManagedApi
  private classes: Record<string, string> = {}
  private interactScripts = new Set<string>()
  private bound = ''

  readonly playerPrefs: PlayerPreferences
  constructor(project: Project, sceneId = project.start, out: Output = silent, displayOnly = false) {
    this.project = project
    this.initial = sceneId
    this.out = out
    this.playerPrefs = new PlayerPreferences(displayOnly ? undefined : out.playerPrefs, (text) =>
      out.log(text, true),
    )
    this.logic = new LogicRuntime({
      perform: (e, action) => this.act(e, action),
      active: (e) =>
        this.status === 'playing' &&
        !this.pendingScene &&
        !this.pendingDelete.has(e.id) &&
        enabled(e, this.map),
      grounded: (id) => this.ground.has(id),
      warn: (message) => this.out.log(message, true),
      trace: out.traceLogic,
    })
    this.language =
      out.language && project.translations.locales.includes(out.language)
        ? out.language
        : project.translations.locales[0]
    this.input = new Input(project.input, project.inputActions, project.inputAxes)
    this.cursor = new ScriptCursor(project.fpsMouse ? 1 : 0)
    this.players = new Players(project, this.input)
    if (displayOnly) {
      this.scene = clone(project.scenes.find((s) => s.id === sceneId) ?? project.scenes[0])
      this.map = new Map(this.scene.entities.map((e) => [e.id, e]))
      this.scenes = new SceneSet(this.project, this.scene, this.map)
    } else this.load(sceneId, true)
  }
  get player() {
    return this.scene.entities.find((e) => e.controller && enabled(e, this.map))
  }
  private get plane() {
    return this.scene.mode === '2D' ? 1 : 2
  }
  get firstPerson() {
    const p = this.player
    return p?.controller?.mode === 'first' ? p : undefined
  }
  private firstPersonCamera() {
    const player = this.firstPerson
    if (!player) return
    const cam = this.camera
    if (!cam?.camera) return
    cam.camera.projection = 'perspective'
    this.kernel.firstPerson(cam, player)
  }
  aim(limit = 100) {
    const cam = this.camera,
      hero = this.player
    if (!cam || this.scene.mode !== '3D') return
    return raycast(
      cam.position,
      forward(cam.rotation, this.kernel.queries),
      this.scene.entities.filter((o) => o !== hero && (o.collider || solidTerrain(o)) && this.physics.detects(o) && enabled(o, this.map)),
      limit,
      3,
      this.kernel.queries,
    )
  }
  get camera() {
    return activeBaseCamera(this.scene)
  }
  find(key: string) {
    return key === '$player'
      ? this.player
      : (this.map.get(key) ?? this.scene.entities.find((e) => e.name === key))
  }
  private load(key: string, reset = false) {
    const src = this.project.scenes.find((s) => s.id === key || s.name === key)
    if (!src) {
      this.out.log('Cena não encontrada — ' + key, true)
      return
    }
    this.dispose()
    if (reset) this.cursor.reset()
    this.scene = clone(src)
    this.map = new Map(this.scene.entities.map((e) => [e.id, e]))
    this.scenes = new SceneSet(this.project, this.scene, this.map)
    for (const item of src.additive ?? []) {
      if (!this.scenes.queue(item.scene, item.offset))
        throw Error('Não foi possível compor a cena ' + src.name)
    }
    if (this.scenes.pending) this.scenes.commit(this.pendingDelete)
    // Os objetos instanciados já estão no quadro enviado ao editor e ao Player.
    delete this.scene.additive
    this.time = this.frame = this.until = 0
    this.message = this.result = this.pendingScene = ''
    this.status = 'playing'
    if (reset) {
      this.score = 0
      this.health = this.player?.controller?.health ?? 3
      this.variables.clear()
    }
    this.behaviors.clear()
    this.started.clear()
    this.fired.clear()
    this.clocks.clear()
    this.contacts.clear()
    this.contactFrame.begin()
    this.physics = new PhysicsSettings(
      this.scene.mode === '2D' ? this.scene.maxTranslationSpeed2D : undefined,
      this.scene,
      importedMotion2D(this.project, this.scene),
      (e) => this.queryTransforms.body2D(e),
      importedTriggers3D(this.project, this.scene),
    )
    this.sensors.clear()
    this.beforeSolve.clear()
    this.spinBeforeSolve.clear()
    this.torques.clear()
    this.forces.clear()
    this.interpolation.clear()
    this.ground.clear()
    this.muted.clear()
    this.clips.clear()
    this.machines.clear()
    this.animatorParameters.clear()
    this.logic.clear()
    this.pendingDelete.clear()
    this.steering.clear()
    this.tileCache.clear()
    for (const e of this.scene.entities.slice()) if (enabled(e, this.map)) this.start(e)
    this.firstPersonCamera()
    this.syncManaged()
    this.out.log('Cena carregada — ' + src.name)
  }
  restart() {
    this.load(this.initial, true)
  }
  dispose() {
    this.api?.Reset()
    this.bound = ''
    this.kernel.dispose()
    this.queryTransforms = new QueryTransforms((e) => this.physics.cancelMove2D(e))
    this.input.clear()
    this.out.stopSound()
  }
  attachManaged(api: ManagedApi, code: BuiltScripts) {
    this.api = api
    this.classes = { ...code.classes }
    this.interactScripts = new Set(code.interacts)
    this.listenStay = this.listenSpeed = false
    this.api.Load(code.assembly)
    this.syncManaged()
  }
  private syncManaged() {
    if (!this.api) return
    // Referências serializadas e pesquisas com includeInactive também alcançam scripts inativos.
    const objects = this.scene.entities.filter((e) => e.components?.length && !this.pendingDelete.has(e.id))
    const signature = objects.map((e) => (enabled(e, this.map) ? '+' : '!') + e.id).join(',')
    if (signature === this.bound) return
    this.bound = signature
    this.api.Sync(JSON.stringify(scriptBindings(objects, this.map, this.classes, enabled)))
  }
  // A API C# e o World executam no mesmo Worker. Nenhuma chamada atravessa a janela nativa.
  managedCall(op: string, id: string, text: string, x: number, y: number, z: number): string {
    if (![x, y, z].every(Number.isFinite)) return ''
    if (op.startsWith('net:')) return this.players.read(op.slice(4), x, text)
    if (op.startsWith('prefs:')) return this.playerPrefs.call(op.slice(6), id, text, x)
    if (op.startsWith('cursor')) return this.cursor.call(op, text, x, y, z)
    if (op.startsWith('unity:'))
      return unityCall(op.slice(6), id, text, x, {
        project: this.project,
        scene: this.scene,
        scenes: this.scenes,
        map: this.map,
        classes: this.classes,
        pending: this.pendingDelete,
        enabled,
        changed: (structure, bindings = true) => {
          if (bindings) this.bound = '#'
          if (structure) this.scene = this.scenes.refresh()
          if (op === 'unity:clone') this.queryTransforms.register(this.scene.entities)
          if (op === 'unity:native') this.queryTransforms.register([this.map.get(id)!])
        },
      })
    const e = this.map.get(id)
    const yes = (flag: unknown) => (flag ? '1' : '0')
    switch (op) {
      case 'listenStay':
        this.listenStay = true
        return ''
      case 'listenSpeed':
        this.listenSpeed = true
        return ''
      case 'log':
      case 'error':
      case 'warn':
        this.out.log((e?.name ?? 'C#') + ' · ' + text.slice(0, 4096), op === 'error', op === 'warn', e?.name ?? 'C#')
        return ''
      case 'find':
        return this.find(text)?.id ?? ''
      case 'collisionMask':
        return String(this.kernel.filters.layerMask(x, y, z))
      case 'gravity':
      case 'triggerStay':
      case 'collisionCallbacks':
      case 'queriesStartInColliders':
      case 'queriesHitBackfaces':
      case 'setGravity':
      case 'maxTranslationSpeed':
      case 'setMaxTranslationSpeed':
      case 'bounceThreshold':
      case 'setBounceThreshold':
        return this.physics.call(op, text, this.scene.gravity, x, y, z)
      case 'clearMaxTranslationSpeed': {
        const answer = this.physics.call(op, text, this.scene.gravity, x, y, z)
        if (!this.physics.deferred2D) this.queryTransforms.commit2D(this.interpolation)
        return answer
      }
      case 'autoSyncTransforms':
        return yes(this.queryTransforms.auto(this.scene.entities, x, y))
      case 'syncTransforms':
        this.queryTransforms.sync(this.scene.entities, x)
        return ''
      case 'queryDepth2D':
        return e && !e.parent ? String(this.queryTransforms.depth2D(e)) : ''
      case 'ignoreCollision': {
        const other = this.map.get(text)
        if (x !== this.plane + 1 || !e || !other) return '0'
        for (const body of [e, other]) {
          if (
            (!body.collider && !body.tiles?.solid && !(x === 3 && solidTerrain(body))) ||
            !enabled(body, this.map) ||
            this.pendingDelete.has(body.id)
          )
            return '0'
        }
        return String(this.kernel.filters.pair(e.id, other.id, y))
      }
      case 'query':
        return managedQuery(id, text, [x, y, z], {
          mode: this.scene.mode,
          poses: this.queryTransforms.forQuery(id),
          queriesStartInColliders: this.physics.queriesStartInColliders,
          queriesHitBackfaces: this.physics.queriesHitBackfaces,
          filters: this.kernel.filters,
          core: this.kernel.queries,
          entities: this.scene.entities,
          tileBodies,
          tileCache: this.tileCache,
          active: (o) => {
            if (!enabled(o, this.map)) return false
            if (id !== 'tag' && id !== 'tags' && this.scene.mode === '3D' && !this.physics.detects(o)) return false
            if (this.pendingDelete.size)
              for (let p: Entity | undefined = o; p; p = this.map.get(p.parent))
                if (this.pendingDelete.has(p.id)) return false
            return true
          },
        })
      case 'health':
        return String(this.health)
      case 'sceneId':
        return this.scenes.resolve(text)?.id ?? ''
      case 'sceneName':
        return this.scenes.resolve(text)?.name ?? ''
      case 'sceneAt':
        return this.scenes.at(x)
      case 'sceneCount':
        return String(this.scenes.size)
      case 'sceneLoaded':
        return yes(this.scenes.has(text))
      case 'sceneAdd':
        return yes(!this.pendingScene && this.scenes.queue(text, vec(x, y, z)))
      case 'sceneUnload':
        return yes(!this.pendingScene && this.scenes.unload(text))
      case 'sceneSingle': {
        const target = this.scenes.resolve(text)
        if (!target) return '0'
        this.pendingScene = target.id
        return '1'
      }
      case 'spawn':
        return this.spawn(text, vec(x, y, z), id) ?? ''
      case 'anyKey': return yes(this.input.anyKey)
      case 'anyKeyDown': return yes(this.input.anyKeyDown)
      case 'mousePresent': return yes(this.input.mousePresent)
      case 'joystickNames': return JSON.stringify(this.input.joystickNames)
      case 'scrollX': return String(this.input.scroll[0])
      case 'scrollY': return String(this.input.scroll[1])
      case 'inputString': return this.input.inputString
      case 'touchSupported': return yes(this.input.touchSupported)
      case 'touches': return JSON.stringify(this.input.multiTouch?this.input.touches:this.input.touches.slice(0,1))
      case 'multiTouch': return yes(this.input.multiTouch)
      case 'setMultiTouch': this.input.multiTouch=x!==0; return ''
      case 'resetInput': this.input.reset(); this.players.resetInput(); return ''
      case 'axisRaw':
      case 'mx':
      case 'my':
      case 'key':
      case 'pressed':
      case 'released':
      case 'axis':
      case 'score':
      case 'damage':
      case 'message':
      case 'read':
      case 'write':
      case 'restore':
      case 'save':
      case 'aim':
      case 'scene':
      case 'win':
      case 'lose':
      case 'restart':
        return String(this.command(e ?? this.camera!, op, text, x, y, z))
      case 'exists':
        return yes(e && !this.pendingDelete.has(id))
    }
    if (!e) return ''
    if (
      op.startsWith('anim') &&
      !e.stateMachine?.enabled &&
      e.mesh?.shape === 'model' &&
      (op === 'animHas' ||
        op === 'animBlend' ||
        op === 'animInfo' ||
        op === 'animPlay' ||
        op === 'animFade' ||
        op === 'animFadeSeconds')
    ) {
      return modelCommand(this.project, e, op, text, this.time, x, y, z)
    }
    switch (op) {
      case 'has':
        if (text === 'animator')
          return yes(e.animator || e.stateMachine?.enabled || hasModelClips(this.project, e))
        if (text === 'rigidbody') return yes(e.collider && !solidMesh(e) && !solidTerrain(e))
        if (text === 'body2d') return yes(this.scene.mode === '2D')
        if (text === 'sprite') return yes(e.mesh?.shape === 'sprite')
        if (text === 'collider') return yes(e.collider || e.tiles?.solid || (this.scene.mode === '3D' && solidTerrain(e)))
        return yes(Object.hasOwn(e, text) && e[text as keyof Entity])
      case 'animGet':
        return String(this.animatorParameters.get(id)?.get(text) ?? 0)
      case 'animClear':
        this.animatorParameters.get(id)?.clear(text)
        break
      case 'animSet':
      case 'animTrigger': {
        if ((!e.animator && !e.stateMachine?.enabled) || !text || text.length > 256) return ''
        let local = this.animatorParameters.get(id)
        if (!local) this.animatorParameters.set(id, (local = new AnimatorParameters()))
        local.set(text, x, op === 'animTrigger')
        break
      }
      case 'animInfo': {
        const machine = this.animationController(e)
        return machine ? JSON.stringify(machine.info(this.time)) : ''
      }
      case 'animBlend':
        return yes(this.machines.get(id)?.blending)
      case 'animHas':
        return yes(this.animationController(e)?.hasState(text))
      case 'animPlay':
      case 'animFade':
      case 'animFadeSeconds':
        return yes(
          this.animationController(e)?.play(text, e, this.time, this.kernel.animations, {
            duration: op === 'animPlay' ? 0 : x,
            offset: y,
            progress: z,
            seconds: op === 'animFadeSeconds',
          }),
        )
      case 'hinge':
      case 'hingeSet':
        return hingeCall(e, this.map, this.scene.mode, this.kernel.hinges, this.physics, op === 'hingeSet', text, x, y, z)
      case 'bodyGet':
        if (text === 'worldCenterOfMass') {
          const pose = this.queryTransforms.body2D(e)
          if (pose) return bodyGet({ ...e, position: pose.position, rotation: pose.rotation }, text, this.scene.mode)
        }
        if (text === 'surfaceCenter' || text === 'surfaceSize' || text === 'surfaceClosest')
          return surfaceProperty(e, this.queryTransforms.forQuery('area3')?.get(e) ?? e, text, [x, y, z])
        if (text === 'shapePosition' || text === 'shapeRotation' || text === 'bounds') {
          const pose = this.scene.mode === '2D'
            ? this.queryTransforms.shape2D(e)
            : this.queryTransforms.forQuery('area3')?.get(e)
          if (text === 'shapePosition') return (pose?.position ?? e.position).join(',')
          if (text === 'shapeRotation') return (pose?.rotation ?? e.rotation).join(',')
          if (pose) return bodyGet({ ...e, scale: pose.scale }, text, this.scene.mode)
        }
        return bodyGet(e, text, this.scene.mode)
      case 'bodySleeping':
        return yes(this.physics.sleeping(e, this.scene.gravity))
      case 'detectCollisions':
        if (x >= 0 && this.scene.mode === '3D') this.physics.detect(e, x !== 0)
        return yes(this.physics.detects(e))
      case 'bodyWake':
        if (this.scene.mode !== '3D' || e.collider?.type !== 'kinematic') this.physics.wake(e)
        break
      case 'bodySleep':
        if (enabled(e,this.map) && simulated(e,this.scene.mode) && e.collider?.type === 'dynamic') {
          this.forces.remove(e)
          this.torques.remove(e)
          this.physics.sleep(e, this.scene.mode === '2D' ? 2 : 3)
        }
        break
      case 'bodySet': {
        const previous = e.collider?.interpolation,
          kind = e.collider?.type,
          gravity = e.collider?.gravity ?? 0,
          wasSimulated = simulated(e, this.scene.mode)
        // Resolva uma mudança anterior do mundo antes de trocar a escala ou o tipo.
        if (text === 'gravity' || text === 'type') this.physics.sleeping(e, this.scene.gravity)
        bodySet(e, text, [x, y, z], this.scene.mode)
        const c = e.collider
        if (text === 'locks' && c && this.scene.mode === '2D' && this.physics.moving2D(e)) {
          if (x & 1) c.velocity[0] = 0
          if (x & 2) c.velocity[1] = 0
        }
        const changedSimulation = wasSimulated !== simulated(e, this.scene.mode)
        if (changedSimulation || kind !== c?.type) this.queryTransforms.commitOne(e, this.interpolation)
        if (kind !== c?.type) {
          this.physics.cancelMove2D(e)
          if (this.scene.mode !== '3D' || c?.type !== 'kinematic') this.physics.wake(e)
        }
        if (c?.type === 'dynamic') {
          if (text === 'gravity' && c.gravity !== 0 && Math.fround(c.gravity) !== Math.fround(gravity))
            this.physics.wake(e)
          if (text === 'angularVelocity' && (this.scene.mode === '3D' || c.angularVelocity?.some(Boolean)))
            this.physics.wake(e)
        }
        if (changedSimulation) {
          this.physics.cancelMove2D(e)
          if (wasSimulated) {
            this.ground.delete(e.id)
            this.interpolation.forget(e)
          } else this.interpolation.track(e)
        } else if (previous !== e.collider?.interpolation || kind !== e.collider?.type)
          this.interpolation.track(e)
        if (text === 'type' && e.collider?.type !== 'dynamic') {
          this.torques.remove(e)
          this.forces.remove(e)
        }
        break
      }
      case 'accumulatedForce':
        return this.forces.read(e, this.scene.mode, x).join(',')
      case 'clearForce':
        this.forces.remove(e)
        break
      case 'force':
      case 'unityForce':
      case 'setTotalForce2D':
        if (enabled(e, this.map) && !this.pendingDelete.has(id)) {
          if (x || y || z || (this.scene.mode === '2D' && op !== 'setTotalForce2D')) this.physics.wake(e)
          this.forces.add(e, this.scene.mode, op === 'setTotalForce2D' ? 'set' : text, [x, y, z], op === 'force')
        }
        break
      case 'accumulatedTorque':
        return this.torques.read(e, this.scene.mode, x).join(',')
      case 'torque':
        if (enabled(e, this.map) && !this.pendingDelete.has(id)) {
          if (x || y || z) this.physics.wake(e)
          this.torques.add(e, this.scene.mode, text, [x, y, z])
        }
        break
      case 'bodyKind':
        return bodyKind(e, this.scene.mode)
      case 'relativeVelocity': {
        const a = this.beforeSolve.get(id) ?? vec()
        const b = this.beforeSolve.get(text) ?? vec()
        return vec(a[0] - b[0], a[1] - b[1], this.scene.mode === '2D' ? 0 : a[2] - b[2]).join(',')
      }
      case 'contactData':
        return this.contactFrame.read(id, text, x === 1)
      case 'impactSpeeds':
        return [this.beforeSolve.get(id),this.beforeSolve.get(text),this.spinBeforeSolve.get(id),this.spinBeforeSolve.get(text)]
          .map(v=>v?.join(',')??'0,0,0').join('|')
      case 'flip':
        return yes((e.mesh?.spriteFlip ?? 0) & (text === 'x' ? 1 : 2))
      case 'setFlip':
        if (e.mesh?.shape === 'sprite') {
          const mask = text === 'x' ? 1 : 2
          e.mesh.spriteFlip = ((e.mesh.spriteFlip ?? 0) & ~mask) | (x ? mask : 0)
        }
        break
      case 'name':
        return e.name
      case 'tag':
        return e.tag
      case 'setName':
        e.name = text.slice(0, 256)
        break
      case 'setTag':
        e.tag = text.slice(0, 256)
        break
      case 'parent':
        return e.parent
      case 'children':
        return this.scene.entities
          .filter((o) => o.parent === id)
          .map((o) => o.id)
          .join(',')
      case 'active':
        return yes(e.active)
      case 'activeInHierarchy':
        return yes(enabled(e, this.map) && !this.pendingDelete.has(e.id))
      case 'trigger':
        return yes(e.collider?.sensor)
      case 'grounded':
        return yes(this.ground.has(e.id))
      case 'position':
      case 'rotation':
        if (text === 'body2D') return (this.queryTransforms.body2D(e) ?? e)[op].join(',')
        return e[op].join(',')
      case 'scale':
        return e[op].join(',')
      case 'getVelocity':
        return this.forces.velocity(e, this.scene.mode, STEP).join(',')
      case 'movePosition':
      case 'setPosition':
        if (op === 'movePosition' && this.scene.mode === '2D' && this.physics.move2D(e, x, y)) break
        if (op === 'setPosition') {
          this.physics.cancelMove2D(e)
          if (e.collider?.type === 'dynamic') this.physics.wake(e)
          if (this.writePose2D(e, text, 'position', x, y, z)) break
        }
        e.position = vec(x, y, z)
        if (op === 'setPosition') this.interpolation.teleport(e, 'position')
        break
      case 'moveRotation':
      case 'setRotation':
        if (this.scene.mode === '2D') {
          if (op === 'moveRotation' && this.physics.turnWithMove2D(e, z)) break
          if (op === 'setRotation') {
            this.physics.turnWithMove2D(e, undefined)
            if (this.writePose2D(e, text, 'rotation', x, y, z)) break
          }
        }
        e.rotation = vec(x, y, z)
        if (op === 'setRotation') this.interpolation.teleport(e, 'rotation')
        else if (this.scene.mode === '2D') this.queryTransforms.movedRotation2D(e)
        break
      case 'setScale':
        e.scale = vec(x, y, z)
        break
      case 'color':
        return e.mesh?.color ?? '#ffffff'
      case 'setColor':
        if (e.mesh && /^#[a-f0-9]{6}$/i.test(text)) e.mesh.color = text
        break
      case 'renderer':
      case 'setRenderer':
        return rendererSetting(e, text, op === 'setRenderer', x)
      case 'propertyBlock':
        setPropertyBlock(e, text)
        break
      case 'surfaceUV':
        return readUV(e, text)
      case 'setSurfaceUV':
        writeUV(e, text, x, y)
        break
      case 'surface': {
        if (text === 'emission') return e.mesh?.emission ?? '#000000'
        if (text === 'alphaCut') return String(e.mesh?.alphaCut ?? 0)
        if (
          text === 'metalness' ||
          text === 'roughness' ||
          text === 'normalScale' ||
          text === 'occlusionStrength' ||
          text === 'emissionIntensity'
        )
          return String(e.mesh?.[text] ?? 1)
        return ''
      }
      case 'setSurface': {
        if (
          !e.mesh ||
          (text !== 'metalness' &&
            text !== 'roughness' &&
            text !== 'alphaCut' &&
            text !== 'normalScale' &&
            text !== 'occlusionStrength')
        )
          break
        const value = Math.max(0, Math.min(text === 'normalScale' ? 4 : 1, x))
        if (e.mesh[text] === value) break
        e.mesh[text] = value
        const live = e as LiveEntity
        live.materialChanges = { ...live.materialChanges, [text]: value }
        break
      }
      case 'setEmission': {
        if (!e.mesh || !/^#[a-f0-9]{6}$/i.test(text)) break
        const gain = Math.max(0, Math.min(65504, x))
        if (e.mesh.emission === text && e.mesh.emissionIntensity === gain) break
        e.mesh.emission = text
        e.mesh.emissionIntensity = gain
        const live = e as LiveEntity
        live.materialChanges = { ...live.materialChanges, emission: text, emissionIntensity: gain }
        break
      }
      case 'opacity':
        return String(e.mesh?.opacity ?? 1)
      case 'intensity':
        return String(e.light?.power ?? 0)
      case 'setIntensity':
        if (e.light) e.light.power = Math.max(0, x)
        break
      case 'setOpacity':
        if (e.mesh) e.mesh.opacity = Math.max(0, Math.min(1, x))
        break
      case 'uiText':
        return e.ui?.text ?? ''
      case 'setUIText':
        if (e.ui) e.ui.text = text.slice(0, 2048)
        break
      case 'stopSound':
        this.out.stopSound(e.id)
        break
      case 'enable':
      case 'disable':
      case 'destroy':
      case 'move':
      case 'rotate':
      case 'velocity':
      case 'impulse':
      case 'sound':
      case 'animate':
        if (op === 'move' || op === 'rotate')
          this.writePose2D(e, text, op === 'move' ? 'position' : 'rotation', x, y, z)
        this.command(e, op, '', x, y, z)
        break
    }
    return ''
  }
  // Na thread de exibição preservamos as referências de malhas e texturas.
  display(state: RemoteFrame) {
    this.cursor.receive(state.cursor)
    this.interpolation.receive(state.motion)
    if (state.scene) {
      this.scene = state.scene
      this.map = new Map(this.scene.entities.map((e) => [e.id, e]))
    } else if (state.pose) {
      const v = state.pose
      for (let i = 0; i < this.scene.entities.length; ++i) {
        const e = this.scene.entities[i],
          offset = i * 12
        for (let k = 0; k < 3; ++k) {
          e.position[k] = v[offset + k]
          e.rotation[k] = v[offset + 3 + k]
          e.scale[k] = v[offset + 6 + k]
        }
        e.active = !!v[offset + 9]
        if (e.mesh) e.mesh.opacity = v[offset + 10]
        if (e.light) e.light.power = v[offset + 11]
      }
      for (const [index, name, tag, color, ui, flip, motion, surface] of state.changed ?? []) {
        const e: LiveEntity = this.scene.entities[index]
        e.modelMotion = motion
        e.name = name
        e.tag = tag
        if (e.mesh) e.mesh.color = color
        if (e.mesh && surface) applySurfaceDelta(e.mesh, surface)
        if (e.mesh?.shape === 'sprite') e.mesh.spriteFlip = flip
        if (e.ui) e.ui.text = ui
      }
    }
    this.score = state.score
    this.health = state.health
    this.time = state.time
    this.frame = state.frame
    this.status = state.status
    this.message = state.message
    this.result = state.result
    this.variables = state.variables
  }
  label(text: string) {
    return translate(this.project, text, this.language).replace(/\{([\w.-]+)\}/g, (_, k) =>
      String(
        k === 'score'
          ? this.score
          : k === 'health'
            ? this.health
            : k === 'time'
              ? Math.floor(this.time)
              : (this.variables.get(k) ?? 0),
      ),
    )
  }
  // O C# pode configurar um prefab no mesmo passo de Instantiate, antes de
  // start. A inicialização normal preserva o estado escolhido pelo script.
  private animationController(e: Entity) {
    if (!e.stateMachine?.enabled) return
    let machine = this.machines.get(e.id)
    if (!machine) this.machines.set(e.id, (machine = new AnimationMachine(e.stateMachine, this.time)))
    return machine
  }
  private start(e: Entity) {
    if (this.started.has(e.id)) return
    this.started.add(e.id)
    // O intervalo pertence à instância. Um prefab pode nascer muito depois do início da cena.
    for (const rule of e.rules ?? [])
      if (rule.when === 'timer') this.clocks.set(rule, this.time + Math.max(STEP, Number(rule.test) || 1))
    if (e.behavior)
      this.behaviors.set(e.id, {
        start: clone(e.position),
        time: this.time,
        values: parameters(e.behavior.id, e.behavior.values),
      })
    if (e.sound?.autoplay) this.out.sound(e)
    if (e.stateMachine?.enabled) this.animationController(e)
    else if (e.animator?.auto) this.clips.set(e.id, this.time)
    if (e.logic?.enabled) this.logic.register(e, this.time)
    this.script(e, 0)
    this.trigger(e, 'start')
  }
  private script(e: Entity, event: number, value = '') {
    if (!e.script || this.muted.has(e.id)) return
    try {
      const run = (op: string, text: string, x: number, y: number, z: number) =>
        this.command(e, op, text, x, y, z)
      if (event === 0) this.kernel.load(e.id, e.script.code, run)
      this.kernel.tick(e.id, event, value, STEP, run)
    } catch (err) {
      this.kernel.close(e.id)
      this.muted.add(e.id)
      this.out.log(e.name + ' · ' + String(err), true, false, e.name, err instanceof Error ? err.stack?.slice(0, 8192) : undefined)
    }
  }
  private command(e: Entity, op: string, t: string, x: number, y: number, z: number) {
    switch (op) {
      case 'time':
        return this.time
      case 'key':
        return +this.input.has(t)
      case 'pressed':
        return +this.input.has(t, true)
      case 'released':
        return +this.input.released(t)
      case 'axis':
      case 'axisRaw':
        return this.input.axis(t,op==='axisRaw')
      case 'mx':
        return this.input.pointer[0]
      case 'my':
        return this.input.pointer[1]
      case 'message':
        this.notify(t, x)
        return 0
      case 'log':
        this.out.log(e.name + ' · ' + t)
        return 0
      case 'save':
        return +(this.out.save?.(t, x) ?? false)
      case 'restore':
        return this.out.read?.(t) ?? 0
      case 'aim': {
        const o = this.aim(x)?.entity
        return +(!!o && (!t || o.id === t || o.name === t || o.tag === t))
      }
      case 'distance': {
        const o = this.find(t)
        return o ? Math.hypot(...o.position.map((v, i) => v - e.position[i])) : -1
      }
      case 'read':
        return this.variables.get(t) ?? 0
      case 'write':
        this.variables.set(t, x)
        return x
      case 'score':
        this.score += x
        return this.score
      case 'damage':
        this.damage(x)
        return this.health
      case 'spawn':
        this.spawn(t, [x, y, z], e.id)
        return 0
      case 'scene':
        this.pendingScene = t
        return 0
      case 'restart':
        this.pendingScene = '$restart'
        return 0
      case 'win':
      case 'lose':
        this.finish(op === 'win', t)
        return 0
    }
    const o = t ? this.find(t) : e
    if (!o) return 0
    const [verb, key] = op.split('.')
    if (verb === 'get' || verb === 'set') {
      if (key === 'grounded') return +this.ground.has(o.id)
      if (key === 'health') return this.health
      if (key === 'exists') return 1
      if (key === 'active') return +o.active
      if (key === 'vx' || key === 'vy' || key === 'vz') {
        const i = 'xyz'.indexOf(key[1])
        if (verb === 'set' && o.collider) o.collider.velocity[i] = x
        return o.collider?.velocity[i] ?? 0
      }
      if (tracks.includes(key as Track)) {
        if (verb === 'set') write(o, key as Track, x)
        return read(o, key as Track)
      }
    }
    if (verb === 'color' && o.mesh && /^#[\da-f]{6}$/i.test(key)) o.mesh.color = key
    if (verb === 'rotate' || verb === 'impulse') {
      const v = verb === 'rotate' ? o.rotation : o.collider?.velocity
      if (v) {
        v[0] += x
        v[1] += y
        v[2] += z
      }
    }
    if (['enable', 'disable', 'destroy', 'move', 'velocity', 'sound', 'animate'].includes(verb))
      this.act(e, {
        when: 'start',
        test: '',
        action: verb as Rule['action'],
        target: o.id,
        value: [x, y, z].join(','),
        once: false,
      })
    return 0
  }
  private spawn(key: string, p: Vec, owner: string) {
    const prefab = this.project.prefabs.find((o) => o.id === key || o.name === key)
    if (!prefab || prefab.entities.length > this.scenes.capacity) return
    const batch = instantiate(prefab.entities, false)
    if (!this.scenes.inherit(owner, batch)) return
    batch[0].position = clone(p)
    this.queryTransforms.register(batch)
    for (const e of batch) {
      this.map.set(e.id, e)
      this.scene.entities.push(e)
    }
    return batch[0].id
  }
  private damage(n: number) {
    this.health -= n
    if (this.health <= 0) this.finish(false, '')
  }
  private notify(s: string, duration = 2) {
    this.message = this.label(s)
    this.until = this.time + duration
  }
  private finish(won: boolean, s: string) {
    if (this.status !== 'playing') return
    this.result = this.label(s) || interfaceText(this.project, this.language, won ? 'win' : 'lose')
    this.status = won ? 'won' : 'lost'
  }
  private act(e: Entity, r: Rule) {
    const value = this.label(r.value)
    const v = numberOrZero(value)
    switch (r.action) {
      case 'message':
        this.notify(r.value)
        return
      case 'add':
        this.score += v
        return
      case 'set': {
        const [key, n] = value.split('=')
        this.variables.set(key.trim(), numberOrZero(n))
        return
      }
      case 'win':
      case 'lose':
        this.finish(r.action === 'win', r.value)
        return
      case 'damage':
        this.damage(v || 1)
        return
      case 'restart':
        this.pendingScene = '$restart'
        return
      case 'scene':
        this.pendingScene = r.target
        return
      case 'spawn':
        this.spawn(r.target, e.position, e.id)
        return
    }
    const target = r.target ? this.find(r.target) : e
    if (!target) return
    switch (r.action) {
      case 'enable':
      case 'disable':
      case 'toggle':
        target.active = r.action === 'toggle' ? !target.active : r.action === 'enable'
        if (!target.active) {
          this.queryTransforms.commitOne(target, this.interpolation)
          this.torques.remove(target)
          this.forces.remove(target)
          this.interpolation.forget(target)
          this.kernel.filters.forget(target.id)
          this.out.stopSound(target.id)
        }
        break
      case 'destroy':
        this.pendingDelete.add(target.id)
        break
      case 'sound':
        if (target.sound) this.out.sound(target)
        break
      case 'animate':
        if (target.stateMachine?.enabled)
          this.machines.set(target.id, new AnimationMachine(target.stateMachine, this.time))
        else if (target.animator) this.clips.set(target.id, this.time)
        else if (target.mesh?.shape === 'model') modelCommand(this.project, target, 'animate', '', this.time)
        break
      case 'move':
        tuple(value).forEach((n, k) => (target.position[k] += n))
        break
      case 'velocity':
        this.forces.overrideVelocity(target)
        if (target.collider) {
          target.collider.velocity = tuple(value)
          if (target.collider.type === 'dynamic' && (this.scene.mode === '3D' || target.collider.velocity.some(Boolean)))
            this.physics.wake(target)
        }
        break
      case 'color':
        if (target.mesh && /^#[\da-f]{6}$/i.test(value)) target.mesh.color = value
        break
    }
  }
  private trigger(e: Entity, when: Rule['when'], other?: Entity) {
    for (const r of e.rules ?? []) {
      if (r.when !== when || this.fired.has(r)) continue
      if (other && r.test && r.test !== other.tag && r.test !== other.name) continue
      if (when === 'key' && !this.input.has(r.test, true)) continue
      if (when === 'timer') {
        const interval = Math.max(STEP, Number(r.test) || 1)
        const next = this.clocks.get(r) ?? interval
        if (this.time + 1e-8 < next) continue
        this.clocks.set(r, next + interval)
      }
      if (when === 'score' && this.score < Number(r.test)) continue
      if (r.once) this.fired.add(r)
      this.act(e, r)
    }
    if (e.logic?.enabled) this.logic.trigger(e, when, this, other)
  }
  click(id: string) {
    const e = this.map.get(id)
    if (e && enabled(e, this.map) && this.status === 'playing') {
      this.start(e)
      if (enabled(e, this.map) && !this.pendingDelete.has(e.id)) {
        this.trigger(e, 'click')
        this.script(e, 5)
        this.api?.Event(e.id, 'OnClick', '')
      }
    }
  }
  private contact(key: string, phase: 'Enter' | 'Stay' | 'Exit', sensor: boolean) {
    if (this.scene.mode === '3D' && sensor && phase === 'Stay' && !this.physics.triggerStay) return
    const callbacks = this.scene.mode !== '3D' || sensor || this.physics.collisionCallbacks
    const split = key.indexOf(':')
    const x = this.map.get(key.slice(0, split)),
      y = this.map.get(key.slice(split + 1))
    if (!x || !y) return
    for (const [a, b] of [
      [x, y],
      [y, x],
    ]) {
      if (!enabled(a, this.map)) continue
      if (phase !== 'Stay') {
        this.trigger(a, phase === 'Enter' ? 'enter' : 'exit', b)
        this.script(a, phase === 'Enter' ? 2 : 3, b.name)
      }
      if (callbacks && this.api && a.components?.length) {
        const type = sensor ? 'OnTrigger' : 'OnCollision'
        this.api.Event(a.id, type + phase + (this.scene.mode === '2D' ? '2D' : ''), b.id)
      }
    }
  }
  private steer(e: Entity, bodies: Entity[]) {
    const a = e.agent!,
      goal = a.target ? this.find(a.target) : this.player
    if (!goal) return
    const direction = this.kernel.steer(
      e,
      goal,
      bodies,
      this.plane,
      this.frame,
      distance(e, goal, this.plane),
      this.steering.get(e.id),
    )
    this.steering.set(e.id, direction)
  }
  private interact(active: Entity[], player?: Entity) {
    if (player?.controller?.mode === 'first') {
      this.kernel.look(player, this.input)
      this.firstPersonCamera()
    }
    this.input.look[0] = this.input.look[1] = 0
    if (player && this.input.has('use', true)) {
      const options = active
        .filter(
          (e) =>
            e !== player &&
            (e.rules?.some((r) => r.when === 'interact') ||
              (e.logic?.enabled && e.logic.nodes.some((n) => n.kind === 'event' && n.when === 'interact')) ||
              e.script?.code.includes('interact') ||
              e.components?.some((c) => c.enabled && this.interactScripts.has(c.script))),
        )
        .map((e) => ({ e, d: distance(e, player, this.plane) }))
        .filter((o) => o.d <= 2)
        .sort((a, b) => a.d - b.d)
      const target = this.firstPerson ? this.aim(3)?.entity : options[0]?.e
      if (target) {
        this.start(target)
        if (enabled(target, this.map) && !this.pendingDelete.has(target.id)) {
          this.trigger(target, 'interact')
          this.script(target, 4, player.name)
          this.api?.Event(target.id, 'OnInteract', player.id)
        }
      }
    }
  }
  private writePose2D(e: Entity, source: string, channel: 'position' | 'rotation', x: number, y: number, z: number) {
    if (
      this.scene.mode !== '2D' || !this.physics.deferred2D || !e.collider || e.collider.type === 'static' ||
      e.parent || !simulated(e, '2D') || !e.active || this.pendingDelete.has(e.id) ||
      (source !== 'body2D' && source !== 'transform')
    ) return false
    const body = source === 'body2D'
    this.queryTransforms.write2D(e, channel, body ? vec(x, y, z) : undefined)
    return body
  }
  private updateObjects(active: Entity[], bodies: Entity[], player?: Entity) {
    for (const e of active) {
      if (!enabled(e, this.map) || this.pendingDelete.has(e.id)) continue
      this.start(e)
      if (!enabled(e, this.map) || this.pendingDelete.has(e.id)) continue
      if (e.logic?.enabled) {
        this.logic.resume(e, this)
        if (!enabled(e, this.map) || this.pendingDelete.has(e.id)) continue
      }
      if (e.rules || e.logic?.enabled) {
        this.trigger(e, 'key')
        this.trigger(e, 'timer')
      }
      if (e.behavior) {
        const hook = behaviors.get(e.behavior.id),
          data = this.behaviors.get(e.id)
        if (hook?.api === API_VERSION && data) {
          try {
            hook.tick(e, data.values, { time: this.time - data.time, dt: STEP, start: data.start, player })
          } catch (err) {
            this.behaviors.delete(e.id)
            this.out.log(e.name + ' · ' + hook.name + ' · ' + String(err), true, false, e.name + ' · ' + hook.name,
              err instanceof Error ? err.stack?.slice(0, 8192) : undefined)
          }
        }
      }
      this.script(e, 1)
      const machine = this.machines.get(e.id)
      if (machine)
        machine.step(
          e,
          this,
          this.ground.has(e.id),
          this.kernel.animations,
          this.animatorParameters.get(e.id),
        )
      else {
        const start = this.clips.get(e.id)
        if (e.animator && start !== undefined && animate(e, this.time - start, this.kernel.animations))
          this.clips.delete(e.id)
      }
    }
    // Uma ação posterior pode mover, desativar ou destruir um objeto que já
    // foi atualizado. Colete a geometria e os apoios das juntas só agora,
    // mantendo o retrato inicial para não antecipar prefabs recém-criados.
    for (const e of active) {
      if (enabled(e, this.map) && !this.pendingDelete.has(e.id)) {
        if (!simulated(e, this.scene.mode)) {
          this.torques.remove(e)
          this.forces.remove(e)
          continue
        }
        // A superfície substitui a caixa do terreno, inclusive onde há buracos.
        if (this.scene.mode === '3D' && solidTerrain(e)) {
          if (e.collider?.type === 'static') this.jointSurfaces.set(e.id, e)
          if (this.physics.detects(e)) this.terrainContacts.add(e)
        } else if (this.scene.mode === '3D' && solidMesh(e)) {
          this.jointSurfaces.set(e.id, e)
          if (this.physics.detects(e)) this.meshContacts.add(e)
        } else if (e.collider) bodies.push(e)
        if (e.tiles?.solid) {
          const key = e.position.join(',') + '/' + e.scale.join(',')
          let cached = this.tileCache.get(e.id)
          if (cached?.key !== key) {
            cached = { key, bodies: tileBodies(e) }
            this.tileCache.set(e.id, cached)
          }
          bodies.push(...cached.bodies)
        }
      }
    }
  }
  private deliverContacts(bodies: Entity[], count: number) {
    const next = new Set<string>()
    this.contactFrame.begin(this.map, this.plane + 1)
    const record = this.api ? this.contactFrame.record : undefined
    this.kernel.unpack(bodies, this.plane + 1, count, this.ground, next, STEP, record)
    this.physics.finishMoves2D(bodies)
    this.meshContacts.resolve(this.kernel, this.ground, next, record, this.terrainContacts)
    this.physics.updateSleep(bodies, this.scene, STEP, next)
    this.queryTransforms.sync(this.scene.entities, this.plane + 1)
    // O tipo de contato pertence ao passo de física. Um callback pode
    // modificar isTrigger, mas os dois lados ainda recebem o mesmo evento.
    const sensors = new Set<string>()
    if (this.terrainContacts.hasSensor || this.meshContacts.hasSensor || bodies.some((b) => b.collider?.sensor)) {
      for (const key of next) {
        const split = key.indexOf(':')
        if (
          this.map.get(key.slice(0, split))?.collider?.sensor ||
          this.map.get(key.slice(split + 1))?.collider?.sensor
        )
        {
          sensors.add(key)
          if (record) this.contactFrame.sensor(key.slice(0, split), key.slice(split + 1))
        }
      }
    }
    for (const key of next) {
      const sensor = sensors.has(key)
      const present = this.contacts.has(key)
      if (!present || sensor !== this.sensors.has(key)) {
        if (present) this.contact(key, 'Exit', !sensor)
        this.contact(key, 'Enter', sensor)
        if (sensor && this.physics.initialTriggers3D && this.listenStay) this.contact(key, 'Stay', true)
      } else if (this.listenStay) this.contact(key, 'Stay', sensor)
    }
    for (const key of this.contacts) if (!next.has(key)) this.contact(key, 'Exit', this.sensors.has(key))
    this.contacts = next
    this.sensors = sensors
  }
  private cleanup() {
    if (this.pendingDelete.size) {
      // Cada nó é destruído uma vez, mesmo ao descarregar milhares de raízes.
      const descendants = new Map<string, string[]>()
      for (const e of this.scene.entities)
        if (e.parent) {
          let list = descendants.get(e.parent)
          if (!list) descendants.set(e.parent, (list = []))
          list.push(e.id)
        }
      for (const key of this.pendingDelete) {
        for (const child of descendants.get(key) ?? []) this.pendingDelete.add(child)
        const e = this.map.get(key)
        if (e) {
          this.api?.Remove(e.id)
          this.queryTransforms.forget2D(e)
          this.torques.remove(e)
          this.forces.remove(e)
          this.interpolation.forget(e)
          this.kernel.filters.forget(e.id)
          this.scenes.forget(e.id)
          this.map.delete(e.id)
          this.muted.delete(e.id)
          this.behaviors.delete(e.id)
          this.started.delete(e.id)
          this.kernel.close(e.id)
          if (e.sound) this.out.stopSound(e.id, true)
          this.clips.delete(e.id)
          this.machines.delete(e.id)
          this.animatorParameters.delete(e.id)
          this.logic.remove(e.id)
          this.tileCache.delete(e.id)
          this.steering.delete(e.id)
          for (const r of e.rules ?? []) {
            this.fired.delete(r)
            this.clocks.delete(r)
          }
        }
      }
      this.scene.entities = this.scene.entities.filter((e) => this.map.has(e.id))
      if (this.scene.sun && this.pendingDelete.has(this.scene.sun)) delete this.scene.sun
      if (this.scene.volumes?.some((v) => v.owner && this.pendingDelete.has(v.owner))) {
        this.scene.volumes = this.scene.volumes.filter((v) => !v.owner || !this.pendingDelete.has(v.owner))
        this.scene = this.scenes.refresh()
      }
      for (const e of this.scene.entities) {
        const c = e.camera
        if (c?.volumeAnchor && this.pendingDelete.has(c.volumeAnchor)) delete c.volumeAnchor
        if (c?.cameraStack?.some((id) => this.pendingDelete.has(id)))
          c.cameraStack = c.cameraStack.filter((id) => !this.pendingDelete.has(id))
      }
      this.pendingDelete.clear()
    }
  }
  private updateCamera() {
    const cam = this.camera,
      c = cam?.camera,
      follow = c && this.find(c.follow)
    if (cam && follow) this.kernel.follow(cam, follow)
    this.firstPersonCamera()
    this.input.finishStep()
    this.players.finishStep()
  }
  step() {
    // A lista de objetos é um retrato do começo do passo. Prefabs criados
    // por scripts entram na simulação no próximo passo, como na VM gerenciada.
    let active: Entity[], player: Entity | undefined
    const bodies: Entity[] = []
    const dimensions = this.plane + 1
    this.kernel.simulate(
      this.status === 'playing',
      !!this.pendingScene,
      this.frame,
      dimensions,
      this.scene.gravity,
      (phase, frame, time, contacts) => {
        switch (phase) {
          case Phase.Begin:
            this.terrainContacts.begin()
            this.meshContacts.begin()
            this.jointSurfaces.clear()
            this.frame = frame
            this.time = time
            this.input.beginStep(STEP)
            this.players.beginStep(STEP)
            if (this.until <= time) this.message = ''
            active = this.scene.entities.filter((e) => enabled(e, this.map))
            this.interpolation.start(active)
            this.syncManaged()
            player = this.player
            break
          case Phase.Input:
            this.interact(active, player)
            break
          case Phase.Controllers:
            for (const e of active)
              if (e.controller && simulated(e, this.scene.mode))
                this.kernel.control(e, this.input, this.plane, this.ground.has(e.id))
            break
          case Phase.Scripts:
            this.api?.Tick(STEP, time, frame)
            break
          case Phase.Update:
            this.updateObjects(active, bodies, player)
            break
          case Phase.Navigation:
            for (const e of active)
              if (
                e.agent &&
                simulated(e, this.scene.mode) &&
                enabled(e, this.map) &&
                !this.pendingDelete.has(e.id)
              )
                this.steer(e, bodies)
            break
          case Phase.Pack:
            this.queryTransforms.commit2D(this.interpolation)
            this.physics.prepareMoves2D(bodies, STEP)
            this.forces.flush(bodies, this.scene.mode, STEP)
            this.torques.flush(bodies, this.kernel, STEP)
            if (this.listenSpeed) {
              this.beforeSolve.clear()
              this.spinBeforeSolve.clear()
              for (const b of bodies) {
                if (b.collider && b.collider.type !== 'static') {
                  this.beforeSolve.set(b.id, [...b.collider.velocity])
                  if (b.collider.angularVelocity && dimensions === 3)
                    this.spinBeforeSolve.set(b.id, [...b.collider.angularVelocity])
                }
              }
            }
            this.terrainContacts.capture(bodies,this.physics)
            this.meshContacts.capture(bodies,this.physics)
            this.physics.prepare(this.kernel, dimensions)
            return this.kernel.pack(bodies, dimensions, this.physics, this.jointSurfaces)
          case Phase.Contacts:
            this.deliverContacts(bodies, contacts)
            break
          case Phase.Score:
            for (const e of active)
              if ((e.rules || e.logic?.enabled) && enabled(e, this.map) && !this.pendingDelete.has(e.id))
                this.trigger(e, 'score')
            break
          case Phase.Late:
            this.api?.Late()
            break
          case Phase.Cleanup:
            this.cleanup()
            break
          case Phase.Camera:
            this.updateCamera()
            this.interpolation.finish(this.scene.mode, STEP)
            break
          case Phase.Transition: {
            const key = this.pendingScene
            this.pendingScene = ''
            if (key === '$restart') this.restart()
            else if (key) this.load(key)
            else if (this.scenes.pending) {
              const volumes = this.scene.volumes
              const added = this.scenes.commit(this.pendingDelete)
              this.queryTransforms.register(added)
              // O transporte incremental de poses não inclui perfis de cor.
              if (volumes !== this.scene.volumes) this.scene = this.scenes.refresh()
              this.cleanup()
              for (const e of added) if (enabled(e, this.map) && this.map.has(e.id)) this.start(e)
              this.syncManaged()
            }
            break
          }
          default:
            throw Error('Fase desconhecida no núcleo de simulação.')
        }
      },
    )
  }
}
