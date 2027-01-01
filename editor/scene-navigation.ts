// SPDX-License-Identifier: MIT
import { Vector2, MathUtils } from 'three'
import type { SceneCamera } from './scene-camera'

type Gesture = {
  mode: 'look' | 'orbit' | 'pan' | 'zoom'
  id: number
  button: number
  last: Vector2
  start: Vector2
  locked?: boolean
  relativePointer?: boolean
}
export type Flight = { speed: number; boost: boolean }
interface Hooks {
  state: () => { mode: 'scene' | 'camera'; tool: string; live: boolean }
  busy: () => boolean
  cancelPick: () => void
  mark: () => void
  flight: (value: Flight | undefined) => void
}

function point(ev: PointerEvent) {
  return new Vector2(ev.clientX, ev.clientY)
}

function consume(ev: Event) {
  ev.preventDefault()
  ev.stopImmediatePropagation()
}

// A órbita com Alt + clique esquerdo continua um arraste comum.
function rightRotation(g: Gesture) {
  return g.button === 2 && (g.mode === 'look' || g.mode === 'orbit')
}

// Só a vista que iniciou o gesto pode consumir teclas de voo. O roteamento
// acontece antes das alças de transformação, da pintura e dos atalhos da janela.
export class SceneNavigation {
  private gesture?: Gesture
  private pending?: Gesture
  private keys = new Set<string>()
  private boost = false
  private lastTime = 0
  private touches = new Map<number, Vector2>()

  constructor(
    private canvas: HTMLCanvasElement,
    private rig: SceneCamera,
    private hooks: Hooks,
    signal: AbortSignal,
  ) {
    const capture = { signal, capture: true }
    canvas.addEventListener('pointerdown', this.down, capture)
    canvas.addEventListener('pointermove', this.move, capture)
    canvas.addEventListener('mousemove', this.mouseMove, capture)
    canvas.addEventListener('pointerup', this.up, capture)
    canvas.addEventListener('pointercancel', this.up, capture)
    canvas.addEventListener('lostpointercapture', this.lost, capture)
    canvas.addEventListener('blur', this.stop, { signal })
    window.addEventListener('blur', this.stop, { signal })
    window.addEventListener('pagehide', this.stop, { signal })
    signal.addEventListener('abort', this.stop, { once: true })
    document.addEventListener(
      'pointerlockchange',
      () => {
        if (this.gesture?.locked && document.pointerLockElement !== canvas) this.stop()
      },
      { signal },
    )
    document.addEventListener('visibilitychange', this.stop, { signal })
    window.addEventListener('wheel', this.wheel, { ...capture, passive: false })
    window.addEventListener('keydown', this.keyDown, capture)
    window.addEventListener('keyup', this.keyUp, capture)
    // Conjuntos de botões emitem pointerup apenas na soltura do último.
    window.addEventListener(
      'mouseup',
      (e) => {
        if (this.gesture?.button === e.button) this.stop()
      },
      capture,
    )
  }

  private lock(g: Gesture) {
    if (!this.canvas.requestPointerLock || document.pointerLockElement || this.pending) return
    this.pending = g
    // A resposta pode chegar depois de soltar o botão, trocar de aba ou desmontar a vista.
    // Navegadores antigos retornam void e avisam o documento por eventos.
    const settle = () => {
      if (this.pending !== g) return
      this.pending = undefined
      document.removeEventListener('pointerlockchange', changed)
      document.removeEventListener('pointerlockerror', settle)
      if (document.pointerLockElement === this.canvas) {
        const active = this.gesture
        // Um segundo clique com o mesmo mouse pode vir antes de o navegador responder.
        if (active && rightRotation(active) && active.id === g.id) active.locked = true
        else document.exitPointerLock()
      } else if (this.gesture === g && !this.canvas.hasPointerCapture(g.id)) this.stop()
    }
    const changed = () => {
      if (document.pointerLockElement === this.canvas) settle()
    }
    try {
      const request = this.canvas.requestPointerLock()
      if (request) request.then(settle, settle)
      else {
        document.addEventListener('pointerlockchange', changed)
        document.addEventListener('pointerlockerror', settle)
      }
    } catch {
      settle()
    }
  }

