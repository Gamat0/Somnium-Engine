// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { Matrix4, Vector3 } from 'three'
import { browser, file, watch, observeCameraMatrices } from './browser.mjs'

const b = await browser()
const pg = await b.newPage({ viewport: { width: 1366, height: 840 } })
const check = watch(pg)
const button = (name) => pg.getByRole('button', { name, exact: true })
const menu = (name) => pg.getByRole('menuitem', { name, exact: true })
const canvas = pg.locator('.world-view:has(.scene-tools) canvas')
const mouse = { button: 'right' }
const pivot = new Vector3(2, 1, 0)
const near = (a, b, label) => assert.ok(a.distanceTo(b) < 0.0001, label + ' ' + a.toArray())
const next = () =>
  pg.evaluate(() => new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(done))))

// Leia as matrizes enviadas à GPU, sem adicionar ganchos ao editor.
async function frame() {
  await next()
  const data = await canvas.evaluate((c) => c.matrices)
  const view = new Matrix4().fromArray(data.viewMatrix)
  const projection = new Matrix4().fromArray(data.projectionMatrix)
  const eye = view.clone().invert()
  const position = new Vector3().setFromMatrixPosition(eye)
  const back = new Vector3().setFromMatrixColumn(eye, 2).normalize()
  const center = pivot.clone().applyMatrix4(view).applyMatrix4(projection)
  return { position, back, center, scale: projection.elements[5], parallel: projection.elements[15] === 1 }
}

async function lock(expected) {
  const box = await canvas.boundingBox()
  await pg.mouse.move(box.x + box.width * 0.86, box.y + box.height * 0.53)
  await pg.mouse.down(mouse)
  await pg.waitForFunction(() => document.pointerLockElement)
  assert.equal(await canvas.getAttribute('data-motion'), expected)
  assert.equal(await pg.locator('.flight-readout').count(), Number(expected === 'look'))
}

async function released() {
  await pg.waitForFunction(() => !document.pointerLockElement)
  assert.ok(await canvas.evaluate((c) => !c.dataset.motion && !c.hasPointerCapture(c.lastId)))
}

async function altZoom() {
  const box = await canvas.boundingBox()
  const x = Math.floor(box.x + box.width * 0.28)
  const y = Math.floor(box.y + box.height * 0.57)
  const old = await frame()
  await pg.mouse.move(x, y)
  await pg.keyboard.down('Alt')
  await pg.mouse.down(mouse)
  assert.equal(await canvas.getAttribute('data-motion'), 'zoom')
  assert.equal(await pg.evaluate(() => !!document.pointerLockElement), false)
  await pg.mouse.move(x + 50, y - 20, { steps: 5 })
  await pg.mouse.up(mouse)
  await pg.keyboard.up('Alt')
  await released()
  const next = await frame()
  near(next.back, old.back, 'Alt+direito mantém a orientação')
  const factor = 0.85 ** (70 * 0.034)
  if (old.parallel) {
    assert.ok(Math.abs(old.scale / next.scale - factor) < 0.001)
    const u = (2 * (x - box.x)) / box.width - 1
    const v = 1 - (2 * (y - box.y)) / box.height
    assert.ok(Math.abs(next.center.x - u - (old.center.x - u) / factor) < 0.003)
    assert.ok(Math.abs(next.center.y - v - (old.center.y - v) / factor) < 0.003)
  } else assert.ok(old.position.distanceTo(next.position) > 0.01)
}

