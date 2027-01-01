// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'

// A vista e o plano de inserção precisam permanecer coerentes também no WebView2.
export async function checkPlanes(pg) {
  const click = (name) => pg.getByRole('button', { name, exact: true }).click()
  const scene = pg
    .locator('.world-view')
    .filter({ has: pg.locator('.scene-tools') })
    .locator('canvas')
  const field = (name) => pg.getByLabel(name, { exact: true })
  await click('Restaurar vista')
  await pg.keyboard.press('f')
  await next()
  await click('Escolher vista por eixo')
  await pg.getByRole('menuitem', { name: 'Ortográfica', exact: true }).click()
  await pg.locator('.files input[type=file]').setInputFiles('build/art/star.png')
  const star = pg.locator('.file-grid button').filter({ hasText: 'star.png' }).first()
  await star.waitFor()
  async function next() {
    await pg.evaluate(
      () => new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))),
    )
  }
  for (const [name, axis] of [
    ['Frontal', 2],
    ['Direita', 0],
    ['Superior', 1],
  ]) {
    await click('Escolher vista por eixo')
    await pg.getByRole('menuitem', { name: 'Vista ' + name.toLowerCase(), exact: true }).click()
    await pg.locator('.axis-caption .view-kind').filter({ hasText: name }).waitFor()
    await pg.waitForTimeout(75)
    await next()
    const { width, height } = await scene.boundingBox()
    await star.dragTo(scene, {
      targetPosition: { x: Math.floor(width * 0.68), y: Math.floor(height * 0.68) },
    })
    await pg.locator('.tree-row').getByRole('button', { name: 'star', exact: true }).waitFor()
    const coords = await Promise.all(
      ['X', 'Y', 'Z'].map(async (a) => Number(await field('Posição ' + a).inputValue())),
    )
    assert.ok(Math.abs(coords[axis]) < 0.001, name + ' na grade de origem ' + coords)
    assert.ok(
      coords.every((n, i) => i === axis || Math.abs(n) > 0.01),
      name + ' acompanha o cursor ' + coords,
    )
    await pg.keyboard.press('Control+z')
    await pg
      .locator('.tree-row')
      .getByRole('button', { name: 'star', exact: true })
      .waitFor({ state: 'detached' })
  }
  console.log('Inserção no plano da vista frontal, lateral e superior OK')
}
