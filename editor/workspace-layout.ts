// SPDX-License-Identifier: MIT
// Árvore de painéis independente de React, do projeto e do histórico de edição.
export const panels = [
  'scene',
  'camera',
  'hierarchy',
  'inspector',
  'project',
  'console',
  'animator',
  'csharp',
  'stats',
  'script',
] as const
export type Panel = (typeof panels)[number]
export type Edge = 'left' | 'right' | 'top' | 'bottom'
export type Axis = 'x' | 'y'
export type Stack = {
  kind: 'stack'
  id: string
  tabs: Panel[]
  active: Panel
  previous?: Panel
}
export type Split = {
  kind: 'split'
  id: string
  axis: Axis
  ratio: number
  initial: number
  first: Tree
  second: Tree
  codeRatio?: number
}
export type Tree = Stack | Split
export type Rect = { left: number; top: number; width: number; height: number }
export type Slot = Rect & { group: Stack }
export type Handle = Rect & {
  branch: Split
  size: number
  min: number
  max: number
  length: number
  code: boolean
}
export type Destination = { target: string; edge?: Edge; before?: Panel }
export const presetNames = {
  standard: 'Padrão',
  horizontal: 'Horizontal',
  vertical: 'Vertical',
  wide: 'Panorâmico',
  tall: 'Coluna dupla',
  compare: 'Cena e jogo',
  code: 'Programação',
}
export type Preset = keyof typeof presetNames
const stack = (id: string, active: Panel, ...extra: Panel[]): Stack => ({
  kind: 'stack',
  id,
  tabs: [active, ...extra],
  active,
  previous: undefined,
})
const split = (id: string, axis: Axis, initial: number, first: Tree, second: Tree): Split => ({
  kind: 'split',
  id,
  axis,
  initial,
  ratio: initial,
  first,
  second,
})
export const clamp = (x: number, lo: number, hi: number) => Math.min(hi, Math.max(lo, x))

