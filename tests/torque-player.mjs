// SPDX-License-Identifier: MIT
import { browser, file, watch, fixedClock } from './browser.mjs'
import assert from 'node:assert/strict'
import { createHash } from 'node:crypto'
import { mkdirSync } from 'node:fs'
mkdirSync('reports/torque', { recursive: true })
const b = await browser()
try {
  const pg = await b.newPage({ viewport: { width: 1280, height: 720 } })
  const check = watch(pg)
  await fixedClock(pg)
  await pg.context().setOffline(true)
  await pg.goto(file(process.argv[2] ?? 'build/studies/torque.html'))
  await pg.waitForFunction(() => window.started(), null, { polling: 50 })
  const step = (n) => pg.evaluate((s) => window.advance(s), n)
  const read = () => pg.locator('.sn-ui').innerText()
  const speeds = async () => Array.from((await read()).matchAll(/(-?\d+) °\/s/g), (x) => Number(x[1]))
  async function key(k) {
    await pg.keyboard.down(k)
    await step(1)
    await pg.keyboard.up(k)
    await step(1)
  }
  async function shot(name, clip = false) {
    const data = await pg.screenshot({
      path: 'reports/torque/' + name + '.png',
      animations: 'disabled',
      ...(clip ? { clip: { x: 70, y: 184, width: 1140, height: 300 } } : {}),
    })
    return createHash('sha256').update(data).digest('hex')
  }
  try {
    await step(0)
    await step(14)
    const first = await shot('inicial')
    const v = await speeds()
    assert.equal(v.length, 3)
    assert.ok(v[0] > 0 && Math.abs(v[0] - 2 * v[1]) <= 1 && Math.abs(v[0] - 4 * v[2]) <= 2)
    const a = await shot('antes', true)
    await step(0.55)
    const middle = await shot('meio', true)
    assert.notEqual(middle, a)
    assert.deepEqual(await speeds(), v)
    await step(0.45)
    await key('i')
    assert.ok((await read()).includes('Extrapolar'))
    const bx = await shot('extrapolar', true)
    await step(0.55)
    assert.notEqual(await shot('previsao', true), bx)
    await step(0.45)
    await key('i')
    assert.ok((await read()).includes('Sem suavização'))
    const raw = await shot('cru', true)
    await step(0.55)
    assert.equal(await shot('cru-meio', true), raw)
    await step(0.45)
    await key('b')
    assert.deepEqual(await speeds(), [0, 0, 0])
    await key('v')
    assert.ok((await speeds())[0] < 0)
    await key('Space')
    assert.ok((await speeds())[0] >= 0)
    await pg.getByRole('button', { name: /Frear/ }).dispatchEvent('click')
    await step(3)
    assert.deepEqual(await speeds(), [0, 0, 0])
    await pg.getByRole('button', { name: /Espaço/ }).dispatchEvent('click')
    await step(3)
    assert.ok((await speeds())[0] > 210)
    await key('r')
    await step(13)
    assert.deepEqual(await speeds(), v)
    assert.equal(await shot('reset'), first)
    check()
    console.log(
      'OK · três modos entre passos, reinício idêntico, teclado, cliques, freio e proporção das massas',
      v,
    )
  } catch (e) {
    await shot('diagnostico')
    console.log((await pg.locator('body').innerText()).slice(-750))
    throw e
  }
} finally {
  await b.close()
}
