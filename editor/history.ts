import { produce, setAutoFreeze } from 'immer'
import type { Project, Scene } from '../engine/model'

setAutoFreeze(false)
type Page = { p: Project; scene: string; selection: string; keys: readonly string[]; anchor: string }
function sameSelection(a: Page, b: Page) {
  return (
    a.scene === b.scene &&
    a.selection === b.selection &&
    a.anchor === b.anchor &&
    a.keys.length === b.keys.length &&
    a.keys.every((key, i) => key === b.keys[i])
  )
}
export type Edit = (scene: Scene, p: Project) => void
export class History {
  private past: Page[] = []
  private next: Page[] = []
  private group = ''
  private picking?: Page
  private timestamp = 0
  page: Page
  saved: Project
  constructor(p: Project) {
    this.saved = p
    this.page = { p, scene: p.start, selection: '', keys: [], anchor: '' }
  }
  get p() {
    return this.page.p
  }
  get scene() {
    return this.p.scenes.find((s) => s.id === this.page.scene) ?? this.p.scenes[0]
  }
  get selected() {
    return this.scene.entities.find((e) => e.id === this.page.selection)
  }
  get dirty() {
    return this.p !== this.saved
  }
  get undoable() {
    return this.past.length > 0 || (!!this.picking && !sameSelection(this.picking, this.page))
  }
  get redoable() {
    return this.next.length > 0
  }
  select(key: string, keys: readonly string[] = key ? [key] : [], anchor = key, manual = false) {
    // Conserve a ordem desta página mesmo se uma ferramenta reutilizar a lista de seleção.
    const next = { ...this.page, selection: key, keys: [...keys], anchor }
    if (!manual) this.finishPick()
    if (sameSelection(next, this.page)) return
    if (manual && !this.picking) {
      this.picking = this.page
      queueMicrotask(() => this.finishPick())
    }
    this.page = next
    this.group = ''
  }
  open(key: string) {
    this.finishPick()
    this.page = { ...this.page, scene: key, selection: '', keys: [], anchor: '' }
    this.group = ''
  }
  // Um gesto pode ajustar a seleção várias vezes. Confirme o resultado no fim
  // do evento, sem clonar o projeto nem limpar a pilha de refazer.
  private finishPick() {
    const before = this.picking
    this.picking = undefined
    if (before && !sameSelection(before, this.page)) this.remember(before)
  }
  private remember(page: Page) {
    this.past.push(page)
    if (this.past.length > 70) {
      // Descarte seleções antigas antes de retirar edições do documento.
      const index = this.past.findIndex((entry, i) => entry.p === this.past[i + 1]?.p)
      this.past.splice(Math.max(0, index), 1)
    }
  }
  edit(fn: Edit, group = '') {
    const now = performance.now()
    const p = produce(this.p, (draft) => {
      const s = draft.scenes.find((e) => e.id === this.scene.id)!
      fn(s, draft)
    })
    if (this.p === p) return
    this.finishPick()
    if (!group || group !== this.group || now - this.timestamp > 900 || this.p === this.saved) {
      this.remember(this.page)
    }
    this.group = group
    this.timestamp = now
    this.next = []
    this.page = { ...this.page, p }
    if (!p.scenes.some((s) => s.id === this.page.scene)) this.open(p.start)
    else if (this.page.keys.length > 1) {
      const exists = new Set(this.scene.entities.map((o) => o.id))
      const keys = this.page.keys.filter((id) => exists.has(id))
      if (keys.length !== this.page.keys.length) {
        const selection = keys.includes(this.page.selection) ? this.page.selection : (keys.at(-1) ?? '')
        const anchor = keys.includes(this.page.anchor) ? this.page.anchor : selection
        this.page = { ...this.page, keys, selection, anchor }
      }
    } else if (this.page.selection && !this.selected) this.select('')
  }
  undo() {
    this.finishPick()
    if (this.past.length) {
      this.next.push(this.page)
      if (this.next.length > 70) this.next.shift()
      this.page = this.past.pop()!
      this.group = ''
    }
  }
  redo() {
    this.finishPick()
    if (this.next.length) {
      this.remember(this.page)
      this.page = this.next.pop()!
      this.group = ''
    }
  }
}
