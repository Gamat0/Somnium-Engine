import type { Project, Entity } from '../engine/model'
import { Mixer } from '../engine/audio'
import { Clock, STEP } from '../engine/input'
import { Stage } from '../engine/stage'
import type { Quality } from '../engine/stage'
import { World, enabled } from '../engine/world'
import type { Output } from '../engine/world'
import { interfaceText, languageName } from '../engine/locale'
import { classesOf, lookup } from '../engine/managed'
import type { BuiltScripts } from '../engine/managed'
import { RemoteSession } from './remote'
import { openPlayerPrefs } from './prefs-profile'
import { GamePointer } from './game-pointer'
import './game.css'

export interface Stats {
  fps: number
  ms: number
  step: number
  bodies: number
  draws: number
  triangles: number
  memory: number
  dropped: number
}
// As prévias dos modelos vivem apenas enquanto o quadro isolado do Hub estiver aberto.
function temporaryStorage() {
  const memory = new Map<string, string>()
  return () => ({
    getItem: (key: string) => memory.get(key) ?? null,
    setItem: (key: string, value: string) => {
      memory.set(key, value)
    },
    get length() {
      return memory.size
    },
    key: (i: number) => Array.from(memory.keys())[i] ?? null,
  })
}
export interface Hooks {
  transient?: boolean
  log?: (text: string, error?: boolean) => void
  pause?: (value: boolean) => void
  stats?: (s: Stats) => void
  exit?: () => void
}
const make = <K extends keyof HTMLElementTagNameMap>(tag: K, cls: string, parent: HTMLElement) => {
  const e = document.createElement(tag)
  e.className = cls
  parent.appendChild(e)
  return e
}
export function gameUi(node: HTMLElement, e: Entity, p: Project, label: string) {
  const u = e.ui!,
    style = node.style
  style.left = u.x + '%'
  style.top = u.y + '%'
  style.width = u.width + '%'
  style.height = u.height + '%'
  style.color = u.color
  style.backgroundColor =
    u.background +
    Math.round(u.opacity * 255)
      .toString(16)
      .padStart(2, '0')
  style.fontSize = (u.size * 100) / p.width + 'cqw'
  style.textAlign = u.align
  style.justifyContent = u.align === 'left' ? 'flex-start' : u.align === 'right' ? 'flex-end' : 'center'
  const a = u.type === 'image' && p.assets.find((a) => a.id === u.asset && a.kind === 'image')
  if (a) style.backgroundImage = 'url("' + a.data + '")'
  if (u.type === 'bar') {
    const t = Math.max(0, Math.min(100, Number(label) || 0))
    style.backgroundImage = 'linear-gradient(to right,' + u.color + ' ' + t + '%,transparent ' + t + '%)'
  }
  const text = u.type === 'button' || u.type === 'label' ? label : ''
  if (node.textContent !== text) node.textContent = text
}
export class Session {
  root: HTMLDivElement
  frame: HTMLDivElement
  stage: Stage
  world: World
  paused = false
  private mixer: Mixer
  private remote?: RemoteSession
  private options: HTMLDivElement
  private languages: HTMLSelectElement
  private quality: HTMLSelectElement
  private touchLabels = new Map<
    HTMLButtonElement,
    'up' | 'down' | 'left' | 'right' | 'jump' | 'fire' | 'use' | 'pause'
  >()
  private volume: HTMLInputElement
  private preferenceKey = ''
  private touch?: HTMLDivElement
  private loading: HTMLDivElement
  private terminal = false
  private clock = new Clock()
  private ui: HTMLDivElement
  private prompt: HTMLDivElement
  private hint: HTMLDivElement
  private result: HTMLDivElement
  private title: HTMLElement
  private action: HTMLButtonElement
  private views = new Map<Entity, HTMLElement>()
  private events = new AbortController()
  readonly gamePointer?: GamePointer
  private observer: ResizeObserver
  private raf = 0
  private last = 0
  private ready = false
  private frames = 0
  private lastStats = 0
  private duration = 0
  private steps = 0
  private dirty = true
  private dead = false
  constructor(
    host: HTMLElement,
    private p: Project,
    sceneId = p.start,
    private hooks: Hooks = {},
    code?: BuiltScripts,
  ) {
    this.root = make('div', 'sn-game', host)
    this.root.tabIndex = 0
    this.frame = make('div', 'sn-frame', this.root)
    const canvas = make('canvas', '', this.frame)
    const log = (text: string, error = false) => {
      this.hooks.log?.(text, error)
      if (error && !hooks.log) console.error(text)
    }
    this.stage = new Stage(
      canvas,
      (text) => log(text, true),
      () => {
        this.dirty = true
      },
    )
    this.mixer = new Mixer(p, (msg) => log(msg, true))
    const store = hooks.transient ? temporaryStorage() : () => localStorage
    const saveKey = 'somnium.player.' + (hooks.exit ? 'preview.' : 'release.') + p.id + '.'
    // Separado por projeto e por modo para não misturar testes e partidas.
    const changed = new Map<string, number>()
    const found = lookup(p)
    if (!code && found?.ok) code = classesOf(found, p)
    if (p.scripts.length && !code) throw Error('Compile os scripts C# novamente.')
    const cached: [string, number][] = []
    this.preferenceKey = 'somnium.settings.' + (hooks.exit ? 'preview.' : 'release.') + p.id
    let language = p.translations.locales[0],
      volume = 1
    try {
      const saved = JSON.parse(store().getItem(this.preferenceKey) ?? '{}')
      if (p.translations.locales.includes(saved.language)) language = saved.language
      if (['auto', 'performance', 'full'].includes(saved.quality)) this.stage.quality = saved.quality
      if (Number.isFinite(saved.volume)) volume = Math.max(0, Math.min(1, saved.volume))
      if (code)
        for (let i = 0; i < store().length; ++i) {
          const key = store().key(i)
          if (key?.startsWith(saveKey))
            cached.push([key.slice(saveKey.length), Number(store().getItem(key)) || 0])
        }
    } catch {}
    this.mixer.volume(volume * p.volume)
    const output: Output = {
      ...(code ? openPlayerPrefs(p.id, !!hooks.exit, log, store) : {}),
      language,
      log,
      sound: (e) => this.mixer.play(e),
      stopSound: (id, loopsOnly) => this.mixer.stop(id, loopsOnly),
      read: (key) => {
        if (changed.has(key)) return changed.get(key)!
        try {
          return Number(store().getItem(saveKey + key)) || 0
        } catch {
          return 0
        }
      },
      save: (key, v) => {
        if (!key || key.length > 80 || (changed.size >= 256 && !changed.has(key))) return false
        if (changed.get(key) === v) return true
        try {
          store().setItem(saveKey + key, String(v))
          changed.set(key, v)
          return true
        } catch {
          log('O perfil não permite salvar o progresso.', true)
          return false
        }
      },
    }
    this.world = new World(p, sceneId, output, !!code)
    if (code) this.remote = new RemoteSession(this.world, output)
    this.ui = make('div', 'sn-ui', this.frame)
    const status = make('div', 'sn-status', this.frame)
    this.prompt = make('div', 'sn-prompt', status)
    this.prompt.setAttribute('role', 'status')
    this.hint = make('div', 'sn-hint', status)
    this.loading = make('div', 'sn-loading', status)
    this.loading.hidden = !code
    this.loading.textContent = 'Iniciando C#…'
    this.loading.setAttribute('role', 'status')
    this.result = make('div', 'sn-result', status)
    this.title = make('strong', '', this.result)
    this.result.setAttribute('aria-live', 'polite')
    this.options = make('div', 'sn-options', this.result)
    this.languages = make('select', '', this.options)
    for (const code of p.translations.locales) {
      const option = make('option', '', this.languages)
      option.value = code
      option.textContent = languageName(code)
    }
    this.languages.hidden = p.translations.locales.length < 2
    this.languages.value = language
    this.quality = make('select', 'sn-quality', this.options)
    for (const code of ['auto', 'performance', 'full'] as const) {
      const option = make('option', '', this.quality)
      option.value = code
      option.textContent = interfaceText(p, language, code)
    }
    this.quality.value = this.stage.quality
    this.volume = make('input', '', this.options)
    this.volume.type = 'range'
    this.volume.min = '0'
    this.volume.max = '1'
    this.volume.step = '.01'
    this.volume.value = String(volume)
    const changedPrefs = () => {
      this.world.language = this.languages.value
      if (this.stage.quality !== this.quality.value) {
        this.stage.quality = this.quality.value as Quality
        this.resize()
      }
      this.mixer.volume(this.previewMuted ? 0 : this.volume.valueAsNumber * p.volume)
      try {
        store().setItem(
          this.preferenceKey,
          JSON.stringify({
            language: this.world.language,
            volume: this.volume.valueAsNumber,
            quality: this.stage.quality,
          }),
        )
      } catch {}
      this.dirty = true
    }
    this.quality.onchange = this.languages.onchange = this.volume.oninput = changedPrefs
    this.action = make('button', '', this.result)
    this.action.onclick = () => {
      if (this.paused) this.pause(false)
      else this.restart()
    }
    this.action.type = 'button'
    this.result.hidden = this.prompt.hidden = this.hint.hidden = true
    this.observer = new ResizeObserver(() => this.resize())
    this.observer.observe(this.root)
    this.resize()
    if (!hooks.transient && (hooks.exit || code || p.fpsMouse)) {
      this.gamePointer = new GamePointer(this, !!p.fpsMouse)
      if (!hooks.exit) this.gamePointer.enable(true, !!p.fpsMouse)
    }
    this.bind(canvas)
    if (!this.hooks.transient) this.root.focus()
    this.stage.sync(this.world.scene, p)
    void this.start(code, cached).catch(this.fail)
  }
  private fail = (reason: unknown) => {
    if (this.dead || this.terminal) return
    this.terminal = true
    this.gamePointer?.running(false)
    this.loading.hidden = true
    this.mixer.pause()
    this.remote?.dispose()
    this.hooks.log?.(String(reason), true)
    const error = make('div', 'sn-error', this.root)
    error.setAttribute('role', 'alert')
    error.textContent = String(reason)
  }
  private async start(code: BuiltScripts | undefined, saves: [string, number][]) {
    await Promise.all([Promise.allSettled([...this.stage.pending]), code && this.remote?.start(code, saves)])
    this.loading.hidden = true
    if (this.dead) return
    this.ready = true
    this.raf = requestAnimationFrame(this.loop)
  }
  private bind(canvas: HTMLCanvasElement) {
    const w = this.world
    const opts = { signal: this.events.signal }
    const input = w.input
    input.touchSupported = navigator.maxTouchPoints > 0
    input.mousePresent = !input.touchSupported || matchMedia('(any-pointer: fine)').matches
    const keyboardTarget = this.hooks.transient ? document.body : this.root
    keyboardTarget.addEventListener(
      'keydown',
      (ev) => {
        const modifier = /^(Alt|Control|Meta)(Left|Right)$/.test(ev.code)
        if (ev.isComposing || (ev.key === 'Tab' && !input.assigned('Tab'))) return
        if ((ev.altKey || ev.ctrlKey || ev.metaKey) && !modifier && !input.assigned(ev.code)) return
        if (ev.target instanceof HTMLButtonElement && ['Enter', 'Space'].includes(ev.code)) return
        if (
          (ev.target instanceof HTMLInputElement ||
            ev.target instanceof HTMLSelectElement ||
            ev.target instanceof HTMLTextAreaElement ||
            (ev.target instanceof HTMLElement && ev.target.isContentEditable)) &&
          !['Escape', 'KeyP'].includes(ev.code)
        )
          return
        if (ev.key === 'Escape' && this.hooks.exit) {
          this.hooks.exit()
          return
        }
        if ((ev.code === 'KeyP' || ev.key === 'Escape') && !input.assigned(ev.code)) {
          if (!ev.repeat && w.status === 'playing') this.pause(!this.paused)
        } else if (w.status !== 'playing' && ['KeyR', 'Enter'].includes(ev.code)) this.restart()
        else if (!this.paused) {
          if (!ev.repeat) input.press(ev.code)
          if (!ev.altKey && !ev.ctrlKey && !ev.metaKey && input.inputString.length < 1024) {
            input.inputString +=
              ev.key === 'Backspace'
                ? '\b'
                : ev.key === 'Enter'
                  ? '\n'
                  : Array.from(ev.key).length === 1
                    ? ev.key
                    : ''
          }
        }
        if (!this.paused) this.mixer.resume()
        if (ev.code !== 'F11' && ev.code !== 'F12') ev.preventDefault()
      },
      opts,
    )
    window.addEventListener('keyup', (ev) => w.input.release(ev.code), opts)
    window.addEventListener(
      'blur',
      () => {
        w.input.clear()
        if (this.ready && w.status === 'playing') this.pause(true)
      },
      opts,
    )
    document.addEventListener(
      'visibilitychange',
      () => {
        if (document.hidden && w.status === 'playing') this.pause(true)
      },
      opts,
    )
    const pointer = (ev: PointerEvent) => {
      const b = canvas.getBoundingClientRect()
      if (!b.width || !b.height) return
      if (this.gamePointer?.aiming && ev.pointerType !== 'touch') {
        w.input.pointer = [0, 0]
        return
      }
      const { clientX, clientY } = this.gamePointer?.point(ev) ?? ev
      w.input.pointer = [((clientX - b.left) / b.width) * 2 - 1, 1 - ((clientY - b.top) / b.height) * 2]
    }
    const touch = (ev: PointerEvent, phase: number) => {
      if (ev.pointerType !== 'touch' || this.paused) return
      const id = ev.pointerId | 0
      const previous = input.touches.find((t) => t.id === id)
      if (!previous && phase !== 0) return
      input.touchSupported = true
      pointer(ev)
      const x = (input.pointer[0] + 1) * this.p.width * 0.5,
        y = (input.pointer[1] + 1) * this.p.height * 0.5
      const sample = {
        id,
        x,
        y,
        dx: previous ? previous.dx + x - previous.x : 0,
        dy: previous ? previous.dy + y - previous.y : 0,
        phase: phase === 1 && previous?.phase === 0 ? 0 : phase,
        dt: STEP,
        pressure: ev.pressure,
        tapCount: 1,
      }
      if (previous) Object.assign(previous, sample)
      else if (input.touches.length < 32) input.touches.push(sample)
    }
    canvas.addEventListener(
      'wheel',
      (ev) => {
        if (this.paused) return
        const scale = ev.deltaMode === 1 ? 1 / 3 : ev.deltaMode === 2 ? 1 : 0.01
        input.scroll[0] += ev.deltaX * scale
        input.scroll[1] -= ev.deltaY * scale
        input.mousePresent = true
        ev.preventDefault()
      },
      { ...opts, passive: false },
    )
    canvas.addEventListener(
      'pointermove',
      (ev) => {
        if (ev.pointerType === 'mouse' && this.gamePointer?.waitingForClick) return
        pointer(ev)
        touch(ev, 1)
        if (!this.paused && ev.pointerType !== 'touch') {
          input.mousePresent = true
          input.mouseDelta[0] += ev.movementX
          input.mouseDelta[1] -= ev.movementY
        }
        if (
          !this.paused &&
          w.firstPerson &&
          (this.gamePointer?.aiming || ev.buttons & 2 || ev.pointerType === 'touch')
        ) {
          w.input.look[0] += ev.movementX
          w.input.look[1] += ev.movementY
        }
      },
      opts,
    )
    canvas.addEventListener(
      'pointerdown',
      (ev) => {
        this.root.focus()
        if (this.paused) return
        this.mixer.resume()
        pointer(ev)
        touch(ev, 0)
        if (ev.pointerType !== 'touch') input.mousePresent = true
        // A captura implícita de um toque continua até pointerup, mesmo fora da tela.
        // Só solicite captura explícita para ponteiros ativos que ainda não a possuem.
        if (
          ev.isTrusted &&
          !document.pointerLockElement &&
          (ev.pointerType === 'touch' || (w.firstPerson && ev.button === 2)) &&
          !canvas.hasPointerCapture(ev.pointerId)
        )
          canvas.setPointerCapture(ev.pointerId)
        w.input.press('Mouse' + ev.button)
        if (w.firstPerson && (ev.button === 2 || ev.pointerType === 'touch')) {
          return
        }
        if (ev.button !== 0) return
        const target = w.firstPerson
          ? w.aim()?.entity
          : this.stage.pick(w.input.pointer[0], w.input.pointer[1], this.stage.camera)
        if (target) {
          this.click(target.id)
          this.dirty = true
        }
      },
      opts,
    )
    window.addEventListener(
      'pointerup',
      (ev) => {
        touch(ev, 3)
        if (ev.pointerType !== 'touch' || !input.touches.some((t) => t.phase < 3))
          input.release('Mouse' + ev.button)
      },
      opts,
    )
    this.root.addEventListener('contextmenu', (ev) => ev.preventDefault(), opts)
    window.addEventListener(
      'pointercancel',
      (ev) => {
        if (ev.pointerType !== 'touch') {
          input.clear()
          return
        }
        touch(ev, 4)
        if (!input.touches.some((t) => t.phase < 3)) input.release('Mouse0')
      },
      opts,
    )
    if (navigator.maxTouchPoints > 0) {
      const pause = make('button', 'sn-pause', this.frame)
      pause.textContent = 'Ⅱ'
      pause.title = interfaceText(this.p, w.language, 'pause')
      this.touchLabels.set(pause, 'pause')
      pause.onclick = () => this.pause(true)
      const panel = (this.touch = make('div', 'sn-touch', this.frame))
      panel.hidden = true
      for (const group of [
        ['', 'up', '', 'left', 'down', 'right'],
        ['use', 'fire', 'jump'],
      ] as const) {
        const el = make('div', '', panel)
        for (const key of group) {
          if (!key) {
            make('span', '', el)
            continue
          }
          const btn = make('button', '', el)
          btn.textContent = (
            { up: '▲', down: '▼', left: '◀', right: '▶', jump: '↑', fire: '◎', use: 'E' } as Record<
              string,
              string
            >
          )[key]
          this.touchLabels.set(btn, key)
          btn.onpointerdown = (ev) => {
            if (this.paused) return
            this.mixer.resume()
            btn.setPointerCapture(ev.pointerId)
            w.input.press(key)
          }
          btn.onlostpointercapture = () => w.input.release(key)
        }
      }
    }
  }
  // Apenas a sessão hospedada no editor permite testar outros enquadramentos.
  // O mundo mantém o projeto original e o controle de volume do jogador.
  private previewMuted = false
  previewFrame(width: number, height: number, muted: boolean) {
    if (!this.hooks.exit || width <= 0 || height <= 0) return
    this.previewMuted = muted
    this.mixer.volume(muted ? 0 : this.volume.valueAsNumber * this.p.volume)
    if (this.p.width === width && this.p.height === height) return
    this.p = { ...this.p, width, height }
    this.resize()
    this.dirty = true
  }
  private resize() {
    const w = Math.max(
      1,
      Math.min(this.root.clientWidth, (this.root.clientHeight * this.p.width) / this.p.height),
    )
    const h = (w * this.p.height) / this.p.width
    this.frame.style.width = w + 'px'
    this.frame.style.height = h + 'px'
    this.stage.resize(Math.round(w), Math.round(h))
    this.dirty = true
  }
  pause(value: boolean) {
    this.paused = value
    if (!value) this.world.interpolation.clear()
    this.dirty = true
    this.world.input.clear()
    this.clock.reset()
    this.last = 0
    if (value) this.mixer.pause()
    else this.mixer.resume()
    this.root.focus()
    this.hooks.pause?.(value)
    if (value) this.gamePointer?.running(false)
  }
  private click(id: string) {
    if (this.remote) this.remote.click(id)
    else this.world.click(id)
  }
  step() {
    if (!this.ready || this.terminal) return
    if (!this.paused) this.pause(true)
    if (this.remote) {
      void this.remote
        .advance(1)
        .then(() => {
          if (!this.dead) this.render()
        })
        .catch(this.fail)
      return
    }
    this.world.step()
    this.render()
  }
  restart() {
    if (!this.ready || this.terminal) return
    const done = () => {
      if (!this.dead) {
        this.pause(false)
        this.render()
      }
    }
    if (this.remote) {
      void this.remote.restart().then(done).catch(this.fail)
      return
    }
    this.world.restart()
    done()
  }
  private render() {
    const w = this.world,
      p = this.p
    const motion =
      !this.paused && w.status === 'playing' ? w.interpolation.view(this.clock.accumulator / STEP) : undefined
    this.stage.sync(w.scene, p, motion)
    const fp = w.firstPerson
    this.frame.classList.toggle('sn-first', !!fp && !this.paused && w.status === 'playing')
    this.frame.classList.toggle('sn-covered', this.paused || w.status !== 'playing')
    this.gamePointer?.running(!this.paused && w.status === 'playing')
    if (this.touch) this.touch.hidden = !w.player || this.paused || w.status !== 'playing'
    if (this.frame.lang !== w.language) {
      this.frame.lang = w.language
      for (const [btn, key] of this.touchLabels) {
        btn.title = interfaceText(p, w.language, key)
        btn.setAttribute('aria-label', btn.title)
      }
      this.quality.title = interfaceText(p, w.language, 'quality')
      this.quality.setAttribute('aria-label', this.quality.title)
      for (const o of this.quality.options) o.textContent = interfaceText(p, w.language, o.value as Quality)
    }
    const avatar = fp && this.stage.items.get(fp.id)
    if (avatar) avatar.root.visible = false
    this.stage.draw(w.time)
    const all = new Map(w.scene.entities.map((e) => [e.id, e]))
    this.mixer.update(w.player ?? w.camera, all)
    this.prompt.hidden = !w.message
    if (this.prompt.textContent !== w.message) this.prompt.textContent = w.message
    const goal = w.label(p.goal)
    if (this.hint.textContent !== goal) this.hint.textContent = goal
    this.hint.hidden = !p.goal || w.time > 10 || navigator.maxTouchPoints > 0
    this.result.hidden = !this.paused && w.status === 'playing'
    this.quality.hidden = !!this.hooks.exit && this.paused
    if (this.paused && this.hooks.exit) this.result.hidden = this.languages.hidden
    this.ui.inert = this.paused || w.status !== 'playing'
    if (!this.result.hidden) {
      this.result.classList.toggle('sn-compact', !!this.hooks.exit && this.paused)
      this.options.hidden = !this.paused
      this.title.textContent = this.paused ? interfaceText(p, w.language, 'paused') : w.result
      this.action.textContent = interfaceText(p, w.language, this.paused ? 'resume' : 'restart')
      this.languages.title = interfaceText(p, w.language, 'language')
      this.languages.setAttribute('aria-label', this.languages.title)
      this.volume.title = interfaceText(p, w.language, 'volume')
      this.volume.setAttribute('aria-label', this.volume.title)
    }
    const seen = new Set<Entity>()
    for (const e of w.scene.entities)
      if (e.ui && enabled(e, all)) {
        let el = this.views.get(e)
        if (!el) {
          el = make(e.ui.type === 'button' ? 'button' : 'div', '', this.ui)
          el.onclick = () => {
            if (!this.paused) {
              this.mixer.resume()
              this.click(e.id)
              this.dirty = true
            }
            this.root.focus()
          }
          this.views.set(e, el)
        }
        seen.add(e)
        gameUi(el, e, p, w.label(e.ui.text))
      }
    for (const [e, el] of this.views)
      if (!seen.has(e)) {
        el.remove()
        this.views.delete(e)
      }
    this.dirty = false
  }
  private loop = async (now: number) => {
    if (this.dead || this.terminal) return
    const elapsed = this.last ? (now - this.last) / 1000 : 0
    this.last = now
    try {
      if ((!this.paused && this.world.status === 'playing') || this.dirty) {
        const t = performance.now()
        if (!this.paused) {
          this.world.input.poll()
          if (this.remote) {
            const count = this.clock.advance(elapsed, () => {})
            if (count) await this.remote.advance(count)
            if (this.dead) return
          } else this.clock.advance(elapsed, () => this.world.step())
        }
        this.steps += performance.now() - t
        this.render()
        this.frames++
        this.duration += performance.now() - t
      }
      if (now - this.lastStats >= 600 && this.frames) {
        const { render, memory } = this.stage.renderer.info
        this.hooks.stats?.({
          fps: Math.round((1000 * this.frames) / (now - this.lastStats)),
          ms: this.duration / this.frames,
          step: this.steps / this.frames,
          bodies: this.world.scene.entities.filter((e) => e.collider).length,
          draws: render.calls,
          triangles: render.triangles,
          memory: memory.textures,
          dropped: this.clock.dropped,
        })
        this.frames = this.steps = this.duration = 0
        this.lastStats = now
      }
      this.raf = requestAnimationFrame(this.loop)
    } catch (e) {
      this.fail(e)
    }
  }
  dispose() {
    this.dead = true
    this.gamePointer?.dispose()
    cancelAnimationFrame(this.raf)
    this.events.abort()
    this.observer.disconnect()
    this.remote?.dispose()
    this.world.dispose()
    this.mixer.dispose()
    this.stage.dispose()
    this.root.remove()
  }
}
