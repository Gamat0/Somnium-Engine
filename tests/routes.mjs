// Faz a entrada passar pelo DOM dos builds finais. Só o relógio de RAF é controlado.
import { browser, file, watch, shot, fixedClock } from './browser.mjs'
import assert from 'node:assert/strict'
const b = await browser()
try {
  const fromWindows = process.argv[2]
  for (const name of fromWindows
    ? ['prism']
    : ['tides', 'lookout', 'doors', 'stars', 'archipelago', 'boreal', 'prism']) {
    const pg = await b.newPage({ viewport: { width: 800, height: 450 } })
    const check = watch(pg)
    await fixedClock(pg)
    await pg.route(/^https?:/, (route) => {
      throw Error('Solicitação externa ' + route.request().url())
    })
    await pg.goto(file(fromWindows || 'build/games/' + name + '.html'))
    await pg.waitForFunction(() => window.started(), null, { polling: 40 })
    const advance = (n) => pg.evaluate((n) => window.advance(n), n)
    const hold = async (k, n) => {
      await pg.keyboard.down(k)
      await advance(n)
      await pg.keyboard.up(k)
    }
    await advance(0)
    if (name === 'prism') {
      if (/Bosque|forest/i.test(fromWindows ?? '')) {
        await advance(2)
        for (const action of ['apagadas', 'acesas']) {
          await pg.keyboard.down('l')
          await advance(2)
          await pg.keyboard.up('l')
          await advance(1)
          await pg.waitForFunction(
            (text) => document.querySelector('.sn-prompt').textContent.includes(text),
            action,
            { polling: 40 },
          )
        }
      }
      await advance(18)
      for (const [key, n] of [
        ['w', 38],
        ['d', 128],
        ['w', 85],
        ['a', 128],
      ]) {
        await hold(key, n - 32)
        await pg.keyboard.down('Space')
        await hold(key, 32)
        await pg.keyboard.up('Space')
        await advance(21)
      }
    } else if (name === 'tides') {
      await advance(24)
      for (const steps of [48, 47, 48, 47, 47, 48]) {
        await pg.keyboard.down('Space')
        await hold('d', steps)
        await pg.keyboard.up('Space')
        await advance(24)
      }
    } else if (name === 'lookout') {
      await hold('a', 60)
      await hold('w', 70)
      await advance(4)
      for (let i = 0; i < 3; i++) {
        await hold('e', 1)
        await advance(2)
      }
      await hold('d', 120)
      await hold('e', 1)
      await hold('a', 60)
      await hold('w', 189)
      await hold('e', 1)
      await advance(150)
    } else if (name === 'doors') {
      await hold('w', 72)
      await hold('a', 55)
      await hold('w', 40)
      await hold('e', 20)
      assert.match(await pg.locator('.sn-prompt').textContent(), /trancada/)
      await hold('d', 110)
      await pg.keyboard.press('e')
      await advance(46)
      await hold('w', 40)
    } else if (name === 'stars') {
      await advance(30)
      for (const n of [50, 49, 51]) {
        await pg.keyboard.down('Space')
        await hold('d', n)
        await pg.keyboard.up('Space')
        await advance(26)
      }
    } else if (name === 'boreal') {
      for (const [key, n] of [
        ['a', 68],
        ['w', 70],
        ['e', 1],
        ['d', 132],
        ['e', 1],
        ['a', 60],
        ['w', 155],
        ['a', 70],
        ['e', 1],
        ['d', 60],
        ['e', 1],
      ])
        await hold(key, n)
      await advance(125)
    } else {
      await advance(25)
      await hold('a', 36)
      await hold('d', 72)
      await hold('w', 34)
      await pg.keyboard.down('Space')
      await hold('w', 38)
      await pg.keyboard.up('Space')
      await hold('a', 36)
      await hold('w', 15)
    }
    const label = await pg.locator('.sn-result strong').textContent()
    console.log(name, label)
    if (name === 'tides') assert.equal(label, 'O farol voltou a brilhar!')
    else if (name === 'lookout') assert.equal(label, 'O farol do Mirante voltou a guiar os barcos!')
    else assert.match(label, /encontrou|estrelas são|despertou|Resgate a caminho|cristais recuperados/)
    await shot(pg, 'win-' + name)
    await pg.keyboard.press('r')
    await advance(1)
    await pg.waitForFunction(() => document.querySelector('.sn-result').hidden, null, { polling: 40 })
    if (name === 'prism') assert.match(await pg.locator('.sn-ui').textContent(), /0 *\/ *4/)
    else if (name === 'tides') assert.match(await pg.locator('.sn-ui').textContent(), /0 *\/ *5/)
    else if (name === 'lookout') assert.match(await pg.locator('.sn-ui').textContent(), /Aponte as agulhas/)
    else if (name !== 'doors') assert.match(await pg.locator('.sn-ui').textContent(), /0 *(?:\/|DE) *3/)
    check()
    await pg.close()
  }
} finally {
  await b.close()
}
