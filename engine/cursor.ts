// SPDX-License-Identifier: MIT

// Ordem da enumeração de C#. null deixa a escolha com o projeto ou o editor.
export type CursorMode = 0 | 1 | 2
export interface CursorShape {
  width: number
  height: number
  hotX: number
  hotY: number
  software: boolean
  rgba: string
}
export interface CursorSnapshot {
  mode: CursorMode | null
  visible: boolean
  shape: CursorShape | null
}

function validMode(value: unknown): value is CursorMode {
  return value === 0 || value === 1 || value === 2
}

// Uma instância por partida. Os scripts apenas declaram a política. O sistema
// da janela decide se pode aplicá-la e devolve a captura real na próxima entrada.
export class ScriptCursor {
  private state?: CursorSnapshot
  private reported?: CursorMode
  private dirty = false

  constructor(private readonly initial: CursorMode = 0) {}

  get mode() {
    return this.state?.mode ?? null
  }
  get visible() {
    return this.state?.visible ?? true
  }
  get shape() {
    return this.state?.shape ?? null
  }
  get effectiveMode() {
    return this.reported ?? this.mode ?? this.initial
  }

  report(value: unknown) {
    if (validMode(value)) this.reported = value
  }

  reset() {
    if (this.state) this.dirty = true
    this.state = undefined
    this.reported = undefined
  }

  // undefined mantém o estado anterior, null devolve a política ao projeto.
  // Assim uma textura não atravessa a ponte entre processos a cada quadro.
  take(): CursorSnapshot | null | undefined {
    if (!this.dirty) return
    this.dirty = false
    return this.state ?? null
  }

  receive(update: CursorSnapshot | null | undefined) {
    if (update !== undefined) this.state = update ?? undefined
  }

  private change(patch: Partial<CursorSnapshot>) {
    this.state = { mode: this.mode, visible: this.visible, shape: this.shape, ...patch }
    this.dirty = true
  }

  call(op: string, text: string, x: number, y: number, z: number): string {
    switch (op) {
      case 'cursorLock':
        return String(this.effectiveMode)
      case 'cursorVisible':
        return this.visible ? '1' : '0'
      case 'cursorSetLock':
        if (validMode(x) && x !== this.mode) {
          this.reported = undefined
          this.change({ mode: x })
        }
        break
      case 'cursorSetVisible':
        if ((x === 0 || x === 1) && this.visible !== !!x) this.change({ visible: !!x })
        break
      case 'cursorSetShape': {
        if (text === '') {
          if (this.shape) this.change({ shape: null })
          break
        }
        if (![x, y, z].every(Number.isInteger) || x < 1 || x > 64 || y < 1 || y > 64 || z < 0 || z >= 131072)
          break
        const hotX = z & 255,
          hotY = (z >> 8) & 255,
          software = z >= 65536
        if (hotX >= x || hotY >= y || text.length !== 4 * Math.ceil((x * y * 4) / 3)) break
        const old = this.shape
        if (
          old &&
          old.width === x &&
          old.height === y &&
          old.hotX === hotX &&
          old.hotY === hotY &&
          old.software === software &&
          old.rgba === text
        )
          break
        try {
          if (atob(text).length !== x * y * 4) break
        } catch {
          break
        }
        this.change({ shape: { width: x, height: y, hotX, hotY, software, rgba: text } })
        break
      }
    }
    return ''
  }
}