try {
  await observeCameraMatrices(pg)
  await pg.addInitScript(() => {
    document.addEventListener('pointerdown', (ev) => (ev.target.lastId = ev.pointerId), true)
  })
  await pg.goto(file(process.argv[2] ?? 'dist/index.html'))
  await button('Novo projeto').click()
  await pg.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await button('Criar projeto').click()
  await button('Objeto').click()
  await menu('Formas 3D').hover()
  await menu('Cubo').click()
  for (const [axis, value] of [
    ['X', '2'],
    ['Y', '1'],
    ['Z', '0'],
  ]) {
    const field = pg.getByLabel('Posição ' + axis, { exact: true })
    await field.fill(value)
    await field.blur()
  }
  await button('Alternar projeção da vista').click()
  await pg.keyboard.press('f')
  const start = await frame()
  assert.ok(start.parallel && Math.hypot(start.center.x, start.center.y) < 0.0001)
  await lock('orbit')
  await canvas.evaluate((c) => {
    // Várias voltas, coordenadas absolutas fixas, dois fluxos do mesmo movimento.
    for (let i = 0; i < 27; i++) {
      const movement = { buttons: 2, movementX: 240, clientX: 1000, clientY: 320 }
      c.dispatchEvent(new PointerEvent('pointermove', { pointerId: c.lastId, ...movement }))
      c.dispatchEvent(new MouseEvent('mousemove', movement))
    }
  })
  const rotated = await frame()
  const expected = start.back.clone().applyAxisAngle(new Vector3(0, 1, 0), -27 * 240 * 0.004)
  near(rotated.back, expected, 'Órbita contínua usa um delta por gesto')
  near(
    rotated.position,
    pivot.clone().addScaledVector(expected, start.position.distanceTo(pivot)),
    'Pivô fixo',
  )
  assert.equal(rotated.scale, start.scale)
  for (const code of ['w', 'a', 's', 'd', 'q', 'e']) {
    await pg.keyboard.down(code)
    near((await frame()).position, rotated.position, 'Sem voo por ' + code)
    await pg.keyboard.up(code)
  }
  await canvas.evaluate((c) => c.dispatchEvent(new WheelEvent('wheel', { deltaY: -100, bubbles: true })))
  const still = await frame()
  assert.equal(still.scale, start.scale)
  near(still.position, rotated.position, 'A roda preserva o centro e o raio da órbita')
  await pg.mouse.up(mouse)
  await released()
  await altZoom()
  console.log('Web · órbita ortográfica, pivô deslocado, escala, rotação contínua e teclas OK')

  const saved = await frame()
  await button('Vista inicial').click()
  await menu('Salvar vista inicial').click()
  await lock('orbit')
  await canvas.evaluate((c) => c.dispatchEvent(new MouseEvent('mousemove', { buttons: 2, movementX: 50 })))
  const firstTurn = await frame()
  near(firstTurn.back, expected.applyAxisAngle(new Vector3(0, 1, 0), -0.2), 'Mouse sem PointerEvent')
  await pg.evaluate(() => window.dispatchEvent(new Event('blur')))
  await released()
  await pg.mouse.up(mouse)
  await button('Restaurar vista').click()
  const restored = await frame()
  near(restored.position, saved.position, 'Restaurar o olho')
  assert.equal(restored.scale, saved.scale)
  await lock('orbit')
  await canvas.evaluate((c) => c.dispatchEvent(new MouseEvent('mousemove', { buttons: 2, movementX: 50 })))
  near((await frame()).position, firstTurn.position, 'A órbita restaurada repete a trajetória')
  await pg.mouse.up(mouse)
  await released()
  console.log('Web · restaurar a vista recupera a distância do pivô e a trajetória da órbita OK')
  await lock('orbit')
  await button('Alternar projeção da vista').evaluate((el) => el.click())
  await released()
  await pg.mouse.up(mouse)
  assert.equal((await frame()).parallel, false)
  await altZoom()
  await lock('look')
  await pg.keyboard.down('w')
  const old = await frame()
  assert.ok(old.position.distanceTo((await frame()).position) > 0.001)
  await pg.keyboard.up('w')
  await pg.mouse.up(mouse)
  await released()
  await button('2D').click()
  await altZoom()
  const flat = await frame()
  const area = await canvas.boundingBox()
  const cx = area.x + area.width * 0.47
  const cy = area.y + area.height * 0.45
  await pg.mouse.move(cx, cy)
  await pg.mouse.down(mouse)
  assert.equal(await canvas.getAttribute('data-motion'), 'pan')
  assert.equal(await pg.evaluate(() => !!document.pointerLockElement), false)
  await pg.mouse.move(cx + 40, cy + 18)
  await pg.mouse.up(mouse)
  const pan = await frame()
  near(pan.back, flat.back, '2D não gira')
  assert.ok(flat.position.distanceTo(pan.position) > 0.001)
  await released()
  check()
  console.log('Web · soltar, perder foco, trocar projeção, voo em perspectiva e pan em 2D OK')
} finally {
  await b.close()
}
