// SPDX-License-Identifier: MIT
import { browser, file, watch, shot } from './browser.mjs'
import { readFileSync, existsSync } from 'node:fs'
import { join } from 'node:path'
import { fileURLToPath } from 'node:url'
import assert from 'node:assert/strict'
import { Resvg } from '@resvg/resvg-js'
import { windowsIcon, sizes } from '../art/signature.mjs'
const kit = process.argv[2] ?? 'release/Identidade-Somnium'
const ico = readFileSync(join(kit, 'Icones/Somnium.ico'))
assert.deepEqual(ico, windowsIcon())
assert.equal(ico.readUInt16LE(4), sizes.length)
for (const [index, size] of sizes.entries()) {
  const at = 6 + index * 16,
    length = ico.readUInt32LE(at + 8),
    pos = ico.readUInt32LE(at + 12)
  assert.equal(ico[at] || 256, size)
  const data = ico.subarray(pos, pos + length)
  assert.equal(data.length, length)
  assert.equal(data.readUInt32BE(16), size)
  assert.equal(data.readUInt32BE(20), size)
}
const b = await browser()
try {
  const pg = await b.newPage({ viewport: { width: 1360, height: 940 } })
  const check = watch(pg)
  await pg.context().setOffline(true)
  await pg.goto(file(join(kit, 'Guia.html')))
  const picture = pg.locator('#art')
  const ready = () => picture.evaluate((e) => e.decode())
  await ready()
  await shot(pg, 'guia-da-marca')
  assert.equal(await pg.locator('.palette button').count(), 5)
  const paths = new Set()
  for (const [width, height] of [
    [1360, 940],
    [1024, 768],
    [390, 844],
  ]) {
    await pg.setViewportSize({ width, height })
    for (const form of await pg.locator('#style button').all()) {
      await form.click()
      for (const theme of await pg.locator('#colors button').all()) {
        await theme.click()
        await ready()
        const current = await picture.getAttribute('src')
        assert.equal(await pg.locator('#svg').getAttribute('href'), current)
        assert.equal(await pg.locator('#png').getAttribute('href'), current.replace('.svg', '.png'))
        if (!paths.has(current)) {
          const png = readFileSync(join(kit, current.replace('.svg', '.png')))
          const artwork = readFileSync(join(kit, current), 'utf8')
          assert.doesNotMatch(artwork, /<(?:text|image|script)\b/)
          const rendered = new Resvg(artwork, {
            fitTo: { mode: 'width', value: png.readUInt32BE(16) },
          }).render()
          assert.ok(rendered.asPng().equals(png))
          const pixels = rendered.pixels
          assert.equal(pixels[3], 0)
          assert.ok(pixels.some((a, i) => i % 4 === 3 && a === 255))
          paths.add(current)
        }
        assert.ok(
          await pg.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1),
          'Estouro no guia em ' + width,
        )
        if (width === 1360 && current.endsWith('Engine-Vertical-Fundo-Claro.svg'))
          await shot(pg, 'marca-vertical')
      }
    }
    console.log('Guia offline · ' + width + ' px · ' + paths.size + ' variações')
  }
  assert.equal(paths.size, 12)
  for (const href of await pg.locator('a').evaluateAll((list) => list.map((el) => el.href)))
    assert.ok(existsSync(fileURLToPath(href)), href)
  check()
  console.log('Logo transparente, SVG, PNG, links de download e 10 resoluções no ICO verificados')
} finally {
  await b.close()
}