  private down = (ev: PointerEvent) => {
    const { mode, tool, live } = this.hooks.state()
    if (mode !== 'scene' || this.hooks.busy()) return
    if (this.gesture || document.pointerLockElement === this.canvas) {
      consume(ev)
      return
    }
    this.canvas.focus({ preventScroll: true })
    this.rig.cancelTurn()
    const paint = tool === 'paint' && !live
    if (ev.pointerType === 'touch' && !paint) {
      this.touches.set(ev.pointerId, point(ev))
      if (this.touches.size > 1) {
        this.hooks.cancelPick()
        consume(ev)
      }
      return
    }
    const action =
      ev.button === 2 && !paint
        ? ev.altKey
          ? 'zoom'
          : this.rig.rightDrag
        : ev.button === 1
          ? 'pan'
          : ev.button === 0 && ev.altKey
            ? this.rig.flat
              ? 'pan'
              : 'orbit'
            : ev.button === 0 && tool === 'pan'
              ? 'pan'
              : undefined
    if (!action) return
    consume(ev)
    this.hooks.cancelPick()
    this.gesture = { mode: action, id: ev.pointerId, last: point(ev), start: point(ev), button: ev.button }
    this.canvas.setPointerCapture(ev.pointerId)
    this.canvas.dataset.motion = action
    if (action === 'look') {
      this.boost = ev.shiftKey
      this.lastTime = performance.now()
      this.feedback()
    }
    if (rightRotation(this.gesture) && ev.pointerType === 'mouse') this.lock(this.gesture)
  }

  private move = (ev: PointerEvent) => {
    const g = this.gesture
    if (!g || ev.pointerId !== g.id) {
      if (ev.pointerType === 'touch' && this.touches.has(ev.pointerId)) this.touch(ev)
      return
    }
    consume(ev)
    if (!(ev.buttons & [1, 4, 2][g.button])) {
      this.stop()
      return
    }
    if (g.locked && document.pointerLockElement !== this.canvas) {
      this.stop()
      return
    }
    if (rightRotation(g) && document.pointerLockElement === this.canvas) {
      // O navegador fixa clientX/clientY. Use um único fluxo de deltas por gesto.
      if (ev.movementX || ev.movementY) g.relativePointer = true
      this.relative(g, ev)
      return
    }
    const dx = ev.clientX - g.last.x
    const dy = ev.clientY - g.last.y
    if (g.mode === 'zoom') {
      const box = this.canvas.getBoundingClientRect()
      this.rig.zoom(
        0.85 ** ((dx - dy) * 0.034),
        (2 * (g.start.x - box.left)) / box.width - 1,
        1 - (2 * (g.start.y - box.top)) / box.height,
      )
    } else this.rig.drag(g.mode, dx, dy)
    g.last.copy(point(ev))
    this.hooks.mark()
  }

  private relative(g: Gesture, ev: MouseEvent) {
    if (g.mode === 'zoom' || (!ev.movementX && !ev.movementY)) return
    this.rig.drag(g.mode, ev.movementX, ev.movementY)
    this.hooks.mark()
  }

  // Alguns navegadores só entregam MouseEvent durante o bloqueio.
  private mouseMove = (ev: MouseEvent) => {
    const g = this.gesture
    if (!g?.locked || g.relativePointer || document.pointerLockElement !== this.canvas) return
    consume(ev)
    if (ev.buttons & 2) this.relative(g, ev)
    else this.stop()
  }

