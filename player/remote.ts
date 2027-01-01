import type { BuiltScripts } from '../engine/managed'
import { ManagedWorker } from '../engine/managed'
import { clipCatalog } from '../engine/model-clips'
import type { World, Output } from '../engine/world'
import type { Inputs, RemoteFrame } from '../engine/managed-api'

export class RemoteSession {
  private worker = new ManagedWorker()
  private clicks: string[] = []
  private stopped = false
  private started = false
  constructor(
    private world: World,
    private output: Output,
  ) {}
  async start(assembly: BuiltScripts, saves: [string, number][]) {
    await this.worker.init()
    const project = { ...this.world.project, assets: [], cover: '', scripts: [] }
    const state = await this.worker.call<RemoteFrame>('start', {
      project,
      modelClips: clipCatalog(this.world.project),
      scene: this.world.scene.id,
      scripts: assembly,
      language: this.world.language,
      saves,
      playerPrefs: this.output.playerPrefs,
    })
    this.started = true
    this.apply(state)
  }
  click(id: string) {
    this.clicks.push(id)
  }
  async advance(count: number) {
    const input = this.world.input
    const data: Inputs = {
      cursorLock: this.world.cursor.effectiveMode,
      steps: count,
      held: [...input.held],
      taps: [...input.taps],
      pointer: input.pointer,
      pad: input.pad,
      look: input.look,
      rightStick: input.rightStick,
      resetAxes: input.resetAxes,
      mouseDelta: input.mouseDelta,
      scroll: input.scroll,
      inputString: input.inputString,
      mousePresent: input.mousePresent,
      gamepads: input.gamepads,
      touches: input.touches,
      touchSupported: input.touchSupported,
      clicks: this.clicks,
      language: this.world.language,
    }
    input.takeTransient()
    this.clicks = []
    const state = await this.worker.call<RemoteFrame>('tick', data, 5000)
    this.apply(state)
    return state.duration
  }
  async restart() {
    this.clicks = []
    this.world.input.clear()
    this.apply(await this.worker.call<RemoteFrame>('restart', {}, 8000))
  }
  private apply(state: RemoteFrame) {
    if (this.stopped) return
    this.world.display(state)
    if (state.playerPrefs !== undefined) this.output.savePlayerPrefs?.(state.playerPrefs)
    for (const e of state.events) {
      if (e.kind === 'log') this.output.log(e.text, e.error)
      if (e.kind === 'save') this.output.save?.(e.key, e.value)
      if (e.kind === 'sound') this.output.sound(e.source)
      if (e.kind === 'stop') this.output.stopSound(e.id, e.loopsOnly)
    }
  }
  dispose() {
    this.stopped = true
    if (!this.started || this.worker.closed) this.worker.dispose()
    else
      void this.worker.call('stop', {}, 1000).then(
        () => this.worker.dispose(),
        () => this.worker.dispose(),
      )
  }
}
