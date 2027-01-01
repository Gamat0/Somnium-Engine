// SPDX-License-Identifier: MIT
import type { Project } from './model'
import { padButtons } from './input-actions'
import { sharedKernel } from './kernel'
import { axisName, presetAxes, strongest, VirtualAxis } from './input-axes'
import type { Devices, InputAxis, PadSample } from './input-axes'

const zero = () => [0, 0]
const finite = (v: number | undefined) => (v !== undefined && Number.isFinite(v) ? v : 0)
const stick = (v: number | undefined) => Math.max(-1, Math.min(1, finite(v)))
const pair = (v?: number[]) => [finite(v?.[0]), finite(v?.[1])]
type Sample = Devices & {
  held: string[]
  taps: string[]
  pointer: number[]
  pad: number[]
  look: number[]
  rightStick: number[]
}

export class Input {
  held = new Set<string>()
  taps = new Set<string>()
  pointer = zero()
  pad = zero()
  look = zero()
  rightStick = zero()
  mouseDelta = zero()
  scroll = zero()
  mousePresent = true
  inputString = ''
  gamepads: (PadSample | null)[] = []
  resetAxes = false
  multiTouch = true
  touchSupported = false
  touches: NonNullable<Devices['touches']> = []
  private keys: Map<string, string[]>
  private additional = new Set<string>()
  private previous = new Set<string>()
  private axes = new Map<string, VirtualAxis[]>()
  private custom = new Set<string>()
  private suppressed = false
  private active = new Set<string>()
  private prior = new Set<string>()
  private hits = new Set<string>()
  private prepared = false
  constructor(bindings: Project['input'], actions?: Project['inputActions'], axes?: Project['inputAxes']) {
    this.keys = new Map(
      Object.entries(bindings).map(([k, v]) => [
        k,
        v
          .split(',')
          .map((x) => x.trim())
          .filter(Boolean)
          .concat('pad:' + k),
      ]),
    )
    for (const { name, bindings: codes } of actions ?? []) {
      this.additional.add(name)
      this.keys.set(
        name,
        codes
          .split(',')
          .map((code) => code.trim())
          .filter(Boolean),
      )
    }
    const add = (def: InputAxis, preset: boolean) => {
      const name = axisName(def.name)
      if (!this.axes.has(name)) this.axes.set(name, [])
      this.axes.get(name)!.push(new VirtualAxis(def, preset))
    }
    for (const a of axes ?? []) {
      this.custom.add(axisName(a.name))
      add(a, false)
    }
    for (const a of presetAxes) if (!this.custom.has(a.name) && !this.additional.has(a.name)) add(a, true)
  }
  press(code: string) {
    if (!this.held.has(code)) this.taps.add(code)
    this.held.add(code)
  }
  release(code: string) {
    this.held.delete(code)
  }
  assigned(code: string) {
    return (
      Array.from(this.keys.values()).some((keys) => keys.includes(code)) ||
      Array.from(this.axes.values()).some((group) =>
        group.some((a) => !a.preset && (a.positive.includes(code) || a.negative.includes(code))),
      )
    )
  }
  private matches(action: string, set: Set<string>) {
    return (
      (set.has(action) && !this.additional.has(action)) || !!this.keys.get(action)?.some((k) => set.has(k))
    )
  }
  private isHeld = (code: string) => this.matches(code, this.held)
  private wasTapped = (code: string) => this.matches(code, this.taps)
  has(action: string, tap = false) {
    if (this.suppressed) return false
    const name = axisName(action)
    if (this.prepared && this.axes.has(name) && !this.additional.has(action)) {
      if (tap && !this.custom.has(name) && this.keys.has(action) && this.wasTapped(action)) return true
      return tap
        ? !this.prior.has(name) && (this.hits.has(name) || this.active.has(name))
        : this.active.has(name)
    }
    if (!tap) return this.isHeld(action)
    // Uma nova pressão de uma ação clássica pode ocorrer logo após a soltura,
    // antes da próxima amostra. Só as ações adicionais agrupam as alternativas.
    if (!this.additional.has(action)) return this.wasTapped(action)
    return !this.matches(action, this.previous) && (this.wasTapped(action) || this.isHeld(action))
  }
  released(action: string) {
    if (this.suppressed) return false
    const name = axisName(action)
    if (this.prepared && this.axes.has(name) && !this.additional.has(action))
      return !this.active.has(name) && (this.prior.has(name) || this.hits.has(name))
    if (this.matches(action, this.held))
      return !this.keys.has(action) && this.previous.has(action) && this.taps.has(action)
    return this.matches(action, this.previous) || this.matches(action, this.taps)
  }
  get anyKey() {
    return !this.suppressed && this.held.size > 0
  }
  get anyKeyDown() {
    return !this.suppressed && !this.previous.size && (this.taps.size > 0 || this.held.size > 0)
  }
  private analog = (a: InputAxis) => {
    if (a.type === 'mouse') return a.axis < 2 ? this.mouseDelta[a.axis] : this.scroll[3 - a.axis]
    let result = 0
    for (let i = 0; i < this.gamepads.length; i++) {
      const g = this.gamepads[i]
      if (!g || (a.joyNum && a.joyNum !== i + 1)) continue
      result = strongest(
        result,
        stick(g.axes[a.axis] ?? (a.axis === 4 || a.axis === 5 ? g.buttons[a.axis + 2] : 0)),
      )
    }
    // Roteiros de teste antigos e controles da partida em rede chegam sem a lista de dispositivos.
    if (!this.gamepads.some(Boolean) && a.joyNum <= 1) {
      result = stick(
        [this.pad[0], -this.pad[1], ...this.rightStick, +this.isHeld('pad:lt'), +this.isHeld('pad:rt')][
          a.axis
        ],
      )
    }
    return result
  }
  axis(axis: string, raw = false) {
    if (this.suppressed) return 0
    const name = axisName(axis)
    const entries = this.axes.get(name)
    if (!entries) return this.keys.has(name) ? +this.isHeld(name) : 0
    let value = 0
    for (const a of entries) value = strongest(value, raw ? a.raw : a.value)
    return value || 0
  }
  // O controlador de personagem sempre usa entrada instantânea. Conserve a soma do
  // direcional e do analógico em projetos sem personalização de movimento.
  movement(axis: 'x' | 'y') {
    if (this.suppressed) return 0
    if (this.custom.has(axisName(axis))) return this.axis(axis, true)
    const y = axis === 'y'
    return stick(+this.has(y ? 'up' : 'right') - +this.has(y ? 'down' : 'left') + this.pad[y ? 1 : 0])
  }
  private virtualKeys = new Set<string>()
  private buttons() {
    const add = (code: string, tap = false) => {
      if (!this.held.has(code)) this.virtualKeys.add(code)
      if (!tap) this.held.add(code)
      if (tap || !this.previous.has(code)) this.taps.add(code)
    }
    const connected = this.gamepads.some(Boolean)
    for (let i = 0; i < this.gamepads.length; i++) {
      const g = this.gamepads[i]
      if (!g) continue
      for (let j = 0; j < Math.min(20, g.buttons.length); j++) {
        if (!(g.buttons[j] >= 0.5)) continue
        add('Joystick' + (i + 1) + 'Button' + j)
        add('JoystickButton' + j)
        if (j < padButtons.length) add(padButtons[j])
      }
    }
    // Partidas locais, toques e replays antigos trazem apenas pad:*.
    if (!connected)
      for (let i = 0; i < padButtons.length; i++) {
        const code = padButtons[i]
        if (!this.held.has(code) && !this.taps.has(code)) continue
        add('JoystickButton' + i, !this.held.has(code))
        add('Joystick1Button' + i, !this.held.has(code))
      }
  }
  beginStep(dt: number) {
    this.buttons()
    this.prepared = true
    this.active.clear()
    this.hits.clear()
    for (const [name, axes] of this.axes) {
      for (const a of axes) {
        a.update(dt, this.isHeld, this.analog)
        if (a.raw) this.active.add(name)
        if (a.definition.type === 'buttons') {
          if (a.positive.some(this.isHeld) || a.negative.some(this.isHeld)) this.active.add(name)
          if (a.positive.some(this.wasTapped) || a.negative.some(this.wasTapped)) this.hits.add(name)
        }
      }
    }
  }
  private resetHistory() {
    this.previous.clear()
    this.active.clear()
    this.prior.clear()
    this.hits.clear()
    for (const axes of this.axes.values()) for (const a of axes) a.raw = a.value = 0
  }
  reset() {
    // Uma tecla mantida durante o reset não produz uma segunda borda no passo seguinte.
    for (const axes of this.axes.values()) for (const a of axes) a.raw = a.value = 0
    this.suppressed = true
    this.takeTransient()
  }
  // Amostras de texto, roda, movimento e bordas pertencem a um único passo.
  takeTransient() {
    this.taps.clear()
    this.inputString = ''
    this.mouseDelta = zero()
    this.scroll = zero()
    this.look = zero()
    this.resetAxes = false
    this.touches = this.touches.filter((t) => t.phase < 3).map((t) => ({ ...t, phase: 2, dx: 0, dy: 0 }))
  }
  finishStep() {
    this.previous.clear()
    for (const code of this.held) this.previous.add(code)
    for (const code of this.virtualKeys) this.held.delete(code)
    this.virtualKeys.clear()
    this.prior.clear()
    for (const name of this.active) this.prior.add(name)
    this.prepared = false
    this.suppressed = false
    this.takeTransient()
  }
  receive(data: Sample) {
    if (data.resetAxes) this.clear()
    this.held = new Set(data.held)
    this.taps = new Set(data.taps)
    this.pad = pair(data.pad)
    this.look = pair(data.look)
    this.pointer = pair(data.pointer)
    this.rightStick = pair(data.rightStick)
    this.mouseDelta = pair(data.mouseDelta)
    this.scroll = pair(data.scroll)
    this.inputString = data.inputString?.slice(0, 1024) ?? ''
    this.gamepads = data.gamepads?.slice(0, 8) ?? []
    this.mousePresent = data.mousePresent ?? true
    this.touchSupported = data.touchSupported ?? false
    this.touches = data.touches?.slice(0, 32) ?? []
  }
  get joystickNames() {
    const names = this.gamepads.map((g) => g?.name?.slice(0, 256) ?? '')
    while (names.length && !names.at(-1)) names.pop()
    return names
  }
  poll() {
    const pads = navigator.getGamepads?.() ?? []
    this.gamepads = Array.from(pads.slice(0, 8), (g, i) => {
      if (!g?.connected) return null
      const axes = Array.from(g.axes.slice(0, 28), stick)
      const buttons = Array.from(g.buttons.slice(0, 20), (b, i) =>
        b ? (i === 6 || i === 7 ? Math.max(0, stick(b.value)) : +b.pressed) : 0,
      )
      if (g.mapping === 'standard' || axes.length <= 4) {
        axes[4] = buttons[6] ?? 0
        axes[5] = buttons[7] ?? 0
      }
      return { name: g.id || 'Controle ' + (i + 1), axes, buttons }
    })
    const pad = this.gamepads.find((g) => g)
    const axis = (i: number) => (Math.abs(pad?.axes[i] ?? 0) > 0.15 ? pad!.axes[i] : 0)
    this.pad = [axis(0), -axis(1)]
    this.rightStick = [axis(2), axis(3)]
    for (let i = 0; i < padButtons.length; i++) {
      const id = padButtons[i]
      if (this.gamepads.some((g) => (g?.buttons[i] ?? 0) >= 0.5)) this.press(id)
      else this.release(id)
    }
  }
  clear() {
    this.resetHistory()
    this.suppressed = this.prepared = false
    this.virtualKeys.clear()
    this.held.clear()
    this.takeTransient()
    this.resetAxes = true
    this.touches = []
    this.gamepads = []
    this.pad = zero()
    this.rightStick = zero()
  }
}
export const STEP = sharedKernel.stepSeconds
export class Clock {
  accumulator = 0
  dropped = 0
  reset() {
    this.accumulator = 0
  }
  advance(elapsed: number, step: () => void) {
    const count = sharedKernel.advance(this, elapsed)
    for (let i = 0; i < count; i++) step()
    return count
  }
}
