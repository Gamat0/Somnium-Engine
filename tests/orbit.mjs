import { browser, file, watch, shot, fixedClock } from './browser.mjs'
import { strFromU8, unzlibSync } from 'fflate'
import assert from 'node:assert/strict'

const b = await browser()
try {
  const pg = await b.newPage({ viewport: { width: 1104, height: 621 } })
  const check = watch(pg)
  await pg.context().setOffline(true)
  await pg.goto(file('build/games/orbit.html'))
  const ui = pg.locator('.sn-ui')
  const start = ui.locator('button')
  await start.waitFor({ state: 'visible' })

  // O jogo deve conter o assembly executável, sem o compilador ou os fontes do editor.
  const payload = await pg.locator('#somnium').textContent()
  const game = JSON.parse(strFromU8(unzlibSync(Buffer.from(payload, 'base64'))))
  assert.equal(await pg.locator('#somnium-runtime').count(), 1)
  assert.equal(await pg.locator('#somnium-compiler').count(), 0)
  assert.ok(game.managed.assembly)
  assert.deepEqual(Object.values(game.managed.classes).sort(), [
    'Entrada',
    'Ondas',
    'Piloto',
    'Pulso',
    'Sonda',
  ])
  assert.ok(game.scripts.every((f) => !f.code))

  await shot(pg, 'orbit')
  if (process.argv.includes('--cover')) await pg.locator('.sn-frame').screenshot({ path: 'art/orbit.png' })
  await start.click()
  await start.waitFor({ state: 'hidden' })
  await pg.keyboard.down('Space')
  await pg.waitForFunction(() => document.querySelector('.sn-ui')?.textContent?.includes('1 / 6'))
  await pg.keyboard.up('Space')
  await shot(pg, 'orbit-game')

  // Ao recarregar, controle apenas o relógio. A entrada ainda passa pelo DOM e pelo worker .NET.
  await fixedClock(pg)
  await pg.reload()
  await pg.waitForFunction(() => window.started(), null, { polling: 40 })
  const advance = (n) => pg.evaluate((n) => window.advance(n), n)
  const enter = async () => {
    await pg.keyboard.press('Enter')
    await advance(1)
  }
  await advance(0)
  assert.match(await ui.innerText(), /Recorde\s+1/)
  await enter()
  await pg.keyboard.down('Space')
  await advance(70)
  // A nave percorre uma unidade a cada oito passos. Cada onda dura 75 passos.
  for (const dx of [-3, 6, -3, 4, -8]) {
    const key = dx < 0 ? 'a' : 'd'
    const frames = Math.abs(dx) * 8
    await pg.keyboard.down(key)
    await advance(frames)
    await pg.keyboard.up(key)
    await advance(75 - frames)
  }
  await advance(50)
  await pg.keyboard.up('Space')
  assert.match(await ui.textContent(), /6 \/ 6/)
  assert.match(await ui.textContent(), /Escudo\s+3/)
  assert.equal(await pg.locator('.sn-result strong').textContent(), 'Setor protegido!')
  await shot(pg, 'win-orbit')

  await pg.keyboard.press('r')
  await pg.waitForFunction(() => /Recorde\s+6/.test(document.querySelector('.sn-ui')?.textContent), null, {
    polling: 40,
  })
  await enter()
  await advance(480)
  assert.match(await ui.textContent(), /Escudo\s+0/)
  assert.equal(await pg.locator('.sn-result strong').textContent(), 'Fim de jogo')
  check()
  console.log('Órbita C# offline, botão, recorde, vitória sem dano, reinício e derrota OK')
} finally {
  await b.close()
}
