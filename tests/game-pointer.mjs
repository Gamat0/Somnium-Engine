// SPDX-License-Identifier: MIT
// node tests/game-pointer.mjs [index.html]
import assert from 'node:assert/strict'
import { browser, file, watch } from './browser.mjs'

const b = await browser()
try {
  const page = await b.newPage({ viewport: { width: 1440, height: 900 } })
  const check = watch(page)
  const press = (name) => page.getByRole('button', { name, exact: true }).click()
  const key = (value) => page.keyboard.press(value)
  const game = page.locator('.sn-game canvas')
  const arrow = page.locator('.game-pointer')
  const locked = async (value) => {
    await page.waitForFunction((v) => !!document.pointerLockElement === v, value, { timeout: 6000 })
    await arrow.waitFor({ state: value ? 'visible' : 'hidden', timeout: 6000 })
    if (value) assert.ok(await game.evaluate((c) => c === document.pointerLockElement))
  }
  await page.goto(file(process.argv[2] ?? 'dist/index.html'))
  await press('Novo projeto')
  await page.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await press('Criar projeto')
  await press('Jogar (F5)')
  await game.waitFor()
  await locked(true)
  console.log('A prévia capturou o mouse ao começar.')
  await game.dispatchEvent('pointermove', { pointerType: 'mouse', movementX: 5000, movementY: -5000 })
  const rect = await game.boundingBox(),
    cursor = await arrow.boundingBox()
  assert.ok(Math.abs(cursor.x - rect.x - rect.width + 1) < 2 && Math.abs(cursor.y - rect.y) < 2)
  assert.ok(await arrow.evaluate((el) => el.classList.contains('flip-x')), 'A seta cabe no canto direito')
  await game.evaluate((canvas) => {
    const btn = document.createElement('button')
    btn.textContent = 'Verificar HUD'
    btn.style.cssText = 'position:absolute;top:0;right:0;width:64px;height:36px'
    btn.onclick = () => btn.remove()
    canvas.parentElement.append(btn)
  })
  await game.dispatchEvent('pointerdown', { pointerType: 'mouse', button: 0 })
  assert.equal(await page.getByText('Verificar HUD').count(), 0, 'Botão do HUD recebe o clique')
  await key('Escape')
  await locked(false)
  await page.locator('.sn-game').dispatchEvent('keydown', { key: 'Escape', code: 'Escape', repeat: true })
  assert.equal(await game.count(), 1)
  await game.click()
  await locked(true)
  await key('Control+Shift+p')
  await locked(false)
  await page.locator('.sn-covered').waitFor()
  await key('Control+Shift+p')
  await locked(true)
  await key('F5')
  await game.waitFor({ state: 'hidden' })
  await locked(false)
  console.log('Esc, clique, HUD, pausa, continuação e parada conferidos.')
  await press('Jogo')
  const fps = page.getByTitle('Mouse FPS (projeto)', { exact: true })
  await fps.click()
  assert.equal(await fps.getAttribute('aria-pressed'), 'true')
  await key('F5')
  await game.waitFor()
  const aiming = async () => {
    await page.waitForFunction(
      () => document.pointerLockElement === document.querySelector('.sn-game canvas'),
    )
    assert.ok(await arrow.isHidden(), 'FPS não desenha a seta virtual')
  }
  await aiming()
  await game.dispatchEvent('pointermove', { pointerType: 'mouse', movementX: 2300, movementY: -950 })
  await aiming()
  await key('Escape')
  await locked(false)
  await game.evaluate((canvas) => {
    window.shots = 0
    canvas.addEventListener('pointerdown', () => window.shots++)
  })
  await game.click()
  await aiming()
  assert.equal(await page.evaluate(() => window.shots), 0, 'Recapturar não dispara')
  await game.dispatchEvent('pointerdown', { pointerType: 'mouse', button: 0 })
  assert.equal(await page.evaluate(() => window.shots), 1)
  await key('Control+Shift+p')
  await locked(false)
  await key('Control+Shift+p')
  await aiming()
  await key('F5')
  await game.waitFor({ state: 'hidden' })
  await locked(false)
  await fps.click()
  console.log('FPS, Esc, pausa e clique de recaptura conferidos.')
  // Simula um navegador com a API antiga, que avisa por evento depois do F5.
  await page.evaluate(() => {
    let pointer
    const change = () => document.dispatchEvent(new Event('pointerlockchange'))
    Object.defineProperty(document, 'pointerLockElement', { configurable: true, get: () => pointer })
    document.exitPointerLock = () => {
      pointer = null
      window.returnedPointer = true
      change()
    }
    HTMLCanvasElement.prototype.requestPointerLock = function () {
      window.allowPointer = () => {
        pointer = this
        change()
      }
    }
  })
  await key('F5')
  await page.waitForFunction(() => !!window.allowPointer)
  await key('F5')
  await game.waitFor({ state: 'hidden' })
  await page.evaluate(() => window.allowPointer())
  assert.ok(await page.evaluate(() => window.returnedPointer && !document.pointerLockElement))
  console.log('Resposta tardia devolveu a captura após F5.')
  await page.evaluate(() => {
    delete document.pointerLockElement
    delete document.exitPointerLock
    window.pointerRequests = 0
    HTMLCanvasElement.prototype.requestPointerLock = () => {
      window.pointerRequests++
      return Promise.reject(new DOMException('Sem permissão', 'NotAllowedError'))
    }
  })
  await key('F5')
  await game.waitFor()
  await page.waitForFunction(() => window.pointerRequests === 1)
  await game.click()
  await page.waitForFunction(() => window.pointerRequests === 2)
  await locked(false)
  await page.getByTitle('Prender mouse ao jogar', { exact: true }).click()
  await game.click()
  await key('F5')
  await game.waitFor({ state: 'hidden' })
  assert.equal(await page.evaluate(() => window.pointerRequests), 2)
  await fps.click()
  await key('F5')
  await game.waitFor()
  await page.waitForFunction(() => window.pointerRequests === 3)
  await game.evaluate((canvas) => {
    window.shots = 0
    canvas.addEventListener('pointerdown', () => window.shots++)
  })
  await game.click()
  await game.click()
  await locked(false)
  assert.equal(await page.evaluate(() => window.shots), 1, 'Permissão negada mantém o clique convencional')
  await key('F5')
  await game.waitFor({ state: 'hidden' })
  check()
  console.log('Recusa de permissão e opção de mouse livre conferidas.')
} finally {
  await b.close()
}
