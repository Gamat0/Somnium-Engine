// SPDX-License-Identifier: MIT
import type { Session } from './session'
import type { CursorMode, CursorShape } from '../engine/cursor'

// A imagem PNG preserva o alfa e a ordem das linhas tanto no CSS quanto no HUD.
function cursorImage(shape: CursorShape) {
  const { width, height, rgba } = shape
  const canvas = document.createElement('canvas')
  canvas.width = width
  canvas.height = height
  const ctx = canvas.getContext('2d')
  if (!ctx) return ''
  const pixels = ctx.createImageData(width, height)
  const bytes = atob(rgba)
  for (let i = 0; i < bytes.length; ++i) pixels.data[i] = bytes.charCodeAt(i)
  ctx.putImageData(pixels, 0, 0)
  return 'url("' + canvas.toDataURL() + '")'
}

// O navegador oculta o cursor nativo em Pointer Lock. Desenhamos uma seta no
// quadro e usamos a mesma posição para o HUD e para a seleção de objetos 3D.
export class GamePointer {
  private events = new AbortController()
  private canvas: HTMLCanvasElement
  private arrow = document.createElement('div')
  private host: HTMLElement
  private size = new ResizeObserver(() => {
    if (this.captured || this.shape?.software) this.drawArrow()
  })
  private enabled = false
  private fallback: CursorMode = 0
  private mode: CursorMode = 0
  private requested?: CursorMode | null
  private shape: CursorShape | null = null
  private image = ''
  private visible = true
  private mouse?: { clientX: number; clientY: number }
  private captured = false
  private playing = false
  private pending = false
  private wanted = false
  private denied = false
  private suspended = false
  private x = 0
  private y = 0

  constructor(
    private game: Session,
    private fps: boolean,
  ) {
    const { root, frame } = game
    this.canvas = frame.querySelector('canvas')!
    this.host = root.closest<HTMLElement>('.game-host') ?? root
    this.size.observe(this.canvas)
    this.size.observe(this.host)
    this.arrow.className = 'game-pointer'
    this.arrow.hidden = true
    this.arrow.setAttribute('aria-hidden', 'true')
    frame.append(this.arrow)
    const opts = { signal: this.events.signal }
    const capture = { ...opts, capture: true }
    document.addEventListener(
      'pointerlockchange',
      () => {
        if (this.captured && !this.locked && !this.pending) this.changed()
      },
      opts,
    )
    window.addEventListener('blur', this.suspend, opts)
    // Sem Pointer Lock a seta por software precisa acompanhar também o HUD.
    const track = (ev: PointerEvent) => {
      if (this.locked || ev.pointerType !== 'mouse') return
      this.mouse = ev.type === 'pointerleave' ? undefined : { clientX: ev.clientX, clientY: ev.clientY }
      if (this.suspended && ev.type === 'pointerdown' && ev.button === 0) {
        this.suspended = false
        this.draw()
      }
      if (this.shape?.software) this.drawArrow()
    }
    frame.addEventListener('pointermove', track, capture)
    frame.addEventListener('pointerdown', track, capture)
    frame.addEventListener('pointerenter', track, opts)
    frame.addEventListener('pointerleave', track, opts)
    root.addEventListener(
      'focusout',
      (ev) => {
        if (!root.contains(ev.relatedTarget as Node | null)) this.suspend()
      },
      opts,
    )
    root.addEventListener(
      'keydown',
      (ev) => {
        if (
          ev.key !== 'Escape' ||
          (!this.locked && !this.pending && !ev.repeat && (this.visible || this.suspended))
        )
          return
        ev.stopPropagation()
        ev.preventDefault()
        this.suspend()
      },
      capture,
    )
    this.canvas.addEventListener(
      'pointerdown',
      (ev) => {
        if (ev.pointerType !== 'mouse' || ev.button !== 0) return
        if (!this.locked) {
          root.focus()
          this.request(ev)
          if (this.mode === 1 && this.pending) {
            ev.preventDefault()
            ev.stopImmediatePropagation()
          }
          return
        }
        if (this.aiming) return
        const { clientX, clientY } = this.place()
        // A área de arraste de uma divisória cobre alguns pixels do jogo.
        // Durante a captura, use o primeiro elemento da prévia sob a seta.
        const button = document
          .elementsFromPoint(clientX, clientY)
          .find((el) => frame.contains(el))
          ?.closest('button')
        if (button && frame.contains(button)) {
          ev.preventDefault()
          ev.stopImmediatePropagation()
          button.click()
        }
      },
      capture,
    )
  }

