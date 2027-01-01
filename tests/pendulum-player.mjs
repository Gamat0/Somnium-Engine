// SPDX-License-Identifier: MIT
import { browser, file, watch, fixedClock } from './browser.mjs'
import assert from 'node:assert/strict'
import { mkdirSync } from 'node:fs'
const out = 'reports/Oficina-017'
mkdirSync(out, { recursive: true })
const b = await browser()
try {
  const pg = await b.newPage({ viewport: { width: 1280, height: 720 } })
  const check = watch(pg)
  await fixedClock(pg)
  await pg.context().setOffline(true)
  await pg.goto(file(process.argv[2] ?? 'build/studies/pendulum.html'))
  await pg.waitForFunction(() => window.started(), null, { polling: 50 })
  const step = (n) => pg.evaluate((s) => window.advance(s), n)
  const read = () => pg.locator('.sn-ui').innerText()
  const shot = (key) => pg.screenshot({ path: out + '/' + key + '.png' })
  const key = async (code) => {
    await pg.keyboard.down(code)
    await step(1)
    await pg.keyboard.up(code)
    await step(1)
  }
  await step(0)
  await step(12)
  const a = await shot('abertura')
  assert.match(await read(), /Motor ligado/)
  await step(22)
  const moved = await shot('pendulos')
  assert.ok(!a.equals(moved))
  await key('Space')
  await key('l')
  await key('s')
  assert.match(await read(), /Motor livre.*Bordas rígidas.*50%/)
  await shot('livre')
  await key('Space')
  await key('l')
  await key('s')
  assert.match(await read(), /Motor ligado.*Bordas suaves.*100%/)
  check()
  console.log('OK · Oficina offline, movimento, luzes e seis comandos de teclado')
} finally {
  await b.close()
}