  private touch(ev: PointerEvent) {
    const prev = this.touches.get(ev.pointerId)!
    const next = point(ev)
    this.touches.set(ev.pointerId, next)
    if (this.hooks.busy()) return
    const other = Array.from(this.touches.values()).find((p) => p !== next)
    const delta = next.clone().sub(prev)
    if (other) {
      const box = this.canvas.getBoundingClientRect()
      const middle = prev.clone().lerp(other, 0.5)
      const ratio = Math.max(1, prev.distanceTo(other)) / Math.max(1, next.distanceTo(other))
      this.rig.zoom(
        ratio,
        (2 * (middle.x - box.left)) / box.width - 1,
        1 - (2 * (middle.y - box.top)) / box.height,
      )
      this.rig.drag('pan', delta.x / 2, delta.y / 2)
    } else if (this.hooks.state().tool === 'pan') this.rig.drag('pan', delta.x, delta.y)
    else if (!this.rig.flat) this.rig.drag('orbit', delta.x, delta.y)
    else return
    this.hooks.cancelPick()
    this.hooks.mark()
    consume(ev)
  }

  private up = (ev: PointerEvent) => {
    this.touches.delete(ev.pointerId)
    if (this.gesture?.id !== ev.pointerId) return
    consume(ev)
    this.stop()
  }

  private lost = (ev: PointerEvent) => {
    this.touches.delete(ev.pointerId)
    const g = this.gesture
    // Pointer Lock libera implicitamente a captura de ponteiro do arraste.
    if (g?.id !== ev.pointerId || g.locked) return
    if (rightRotation(g) && this.pending?.id === ev.pointerId) return
    this.stop()
  }

  stop = () => {
    this.touches.clear()
    const g = this.gesture
    if (!g) return
    this.gesture = undefined
    this.keys.clear()
    this.boost = false
    delete this.canvas.dataset.motion
    if ((g.locked || this.pending === g) && document.pointerLockElement === this.canvas)
      document.exitPointerLock()
    if (this.canvas.hasPointerCapture(g.id)) this.canvas.releasePointerCapture(g.id)
    if (g.mode === 'look') this.hooks.flight(undefined)
  }

  private feedback() {
    this.hooks.flight({ speed: this.rig.flightSpeed(this.boost), boost: this.boost })
  }

  private wheel = (ev: WheelEvent) => {
    const look = this.gesture?.mode === 'look'
    if (!look && ev.target !== this.canvas) return
    if (this.hooks.state().mode !== 'scene' || this.hooks.busy()) return
    consume(ev)
    if (this.gesture?.button === 2 && (this.gesture.mode === 'orbit' || this.gesture.mode === 'zoom')) return
    // Equivalência aproximada entre roda, trackpad, linhas e páginas.
    const unit = ev.deltaMode === 1 ? 1 / 3 : ev.deltaMode === 2 ? 1 : 1 / 100
    const steps = MathUtils.clamp(ev.deltaY * unit, -4, 4)
    if (!steps) return
    if (look) {
      this.rig.adjustSpeed(steps)
      this.feedback()
    } else {
      const box = this.canvas.getBoundingClientRect()
      this.rig.zoom(
        1.18 ** steps,
        (2 * (ev.clientX - box.left)) / box.width - 1,
        1 - (2 * (ev.clientY - box.top)) / box.height,
      )
      this.hooks.mark()
    }
  }

  private keyDown = (ev: KeyboardEvent) => {
    if (!this.gesture) return
    if (ev.key === 'Escape') {
      consume(ev)
      this.stop()
      return
    }
    if (!rightRotation(this.gesture) || ev.ctrlKey || ev.metaKey || ev.altKey) return
    if (!/^(Key[WASDQE]|ShiftLeft|ShiftRight)$/.test(ev.code)) return
    consume(ev)
    if (this.gesture.mode !== 'look') return
    if (ev.key === 'Shift') {
      if (!this.boost) {
        this.boost = true
        this.feedback()
      }
    } else this.keys.add(ev.code)
  }

  private keyUp = (ev: KeyboardEvent) => {
    this.keys.delete(ev.code)
    if (this.gesture?.mode === 'look' && ev.key === 'Shift') {
      this.boost = ev.shiftKey
      this.feedback()
    }
  }

  tick(now: number) {
    if (this.gesture?.mode === 'look') {
      const dt = MathUtils.clamp((now - this.lastTime) / 1000, 0, 0.06)
      this.lastTime = now
      if (this.keys.size && this.rig.fly(this.keys, this.boost, dt)) this.hooks.mark()
    }
    if (this.rig.animate(now)) this.hooks.mark()
  }
}