  enable(value: boolean, confine: boolean) {
    this.enabled = value
    this.fallback = confine ? (this.fps ? 1 : 2) : 0
    this.running(this.playing)
  }

  running(value: boolean) {
    if (value && !this.playing) this.suspended = false
    this.playing = value
    const cursor = this.game.world.cursor
    const active = this.playing && this.enabled
    const mode = active ? (cursor.mode ?? this.fallback) : 0
    // A intenção do script é persistente. Perder a captura não é uma nova
    // solicitação, mesmo quando o Worker envia o estado todos os quadros.
    if (this.mode !== mode || this.requested !== cursor.mode) {
      const switched = this.mode !== mode
      this.mode = mode
      this.requested = cursor.mode
      this.denied = false
      this.suspended = false
      if (!mode) this.release()
      else if (this.captured && this.locked) {
        // Confined e Locked compartilham o mesmo Pointer Lock do navegador.
        if (switched) {
          const b = this.canvas.getBoundingClientRect()
          this.x = b.width / 2
          this.y = b.height / 2
        }
        this.changed()
      } else {
        cursor.report(0)
        this.request()
      }
    }
    const visible = !active || cursor.visible
    const shape = active ? cursor.shape : null
    const old = this.shape
    if (visible === this.visible && shape === old) return
    this.visible = visible
    this.shape = shape
    if (old?.width !== shape?.width || old?.height !== shape?.height || old?.rgba !== shape?.rgba)
      this.image = shape ? cursorImage(shape) : ''
    this.arrow.classList.toggle('custom', !!this.image)
    this.arrow.style.backgroundImage = this.image
    this.arrow.style.width = shape ? shape.width + 'px' : ''
    this.arrow.style.height = shape ? shape.height + 'px' : ''
    this.draw()
  }

  private draw() {
    const { style } = this.game.frame
    const shape = this.shape
    const software = !!this.image && shape?.software
    if (!this.enabled || !this.playing || this.suspended) style.removeProperty('--sn-cursor')
    else if (this.captured || !this.visible || software) style.setProperty('--sn-cursor', 'none')
    else if (shape && this.image)
      style.setProperty('--sn-cursor', this.image + ' ' + shape.hotX + ' ' + shape.hotY + ', auto')
    else style.removeProperty('--sn-cursor')
    this.drawArrow()
  }

  private drawArrow() {
    this.arrow.hidden =
      this.suspended ||
      !this.visible ||
      (this.captured ? this.mode !== 2 : !this.shape?.software || !this.image || !this.mouse)
    if (this.arrow.hidden) return
    if (this.captured) this.place()
    else if (this.mouse) {
      const { left, top, right, bottom } = this.canvas.getBoundingClientRect()
      const { clientX, clientY } = this.mouse
      this.arrow.hidden = clientX < left || clientX >= right || clientY < top || clientY >= bottom
      this.position(clientX - left, clientY - top)
    }
  }

  get aiming() {
    return this.mode === 1 && this.captured && this.locked
  }

  get waitingForClick() {
    return (
      this.mode === 1 &&
      !this.denied &&
      this.enabled &&
      this.playing &&
      !this.aiming &&
      !!this.canvas.requestPointerLock
    )
  }

  private get locked() {
    return document.pointerLockElement === this.canvas
  }

