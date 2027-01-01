// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { build } from 'esbuild'
import { browser, file, watch, shot } from './browser.mjs'

const bundle = await build({ entryPoints: ['engine/sprites.ts'], format: 'esm', bundle: true, write: false })
const { spriteSheet, spriteFrame, spriteUV, spriteMoves } = await import(
  'data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].contents).toString('base64')
)
const sheet = { columns: 3, rows: 2, start: 1, end: 4, loop: true, pingpong: false }
const seq = (s) => Array.from({ length: 8 }, (_, i) => spriteFrame(s, 8, i / 8))
assert.deepEqual(seq(spriteSheet({ frames: 3 })), [0, 1, 2, 0, 1, 2, 0, 1])
assert.deepEqual(seq(sheet), [1, 2, 3, 4, 1, 2, 3, 4])
assert.deepEqual(seq({ ...sheet, loop: false }), [1, 2, 3, 4, 4, 4, 4, 4])
assert.deepEqual(seq({ ...sheet, pingpong: true }), [1, 2, 3, 4, 3, 2, 1, 2])
assert.deepEqual(seq({ ...sheet, pingpong: true, loop: false }), [1, 2, 3, 4, 3, 2, 1, 1])
assert.deepEqual(seq({ ...sheet, fixed: 5 }), Array(8).fill(5))
assert.equal(spriteFrame(sheet, 0, 99), 1)
assert.equal(spriteUV(sheet, 4).y, 0)
assert.equal(spriteUV(sheet, 2).y, 0.5)
assert.equal(
  spriteMoves({ shape: 'sprite', fps: 8, frames: 1, sheet: { ...sheet, columns: 1, rows: 6 } }),
  true,
)

const b = await browser()
try {
  const pg = await b.newPage({ viewport: { width: 1366, height: 768 } })
  const check = watch(pg)
  const dialog = pg.locator('dialog.sprite-dialog')
  const board = dialog.locator('.sp-board')
  const click = (name) => pg.getByRole('button', { name, exact: true }).first().click()
  const field = (name) => pg.getByLabel(name, { exact: true })
  const fill = async (name, n) => {
    await field(name).fill(String(n))
    await field(name).blur()
  }
  const point = async (i) => {
    const b = await board.boundingBox()
    return [b.x + (b.width * ((i % 3) + 0.5)) / 3, b.y + (b.height * (Math.floor(i / 3) + 0.5)) / 2]
  }
  const apply = () => dialog.getByRole('button', { name: 'Aplicar' }).click()
  await pg.goto(file('dist/index.html'))
  await click('Novo projeto')
  await click('Criar projeto')
  await click('Recursos')
  const png = await pg.evaluate(() => {
    const c = document.createElement('canvas')
    c.width = 288
    c.height = 192
    const ctx = c.getContext('2d')
    const colors = ['#ff0000', '#00ff00', '#0000ff', '#ffff00', '#ff00ff', '#00ffff']
    colors.forEach((color, i) => {
      ctx.fillStyle = color
      ctx.fillRect((i % 3) * 96, Math.floor(i / 3) * 96, 96, 96)
    })
    return c.toDataURL().split(',')[1]
  })
  await pg
    .locator('.files input[type=file]')
    .setInputFiles({ name: 'folha.png', mimeType: 'image/png', buffer: Buffer.from(png, 'base64') })
  await pg.locator('.file-grid button', { hasText: 'folha.png' }).first().dblclick()
  await click('Editar quadros')
  await fill('Colunas', 3)
  await fill('Linhas', 2)
  await pg.mouse.move(...(await point(1)))
  await pg.mouse.down()
  await pg.mouse.move(...(await point(4)), { steps: 6 })
  await pg.mouse.up()
  assert.equal(await field('Quadro inicial').inputValue(), '2')
  assert.equal(await field('Quadro final').inputValue(), '5')
  await fill('Quadros por segundo', 4)
  await dialog.getByLabel('Ida e volta').check()
  await pg.waitForFunction(() => document.querySelector('.sp-playback output')?.textContent === '4 / 6')
  await shot(pg, 'sprites')
  await apply()
  await click('Editar quadros')
  await click('Quadro fixo')
  await pg.mouse.click(...(await point(4)))
  await apply()
  await pg.keyboard.press('Control+z')
  await click('Editar quadros')
  assert.equal(await field('Quadros por segundo').inputValue(), '4')
  assert.equal(await dialog.getByLabel('Ida e volta').isChecked(), true)
  await click('Cancelar')
  await pg.keyboard.press('Control+y')
  await pg.keyboard.press('Control+d')
  await fill('Posição X', 2)
  await click('Editar quadros')
  await pg.mouse.click(...(await point(2)))
  await apply()
  await click('Jogar (F5)')
  // Duas instâncias da mesma textura devem mostrar recortes independentes.
  await pg.waitForFunction(() => {
    const canvas = document.querySelector('.sn-frame canvas')
    if (!canvas) return false
    const sample = document.createElement('canvas').getContext('2d')
    const pixel = (x) => {
      sample.drawImage(
        canvas,
        canvas.width / 2 + (x * canvas.height) / 10,
        canvas.height / 2,
        1,
        1,
        0,
        0,
        1,
        1,
      )
      return sample.getImageData(0, 0, 1, 1).data
    }
    const a = pixel(0),
      b = pixel(2)
    return a[0] > 220 && a[1] < 25 && a[2] > 220 && b[0] < 25 && b[1] < 25 && b[2] > 220
  })
  check()
  console.log('Folha de sprites, animação, grade, intervalo, histórico e UV independentes OK')
} finally {
  await b.close()
}
