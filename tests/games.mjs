import { browser, file, watch, shot } from './browser.mjs'
import fs from 'node:fs'
import assert from 'node:assert/strict'
const b = await browser()
try {
  for (const name of ['tides', 'lookout', 'stars', 'doors', 'archipelago', 'boreal', 'prism']) {
    const pg = await b.newPage({ viewport: { width: 1024, height: 576 } })
    const check = watch(pg)
    await pg.route(/^https?:/, (route) => {
      throw Error('Solicitação externa ' + route.request().url())
    })
    await pg.goto(file('build/games/' + name + '.html'))
    await pg.locator('.sn-hint').waitFor({ state: 'visible' })
    await pg.locator('.sn-loading').waitFor({ state: 'hidden' })
    await pg.waitForTimeout(850)
    await shot(pg, name)
    if (process.argv.includes('--covers') || process.argv.includes('--cover-' + name)) {
      const uri = await pg.locator('canvas').evaluate((canvas) => canvas.toDataURL('image/webp', 0.93))
      fs.writeFileSync('art/' + name + '.webp', Buffer.from(uri.split(',')[1], 'base64'))
    }
    console.log(name, await pg.title())
    await pg.keyboard.press('p')
    await pg.locator('.sn-result').waitFor({ state: 'visible' })
    assert.equal(await pg.locator('.sn-result strong').textContent(), 'Jogo pausado')
    await pg.getByRole('button', { name: 'Continuar' }).click()
    await pg.locator('.sn-result').waitFor({ state: 'hidden' })
    check()
    await pg.close()
  }
} finally {
  await b.close()
}
