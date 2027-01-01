// O mesmo build com preferências salvas, tradução, toque e entrada simulada de controle.
import { browser, file, freeMouse, watch, shot, fixedClock } from './browser.mjs'
import assert from 'node:assert/strict'
const b = await browser()
try {
  const pg = await b.newPage({ viewport: { width: 1280, height: 720 }, hasTouch: true })
  const check = watch(pg)
  await pg.context().setOffline(true)
  await pg.goto(file('build/games/boreal.html'))
  const text = pg.locator('.sn-ui')
  const quality = pg.locator('.sn-quality')
  const pause = pg.locator('.sn-pause')
  const volume = pg.locator('.sn-options input')
  const settings = pg.locator('.sn-result')
  await text.getByText(/Ligue os relés/).waitFor()
  await pause.tap()
  await settings.waitFor()
  await pg.getByLabel('Idioma', { exact: true }).selectOption('en')
  await settings.getByText('Game paused').waitFor()
  await quality.selectOption('performance')
  await volume.evaluate((el) => {
    el.value = '0.27'
    el.dispatchEvent(new Event('input', { bubbles: true }))
  })
  await pg.waitForFunction(() => document.querySelector('canvas').width === 640)
  await shot(pg, 'settings')
  await pg.keyboard.press('p')
  await settings.waitFor({ state: 'hidden' })
  assert.match(await text.innerText(), /Power up relays/)
  await pg.getByRole('button', { name: 'Interact', exact: true }).waitFor()
  await shot(pg, 'touch')
  await pg.reload()
  await text.getByText(/Power up relays/).waitFor()
  await pause.tap()
  await settings.waitFor()
  assert.equal(await volume.inputValue(), '0.27')
  assert.equal(await quality.inputValue(), 'performance')
  await pg.getByLabel('Language', { exact: true }).selectOption('pt-BR')
  await quality.selectOption('full')
  await pg.waitForFunction(() => document.querySelector('canvas').width === 1280)
  await pg.getByRole('button', { name: 'Continuar' }).tap()
  await pg.getByRole('button', { name: 'Interagir', exact: true }).waitFor()
  await text.getByText(/Ligue os relés/).waitFor()
  console.log('Idioma, volume, resolução de desempenho e recarga offline OK')
  check()
  // A emulação substitui apenas os eixos e os botões que o navegador recebe.
  await fixedClock(pg)
  await pg.addInitScript(() => {
    window.gamepad = {
      connected: true,
      axes: [0, 0, 0, 0],
      buttons: Array.from({ length: 16 }, () => ({ pressed: false })),
    }
    Object.defineProperty(navigator, 'getGamepads', { value: () => [window.gamepad] })
  })
  await pg.reload()
  await pg.waitForFunction(() => window.started(), null, { polling: 40 })
  const advance = (n) => pg.evaluate((n) => window.advance(n), n)
  await advance(0)
  const cdp = await pg.context().newCDPSession(pg)
  const touch = async (name, steps) => {
    const point = await pg.getByRole('button', { name, exact: true }).boundingBox()
    assert.ok(point)
    await cdp.send('Input.dispatchTouchEvent', {
      type: 'touchStart',
      touchPoints: [{ x: point.x + point.width / 2, y: point.y + point.height / 2 }],
    })
    await advance(steps)
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] })
  }
  await touch('Esquerda', 68)
  await touch('Mover para cima', 70)
  await touch('Interagir', 1)
  assert.match(await text.innerText(), /1 DE 3/)
  const pad = async (x, y, use, steps) => {
    await pg.evaluate(
      ([x, y, use]) => {
        gamepad.axes = [x, y, 0, 0]
        gamepad.buttons[1].pressed = use
      },
      [x, y, use],
    )
    await advance(steps)
  }
  await pad(1, 0, false, 132)
  await pad(0, 0, true, 1)
  assert.match(await text.innerText(), /2 DE 3/)
  check()
  console.log('Dois relés ligados usando botões de toque e Gamepad API emulada')
  await pg.close()
  const e = await b.newPage({ viewport: { width: 1366, height: 780 } })
  const clean = watch(e)
  await e.context().setOffline(true)
  await freeMouse(e)
  await e.goto(file('dist/index.html'))
  const click = (name) => e.getByRole('button', { name, exact: true }).first().click()
  const field = (name) => e.getByLabel(name, { exact: true })
  await click('Ver todos os modelos')
  await e.locator('.card').filter({ hasText: 'Estação Boreal' }).click()
  await click('Criar projeto')
  await click('Configurar projeto')
  await click('Idiomas')
  await field('Código do novo idioma').fill('pt-br')
  assert.ok(await e.getByRole('button', { name: 'Idioma', exact: true }).isDisabled())
  await field('Código do novo idioma').fill('es')
  await click('Idioma')
  await field('Filtrar textos').fill('restore')
  await field('restore · es').fill('Enciende los dos relés')
  await shot(e, 'idiomas')
  await click('Aplicar')
  await click('Jogar (F5)')
  await e
    .locator('.sn-ui')
    .getByText(/Ligue os relés/)
    .waitFor({ timeout: 60000 })
  await e.keyboard.press('p')
  await e.locator('.sn-result').waitFor()
  await field('Idioma').selectOption('es')
  await e.locator('.sn-ui').getByText('Enciende los dos relés').waitFor()
  assert.match(await e.locator('.sn-ui').textContent(), /RELÉS/)
  await click('Parar (F5)')
  clean()
  console.log('Tabela do editor, fallback em português e prévia C# em espanhol OK')
} finally {
  await b.close()
}
