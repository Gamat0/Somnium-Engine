// SPDX-License-Identifier: MIT
// Recria as folhas de prévias do Hub Web a partir das capas renderizadas em Direct3D 12.
// Executar após "npm run native" se a arte de um exemplo ou de um estilo mudar.
import { browser, watch } from '../tests/browser.mjs'
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import assert from 'node:assert/strict'
const { version } = JSON.parse(readFileSync('package.json'))
const root = join('dist', 'Windows-' + version, 'Library')
const { templates, looks } = JSON.parse(readFileSync(join(root, 'catalog.json')))
const target = process.argv[2] || 'art/looks'
mkdirSync(target, { recursive: true })
const b = await browser()
try {
  const p = await b.newPage()
  await p.context().setOffline(true)
  const ok = watch(p)
  for (const { key } of templates.filter((t) => !['flat', 'space'].includes(t.key))) {
    const inputs = looks.map(
      (l) =>
        'data:image/png;base64,' +
        readFileSync(join(root, key + (l.profile ? '-' + l.key : '') + '.png'), 'base64'),
    )
    const result = await p.evaluate(async (urls) => {
      const canvas = document.createElement('canvas')
      canvas.width = 512
      canvas.height = 288 * urls.length
      const ctx = canvas.getContext('2d')
      ctx.imageSmoothingQuality = 'high'
      for (const [i, url] of urls.entries()) {
        const pic = new Image()
        pic.src = url
        await pic.decode()
        if (pic.width * 9 !== pic.height * 16) throw Error('Proporção inválida')
        ctx.drawImage(pic, 0, i * 288, 512, 288)
      }
      return canvas.toDataURL('image/webp', 0.92)
    }, inputs)
    assert.ok(result.startsWith('data:image/webp;base64,'))
    const data = Buffer.from(result.split(',')[1], 'base64')
    writeFileSync(join(target, key + '.webp'), data)
    console.log(key, looks.length, data.length)
  }
  ok()
} finally {
  await b.close()
}
