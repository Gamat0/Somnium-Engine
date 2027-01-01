// SPDX-License-Identifier: MIT
// node tests/game-pointer-shape.mjs — Web sem o CSS do editor e sem recompilar o Player.
import assert from 'node:assert/strict'
import { build } from 'esbuild'
import { browser, watch } from './browser.mjs'

const result = await build({
  entryPoints: ['player/game-pointer.ts', 'engine/cursor.ts'],
  write: false,
  bundle: true,
  outdir: 'out',
  format: 'iife',
  globalName: 'api',
})
const b = await browser()
try {
  const page = await b.newPage({ viewport: { width: 640, height: 480 } })
  const check = watch(page)
  await page.setContent(`
    <div class="sn-game" tabindex="0">
      <div class="sn-frame" style="width:400px;height:300px">
        <canvas></canvas>
        <div class="sn-ui"><button style="left:50%;top:50%;width:50px;height:50px">HUD</button></div>
      </div>
    </div>`)
  await page.addStyleTag({ path: 'player/game.css' })
  for (const f of result.outputFiles)
    await page.addScriptTag({ content: f.text + ';Object.assign(window,api)' })
  await page.evaluate(() => {
    const root = document.querySelector('.sn-game'),
      frame = root.firstElementChild
    const input = { clear() {}, pointer: [1, 1] }
    const cursor = new ScriptCursor(1)
    const pointer = new GamePointer({ root, frame, world: { cursor, input } }, true)
    frame.querySelector('button').onclick = () => (window.hudClicked = true)
    const rgba = btoa(String.fromCharCode(255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 0, 0, 0, 0))
    const update = (mode, visible, software) => {
      cursor.call('cursorSetLock', '', mode, 0, 0)
      cursor.call('cursorSetVisible', '', Number(visible), 0, 0)
      cursor.call('cursorSetShape', software === null ? '' : rgba, 2, 2, 1 + (software ? 65536 : 0))
      pointer.running(true)
    }
    Object.assign(window, { cursor, input, pointer, update })
    root.focus()
    pointer.enable(true, true)
    update(0, true, false)
  })
  const arrow = page.locator('.game-pointer')
  const canvas = page.locator('canvas')
  const hud = page.locator('button')
  const style = (where) => where.evaluate((el) => getComputedStyle(el).cursor)
  const update = (...args) => page.evaluate((args) => update(...args), args)
  const mode = (target) =>
    page.waitForFunction((n) => cursor.effectiveMode === n && !!document.pointerLockElement === !!n, target, {
      timeout: 3000,
    })
  await mode(0)
  assert.match(await style(canvas), /^url\("data:image\/png;base64,.*"\) 1 0, auto$/)
  assert.equal(await style(hud), await style(canvas))
  assert.equal(await arrow.isVisible(), false)
  await page.mouse.move(320, 240)
  await update(0, true, true)
  assert.equal(await style(hud), 'none')
  assert.deepEqual(await arrow.boundingBox(), { x: 319, y: 240, width: 2, height: 2 })
  const pixels = await arrow.evaluate(async (el) => {
    const img = new Image()
    img.src = el.style.backgroundImage.slice(5, -2)
    await img.decode()
    const ctx = document.createElement('canvas').getContext('2d')
    ctx.drawImage(img, 0, 0)
    return [...ctx.getImageData(0, 0, 2, 2).data]
  })
  assert.deepEqual(pixels, [255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 0, 0, 0, 0])
  await page.mouse.move(2, 2)
  assert.equal(await arrow.isVisible(), false)
  await update(0, false, null)
  assert.equal(await style(canvas), 'none')
  await page.evaluate(() => pointer.running(false))
  assert.equal(await style(hud), 'pointer')
  await update(0, false, null)
  assert.equal(await style(hud), 'none')
  await update(0, true, null)
  assert.equal(await style(canvas), 'auto')
  assert.equal(await style(hud), 'pointer')
  await update(2, true, false)
  await mode(2)
  assert.deepEqual(await arrow.boundingBox(), { x: 319, y: 240, width: 2, height: 2 })
  await canvas.dispatchEvent('pointerdown', { pointerType: 'mouse', button: 0 })
  assert.equal(await page.evaluate(() => window.hudClicked), true)
  await update(2, false, false)
  assert.equal(await arrow.isVisible(), false)
  await update(2, true, null)
  assert.equal((await arrow.boundingBox()).width, 15)
  await update(1, true, false)
  await mode(1)
  assert.equal(await arrow.isVisible(), false)
  assert.deepEqual(await page.evaluate(() => input.pointer), [0, 0])
  await update(0, true, null)
  await mode(0)
  assert.equal(await style(canvas), 'auto')
  await update(0, false, null)
  assert.equal(await style(canvas), 'none')
  await page.keyboard.press('Escape')
  assert.equal(await style(canvas), 'auto', 'Esc mostra o mouse livre que o script ocultou')
  await canvas.click({ position: { x: 10, y: 10 } })
  assert.equal(await style(canvas), 'none', 'Voltar ao jogo restaura a escolha do script')
  await update(1, true, null)
  await mode(1)
  await page.evaluate(() => document.querySelector('.sn-game').blur())
  await mode(0)
  await page.evaluate(() => {
    document.querySelector('.sn-game').focus()
    pointer.running(true)
  })
  await mode(0)
  await canvas.click({ position: { x: 10, y: 10 } })
  await mode(1)
  await update(1, false, null)
  await page.keyboard.press('Escape')
  await mode(0)
  assert.equal(await style(canvas), 'auto', 'Esc libera também Locked com visible=false')
  await page.evaluate(() => {
    const canvas = document.querySelector('canvas')
    window.requests = 0
    canvas.requestPointerLock = () => {
      window.requests++
      return Promise.reject(new Error('Negada'))
    }
    for (let i = 0; i < 8; ++i) pointer.running(true)
  })
  assert.equal(await page.evaluate(() => window.requests), 0)
  await canvas.click({ position: { x: 10, y: 10 } })
  assert.equal(await page.evaluate(() => window.requests), 1)
  await mode(0)
  await page.evaluate(() => pointer.dispose())
  assert.equal(await style(canvas), 'auto')
  assert.equal(await arrow.count(), 0)
  check()
  console.log('Web: imagem, alfa, hotspot, HUD, pausa, modos, Esc e recusa conferidos.')
} finally {
  await b.close()
}
