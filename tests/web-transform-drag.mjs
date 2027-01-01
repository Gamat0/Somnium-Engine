// SPDX-License-Identifier: MIT
// node tests/web-transform-drag.mjs [index.html]
import assert from 'node:assert/strict'
import { browser, file, watch } from './browser.mjs'

const app = await browser()
const page = await app.newPage({ viewport: { width: 1440, height: 900 } })
const check = watch(page)
const button = (name) => page.getByRole('button', { name, exact: true })
const menu = (name) => page.getByRole('menuitem', { name, exact: true })
const field = (name) => page.getByLabel(name, { exact: true })
const key = (code) => page.keyboard.press(code)
const create = async (name) => {
  await button('Objeto').click()
  await menu('Formas 3D').hover()
  await menu(name).click()
}
// Compare o contorno desenhado na Cena, sem depender das nuvens animadas nem do texto no Inspetor.
async function outline() {
  const pixels = await page.locator('.world-view:has(.scene-tools) canvas').evaluate(async (canvas) => {
    await new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve)))
    const buffer = document.createElement('canvas')
    buffer.width = canvas.width
    buffer.height = canvas.height
    const ctx = buffer.getContext('2d')
    ctx.drawImage(canvas, 0, 0)
    const { data } = ctx.getImageData(0, 0, buffer.width, buffer.height)
    let count = 0,
      sum = 0
    for (let i = 0; i < data.length; i += 4) {
      if (data[i] > 245 && data[i + 1] > 134 && data[i + 1] < 165 && data[i + 2] < 55) {
        count++
        sum += i
      }
    }
    return { count, sum }
  })
  assert.ok(pixels.count > 60, 'Contorno da seleção ausente')
  return pixels
}
async function drag(label, dx) {
  const axis = page
    .locator('.inspector .axis')
    .filter({ has: field(label) })
    .locator('b')
  const box = await axis.boundingBox()
  const x = Math.floor(box.x + box.width / 2)
  const y = Math.floor(box.y + box.height / 2)
  await page.mouse.move(x, y)
  await page.mouse.down()
  await page.mouse.move(x + dx, y, { steps: 5 })
  return outline()
}
try {
  await page.goto(file(process.argv[2] ?? 'dist/index.html'))
  await button('Novo projeto').click()
  await page.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await button('Criar projeto').click()
  await create('Cubo')
  await key('Control+s')
  await page.waitForFunction(() => document.querySelector('.statusbar')?.textContent.includes('Salvo'))
  const original = await outline()
  const moved = await drag('Posição X', 80)
  assert.notDeepEqual(moved, original, 'A posição deve mudar antes de soltar')
  assert.match(await page.locator('.statusbar').innerText(), /Salvo/)
  await page.mouse.up()
  assert.deepEqual(await outline(), moved)
  await key('Control+z')
  assert.deepEqual(await outline(), original)
  assert.match(await page.locator('.statusbar').innerText(), /Salvo/)

  assert.notDeepEqual(await drag('Rotação Y', 100), original)
  await key('Escape')
  assert.deepEqual(await outline(), original)
  await page.mouse.up()
  await key('Control+y')
  assert.deepEqual(await outline(), moved, 'Cancelar deve preservar Refazer')
  await button('Vincular escala proporcional').click()
  assert.notDeepEqual(await drag('Escala X', 50), moved)
  assert.equal(await field('Escala Z').inputValue(), '1.5')
  await page.evaluate(() => window.dispatchEvent(new Event('blur')))
  await page.mouse.up()
  assert.deepEqual(await outline(), moved)
  await create('Esfera')
  await field('Posição X').fill('-1')
  await field('Posição X').blur()
  await button('Cubo').click({ modifiers: ['Control'] })
  const group = await outline()
  assert.notDeepEqual(await drag('Escala X', 40), group)
  await page.locator('.scrubbing .axis0 b').dispatchEvent('pointercancel', { pointerId: 1 })
  await page.mouse.up()
  assert.deepEqual(await outline(), group)
  const shifted = await drag('Posição X', 50)
  assert.notDeepEqual(shifted, group)
  assert.match(await page.locator('.mixed-preview').innerText(), /de -0,5 a 1,3/)
  await page.mouse.up()
  assert.deepEqual(await outline(), shifted, 'Os dois objetos devem acompanhar o arraste')
  await key('Control+z')
  assert.deepEqual(await outline(), group)
  await key('Control+y')
  assert.deepEqual(await outline(), shifted)
  check()
  console.log('Transformação Web · prévia na Cena, escala vinculada, cancelamento e histórico em grupo OK')
} finally {
  await app.close()
}