  private request(ev?: PointerEvent) {
    if (
      !this.mode ||
      this.denied ||
      this.pending ||
      document.pointerLockElement ||
      !this.canvas.requestPointerLock ||
      !document.hasFocus() ||
      document.hidden ||
      !this.game.root.contains(document.activeElement) ||
      (!ev && !matchMedia('(any-pointer: fine)').matches)
    )
      return
    const b = this.canvas.getBoundingClientRect()
    if (!b.width || !b.height) return
    this.x = ev ? ev.clientX - b.left : b.width / 2
    this.y = ev ? ev.clientY - b.top : b.height / 2
    this.pending = this.wanted = true
    const failed = () => {
      // Sem ativação, tente de novo no primeiro clique. Se até o clique for
      // negado, mantenha o controle convencional até a próxima retomada.
      this.denied = this.mode === 1 && !!ev && this.wanted
      this.pending = this.wanted = false
      this.game.world.cursor.report(0)
    }
    try {
      const request = this.canvas.requestPointerLock()
      if (request) request.then(this.changed, failed)
      else {
        // A API sem Promise pode responder depois que o usuário parou o teste.
        // Mantenha a escuta só até essa resposta para poder devolver o mouse.
        const wait = new AbortController()
        const signal = wait.signal
        document.addEventListener(
          'pointerlockchange',
          () => {
            if (!this.locked) return
            wait.abort()
            this.changed()
          },
          { signal },
        )
        document.addEventListener(
          'pointerlockerror',
          () => {
            wait.abort()
            failed()
          },
          { signal },
        )
      }
    } catch {
      failed()
    }
  }

  private changed = () => {
    this.pending = false
    if (!this.locked) {
      if (this.captured) this.suspended = true
      this.wanted = false
      this.reset()
      return
    }
    if (!this.wanted || this.events.signal.aborted) {
      this.release()
      return
    }
    this.captured = true
    this.game.world.cursor.report(this.mode)
    if (this.aiming) this.game.world.input.pointer = [0, 0]
    this.draw()
  }

  private place() {
    const b = this.canvas.getBoundingClientRect()
    const visible = this.host.getBoundingClientRect()
    const right = Math.min(b.right, visible.right) - b.left
    const bottom = Math.min(b.bottom, visible.bottom) - b.top
    this.x = Math.max(0, visible.left - b.left, Math.min(this.x, right - 1))
    this.y = Math.max(0, visible.top - b.top, Math.min(this.y, bottom - 1))
    // A ponta marca o clique. Inverta o desenho para que continue visível nas bordas.
    this.arrow.classList.toggle('flip-x', !this.shape && right - this.x < 15)
    this.arrow.classList.toggle('flip-y', !this.shape && bottom - this.y < 21)
    this.position(this.x, this.y)
    return { clientX: b.left + this.x, clientY: b.top + this.y }
  }

  private position(x: number, y: number) {
    x -= this.shape?.hotX ?? 0
    y -= this.shape?.hotY ?? 0
    this.arrow.style.transform = 'translate(' + x + 'px,' + y + 'px)'
  }

  point(ev: PointerEvent) {
    if (!this.captured || !this.locked || this.mode !== 2 || ev.pointerType === 'touch') return
    if (ev.type === 'pointermove') {
      this.x += ev.movementX
      this.y += ev.movementY
    }
    return this.place()
  }

  private reset() {
    if (this.captured) this.game.world.input.clear()
    this.captured = false
    this.game.world.cursor.report(0)
    this.draw()
  }

  // Esc e perda de foco também precisam liberar um ponteiro oculto pelo script,
  // mesmo com lockState = None. Não altere a preferência do próprio jogo.
  private suspend = () => {
    this.suspended = true
    this.release()
  }

  private release = () => {
    this.wanted = false
    this.reset()
    if (this.locked) document.exitPointerLock()
  }

  dispose() {
    this.enabled = this.playing = this.visible = false
    this.release()
    this.size.disconnect()
    this.events.abort()
    this.arrow.remove()
  }
}
