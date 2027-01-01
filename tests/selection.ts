// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { Object3D, Vector3 } from 'three'
import { entity, vec, part, instantiate } from '../engine/model'
import { selectedRoots, pickKeys, descendants } from '../editor/selection'
import { alignGrid, prepareGroup } from '../editor/group-motion'

test('Grade mundial · eixo isolado sob pai rotacionado, reflexão e escala não uniforme', () => {
  const parent = new Object3D(), child = new Object3D()
  parent.rotation.z = Math.PI / 2
  parent.scale.set(-2, 4, 3)
  parent.position.set(0.2, 0.3, 0.6)
  parent.add(child)
  const a = entity('A', { position: [0.123456789, 0.45, -0.32] })
  child.position.fromArray(a.position)
  const roots = [{ entity: a, node: child }]
  const changes = alignGrid(roots, 1, 'x')!
  const next = changes.get(a.id)!
  assert.deepEqual(next.position, [a.position[0], 0.55, a.position[2]])
  assert.deepEqual(a.position, [0.123456789, 0.45, -0.32])
  child.position.fromArray(next.position)
  assert.equal(alignGrid(roots, 1, 'x')!.size, 0)
  parent.scale.set(0, 1, 1)
  assert.equal(alignGrid(roots, 1, 'xyz'), undefined)
})
test('Grade · centro do grupo, empate negativo, profundidade 2D e cancelamento atômico', () => {
  const roots = [-1.5, 0.25, 2.3].map((x) => {
    const e = entity('A', { position: [x, 0.4, 1.25] })
    const node = new Object3D()
    node.position.fromArray(e.position)
    return { entity: e, node }
  })
  const positions = (together: boolean) => [...alignGrid(roots, 1, 'xy', together)!.values()].map((v) => v.position)
  assert.deepEqual(positions(false), [[-2,0,1.25],[0,0,1.25],[2,0,1.25]])
  assert.deepEqual(positions(true), [[-1.9,0,1.25],[-0.15,0,1.25],[1.9,0,1.25]])
  const parent = new Object3D()
  parent.position.x = 0.3
  parent.scale.x = 1e-7
  parent.add(roots[2].node)
  assert.equal(alignGrid(roots, 1, 'x'), undefined)
})

test('Seleção respeita a ordem visível, intervalos, remoção e inversão', () => {
  const range = ['a', 'b', 'c', 'd']
  assert.deepEqual(pickKeys(['c'], 'c', 'a', { range }), { keys: ['c', 'b', 'a'], anchor: 'c' })
  assert.deepEqual(pickKeys(['a', 'c'], 'c', 'd', { range, toggle: true }).keys, ['a', 'c', 'd'])
  assert.deepEqual(pickKeys(['b', 'c'], 'b', 'c', { toggle: true }).keys, ['b'])
  assert.deepEqual(pickKeys(['x'], 'x', 'b', { range }).keys, ['b'])
  assert.deepEqual(pickKeys([], '', '', { all: true, range }).keys, range)
})
test('Duplicação de raízes únicas preserva ligações entre árvores e a hierarquia', () => {
  const a = entity('A'),
    b = entity('B', { parent: a.id }),
    c = entity('C', { camera: part('camera') })
  c.camera!.follow = b.id
  const items = [b, c, a]
  const { members, roots } = selectedRoots(items, [a.id, b.id, c.id])
  assert.equal(members.length, 3)
  assert.deepEqual(roots, [a, c])
  const copied = instantiate(descendants(items, roots))
  assert.equal(copied.length, 3)
  assert.equal(copied[2].parent, copied[0].id)
  assert.equal(copied[1].camera!.follow, copied[2].id)
  assert.notEqual(copied[2].id, b.id)
})
test('Movimento coletivo no espaço do mundo converte os pais e não acumula o deslocamento', () => {
  const a = entity('A', { position: vec(1, 0, 0) }),
    b = entity('B', { position: vec(2, 0, 0) })
  const parent = new Object3D(),
    left = new Object3D(),
    right = new Object3D(),
    pivot = new Object3D()
  parent.rotation.z = Math.PI / 2
  parent.scale.set(2, 1, 1)
  parent.add(left)
  left.position.fromArray(a.position)
  right.position.fromArray(b.position)
  const motion = prepareGroup(
    pivot,
    [
      { entity: a, node: left },
      { entity: b, node: right },
    ],
    false,
  )!
  assert.ok(pivot.position.distanceTo(new Vector3(1, 1, 0)) < 1e-6)
  pivot.position.x += 3
  motion.apply()
  motion.apply()
  const edits = motion.apply(true)!
  assert.equal(edits.size, 2)
  assert.deepEqual(edits.get(a.id)?.position, [1, -3, 0])
  assert.deepEqual(edits.get(b.id)?.position, [5, 0, 0])
  assert.deepEqual(a.position, [1, 0, 0])
  motion.reset()
  assert.deepEqual(left.position.toArray(), a.position)
  assert.equal(motion.apply(true)?.size, 0)
  pivot.rotation.z = Math.PI / 4
  assert.equal(motion.apply(true), undefined)
  motion.reset()
  assert.deepEqual(left.position.toArray(), a.position)
  parent.scale.x = 0
  assert.equal(prepareGroup(pivot, [{ entity: a, node: left }], true), undefined)
})
test('Giro em torno do centro do grupo e escala uniforme preservam o espaço entre raízes', () => {
  const pivot = new Object3D()
  const parts = [-2, 2].map((x) => {
    const node = new Object3D()
    node.position.x = x
    return { node, entity: entity('Peça', { position: vec(x, 0, 0) }) }
  })
  const motion = prepareGroup(pivot, parts, false)!
  pivot.rotation.z = Math.PI / 2
  pivot.scale.setScalar(2)
  const result = motion.apply(true)!
  assert.equal(result.size, 2)
  const edits = [...result.values()]
  assert.ok(Math.abs(edits[0].position[1] + 4) < 1e-5)
  assert.ok(Math.abs(edits[1].position[1] - 4) < 1e-5)
  assert.deepEqual(edits[0].scale, [2, 2, 2])
  assert.equal(edits[1].rotation[2], 90)
})
