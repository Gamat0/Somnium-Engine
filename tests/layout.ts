// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import {
  activate,
  arrangePanels,
  closeTab,
  locate,
  moveTab,
  panels,
  preset,
  presetNames,
  resize,
  stacks,
  validTree,
} from '../editor/workspace-layout'
import type { Panel, Preset, Tree } from '../editor/workspace-layout'

test('Layout — os encaixes não duplicam abas e preservam o histórico de seleção', () => {
  const t = preset('standard')
  const old = JSON.stringify(t)
  const left = moveTab(t, 'console', { target: 'left', before: 'hierarchy' })
  assert.deepEqual(locate(left, 'hierarchy')!.tabs, ['console', 'hierarchy'])
  assert.equal(locate(left, 'console')!.active, 'console')
  assert.deepEqual(closeTab(left, 'console'), closeTab(t, 'console'))
  const split = moveTab(left, 'camera', { target: 'center', edge: 'right' })
  const group = locate(split, 'camera')!
  assert.notEqual(group.id, 'center')
  assert.ok(!stacks(moveTab(split, 'camera', { target: 'left' })).some((g) => g.id === group.id))
  assert.equal(JSON.stringify(t), old)
  assert.ok(!validTree({ kind: 'stack', id: 'bad', tabs: ['scene', 'scene'], active: 'scene' }))
  assert.ok(!validTree({ kind: 'stack', id: 'bad', tabs: ['console'], active: 'console' }))
  assert.ok(!validTree({ ...t, ratio: NaN }))
  assert.ok(!validTree(null))
})

function check(t: Tree) {
  assert.ok(validTree(JSON.parse(JSON.stringify(t))))
  assert.ok(locate(t, 'scene'))
  for (const [w, h] of [
    [880, 480],
    [1366, 680],
    [1920, 1000],
  ]) {
    const { slots, handles } = arrangePanels(t, w, h)
    assert.equal(slots.length, handles.length + 1)
    assert.equal(
      [...slots, ...handles].reduce((a, r) => a + r.width * r.height, 0),
      w * h,
    )
    for (const a of slots) {
      assert.ok(
        a.left >= 0 &&
          a.top >= 0 &&
          a.width > 0 &&
          a.height > 0 &&
          a.left + a.width <= w &&
          a.top + a.height <= h,
      )
      for (const b of slots)
        if (a !== b)
          assert.ok(
            a.left + a.width <= b.left ||
              b.left + b.width <= a.left ||
              a.top + a.height <= b.top ||
              b.top + b.height <= a.top,
          )
    }
  }
}
test('Layout — as divisórias cobrem exatamente a tela em todos os modelos e tamanhos', () => {
  for (const k of Object.keys(presetNames) as Preset[]) {
    const t = preset(k)
    check(t)
    const handles = arrangePanels(t, 1200, 770).handles
    for (const h of handles) {
      check(resize(t, h, 1000))
      check(resize(t, h, -1000))
    }
    const large = arrangePanels(t, 1200, 770, 'right')
    assert.equal(large.slots[0].width, 1200)
    assert.equal(large.handles.length, 0)
  }
})
test('Layout — fechar, reabrir, dividir e agrupar não perdem o painel de cena', () => {
  let t = preset('standard')
  for (const k of panels) t = closeTab(t, k)
  assert.deepEqual(
    stacks(t).map((o) => o.active),
    ['scene'],
  )
  for (const k of panels) t = activate(t, k)
  check(t)
  for (let i = 0; i < 96; i++) {
    const keys = stacks(t).flatMap((g) => g.tabs)
    const item: Panel = keys[(i * 7) % keys.length]
    const other = locate(t, keys[(i * 3 + 2) % keys.length])!
    t = moveTab(t, item, {
      target: other.id,
      edge: ([undefined, 'left', 'bottom', 'top', 'right'] as const)[i % 5],
    })
    assert.equal(stacks(t).flatMap((g) => g.tabs).length, panels.length)
    check(t)
  }
})