export function preset(key: Preset): Tree {
  const left = stack('left', 'hierarchy')
  const center = stack('center', 'scene', 'camera')
  const right = stack('right', 'inspector')
  const bottom = stack('dock', 'project', 'console', 'animator', 'csharp', 'stats')
  const toRight = (first: Tree) => split('rhs', 'x', 0.765, first, right)
  const toLeft = (second: Tree, ratio = 0.216) => split('lhs', 'x', ratio, left, second)
  const toBottom = (first: Tree, ratio = 0.715) => split('below', 'y', ratio, first, bottom)
  if (key === 'code') {
    bottom.active = 'csharp'
    return toBottom(toRight(toLeft(center)), 0.54)
  }
  if (key === 'horizontal') return toBottom(toRight(toLeft(center)))
  if (key === 'vertical') return toRight(toLeft(toBottom(center)))
  if (key === 'tall') return toRight(split('lhs', 'x', 0.255, toBottom(left, 0.5), center))
  if (key === 'wide') return toRight(split('below', 'y', 0.68, center, toLeft(bottom, 0.33)))
  if (key === 'compare')
    return toRight(
      toBottom(toLeft(split('compare', 'x', 0.5, stack('center', 'scene'), stack('reference', 'camera')))),
    )
  return toRight(toBottom(toLeft(center)))
}
export function stacks(t: Tree): Stack[] {
  return t.kind === 'stack' ? [t] : stacks(t.first).concat(stacks(t.second))
}
export const locate = (t: Tree, tab: Panel) => stacks(t).find((g) => g.tabs.includes(tab))
function replace(t: Tree, id: string, fn: (node: Tree) => Tree): Tree {
  if (t.id === id) return fn(t)
  if (t.kind === 'stack') return t
  const first = replace(t.first, id, fn),
    second = replace(t.second, id, fn)
  return first === t.first && second === t.second ? t : { ...t, first, second }
}
function without(t: Tree, key: Panel): Tree | undefined {
  if (t.kind === 'stack') {
    if (!t.tabs.includes(key)) return t
    const tabs = t.tabs.filter((k) => k !== key)
    if (!tabs.length) return undefined
    const previous = t.previous && tabs.includes(t.previous) ? t.previous : undefined
    const active = t.active === key ? (previous ?? tabs[Math.max(0, t.tabs.indexOf(key) - 1)]) : t.active
    return { ...t, tabs, active, previous: active === previous ? undefined : previous }
  }
  const first = without(t.first, key),
    second = without(t.second, key)
  return !first
    ? second
    : !second
      ? first
      : first === t.first && second === t.second
        ? t
        : { ...t, first, second }
}
export const closeTab = (t: Tree, key: Panel) => (key === 'scene' ? t : (without(t, key) ?? t))
function insert(g: Stack, key: Panel, before?: Panel): Stack {
  if (before === key) return g
  const tabs = g.tabs.filter((tab) => tab !== key)
  const index = before ? tabs.indexOf(before) : -1
  tabs.splice(index < 0 ? tabs.length : index, 0, key)
  return { ...g, tabs, active: key, previous: key === g.active ? g.previous : g.active }
}
function nextId(t: Tree) {
  const ids = new Set<string>()
  function visit(n: Tree) {
    ids.add(n.id)
    if (n.kind === 'split') {
      visit(n.first)
      visit(n.second)
    }
  }
  visit(t)
  let n = 0
  while (ids.has('g' + n) || ids.has('s' + n)) n++
  return n
}
export function moveTab(t: Tree, key: Panel, { target, edge, before }: Destination): Tree {
  const dest = stacks(t).find((g) => g.id === target)
  if (!dest) return t
  if (dest.tabs.includes(key) && !edge) return replace(t, target, () => insert(dest, key, before))
  if (dest.tabs.includes(key) && dest.tabs.length === 1) return t
  const tree = without(t, key)
  if (!tree) return t
  const id = nextId(tree)
  return replace(tree, target, (node) => {
    if (node.kind !== 'stack') return node
    if (!edge) return insert(node, key, before)
    const fresh = stack('g' + id, key)
    const start = edge === 'left' || edge === 'top'
    const axis = edge === 'bottom' || edge === 'top' ? 'y' : 'x'
    const share =
      key === 'inspector' || key === 'hierarchy' ? 0.3 : key === 'scene' || key === 'camera' ? 0.5 : 0.38
    return split('s' + id, axis, start ? share : 1 - share, start ? fresh : node, start ? node : fresh)
  })
}
export function activate(t: Tree, key: Panel): Tree {
  const g = locate(t, key)
  if (g) return g.active === key ? t : replace(t, g.id, () => ({ ...g, previous: g.active, active: key }))
  const scene = locate(t, 'scene')!
  if (key === 'inspector' || key === 'hierarchy') {
    const id = nextId(t),
      panel = stack('g' + id, key)
    return key === 'hierarchy' ? split('s' + id, 'x', 0.18, panel, t) : split('s' + id, 'x', 0.76, t, panel)
  }
  const bottom = stacks(t).find((g) =>
    g.tabs.some((k) => !['scene', 'camera', 'inspector', 'hierarchy'].includes(k)),
  )
  if (key === 'camera' || bottom) return moveTab(t, key, { target: key === 'camera' ? scene.id : bottom!.id })
  return moveTab(t, key, { target: scene.id, edge: 'bottom' })
}
export function resize(t: Tree, handle: Handle, delta?: number): Tree {
  const { branch: b, length, size, min, max, code } = handle
  const fraction =
    delta === undefined ? undefined : clamp(clamp(size + delta, min, max) / Math.max(1, length), 0.01, 0.99)
  return replace(t, b.id, (n) =>
    n.kind !== 'split' ? n : code ? { ...n, codeRatio: fraction } : { ...n, ratio: fraction ?? b.initial },
  )
}
// As divisórias compartilham pixels inteiros. Se faltar espaço, ambos os lados
// cedem proporcionalmente em vez de empurrar a faixa de status para fora.
export const gap = 3
const isCode = (t: Tree) => t.kind === 'stack' && (t.active === 'csharp' || t.active === 'script')
function minimum(t: Tree, axis: Axis, collapsed?: string): number {
  if (t.kind === 'stack') {
    if (axis === 'y') return collapsed === t.id ? 25 : t.tabs.includes('scene') ? 172 : 112
    return Math.max(
      ...t.tabs.map((k) =>
        k === 'hierarchy' ? 185 : k === 'inspector' ? 280 : k === 'scene' ? 292 : k === 'camera' ? 230 : 194,
      ),
    )
  }
  const first = minimum(t.first, axis, collapsed),
    second = minimum(t.second, axis, collapsed)
  return axis === t.axis ? first + second + gap : Math.max(first, second)
}
export function arrangePanels(
  tree: Tree,
  w: number,
  h: number,
  large?: string,
  collapsed?: string,
  tabHeight = 25,
) {
  const slots: Slot[] = [],
    handles: Handle[] = []
  const expanded = large && stacks(tree).find((g) => g.id === large)
  function visit(node: Tree, rect: Rect) {
    if (node.kind === 'stack') {
      slots.push({ ...rect, group: node })
      return
    }
    const { axis, first, second } = node
    const across = axis === 'x'
    const dim = across ? 'width' : 'height',
      pos = across ? 'left' : 'top'
    const length = Math.max(0, rect[dim] - gap)
    const a = minimum(first, axis, collapsed),
      b = minimum(second, axis, collapsed)
    const min = a + b > length ? Math.round((length * a) / (a + b)) : a
    const max = a + b > length ? min : length - b
    const code = !across && isCode(second)
    const ratio = code ? (node.codeRatio ?? Math.min(node.ratio, 0.5)) : node.ratio
    let size = clamp(Math.round(length * ratio), min, max)
    if (!across && second.id === collapsed) size = Math.max(0, length - tabHeight)
    if (!across && first.id === collapsed) size = Math.min(length, tabHeight)
    handles.push({ ...rect, [dim]: gap, [pos]: rect[pos] + size, branch: node, min, max, size, length, code })
    visit(first, { ...rect, [dim]: size })
    visit(second, { ...rect, [pos]: rect[pos] + size + gap, [dim]: length - size })
  }
  visit(expanded || tree, { left: 0, top: 0, width: w, height: h })
  return { slots, handles }
}
export function validTree(value: unknown): value is Tree {
  const seen = new Set<unknown>(),
    used = new Set<Panel>()
  const fraction = (n: number) => Number.isFinite(n) && n >= 0.01 && n <= 0.99
  function valid(t: Tree): boolean {
    if (
      !t ||
      typeof t.id !== 'string' ||
      !/^[a-z0-9]{1,24}$/.test(t.id) ||
      seen.has(t.id) ||
      seen.size >= 2 * panels.length
    )
      return false
    seen.add(t.id)
    if (t.kind === 'split')
      return (
        (t.axis === 'x' || t.axis === 'y') &&
        fraction(t.ratio) &&
        fraction(t.initial) &&
        (t.codeRatio === undefined || fraction(t.codeRatio)) &&
        valid(t.first) &&
        valid(t.second)
      )
    if (
      t.kind !== 'stack' ||
      !Array.isArray(t.tabs) ||
      !t.tabs.includes(t.active) ||
      (t.previous !== undefined && !t.tabs.includes(t.previous))
    )
      return false
    for (const tab of t.tabs) {
      if (used.has(tab) || !panels.includes(tab)) return false
      used.add(tab)
    }
    return true
  }
  return valid(value as Tree) && used.has('scene')
}
