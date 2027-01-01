// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { browser, file, watch, shot } from './browser.mjs'
const app = await browser()
const page = await app.newPage({ viewport: { width: 1440, height: 900 } })
const check = watch(page)
const button = (name, root = page) => root.getByRole('button', { name, exact: true })
const menu = (name) => page.getByRole('menuitem', { name, exact: true })
const field = (name) => page.getByLabel(name, { exact: true })
const obj = (name) => button(name, page.locator('.tree'))
const snap = async (name) => {
  await button('Intervalo de encaixe').click()
  await menu(name).click()
}
const create = async (name, x) => {
  await button('Objeto').click()
  await menu('Formas 3D').hover()
  await menu(name).click()
  for (const [axis, value] of [['X', x], ['Y', 0.35]]) {
    const input = field('Posição ' + axis)
    await input.fill(String(value))
    await input.blur()
  }
}
const verify = async (axis, n) => assert.equal(Number(await field('Posição ' + axis).inputValue()), n)
try {
  page.setDefaultTimeout(8500)
  await page.goto(file(process.argv[2] ?? 'dist/index.html'))
  await button('Novo projeto').click()
  await page.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await button('Criar projeto').click()
  await create('Cubo', -1.5)
  await snap('1 un.')
  await snap('Alinhar à grade X')
  await verify('X', -2)
  await verify('Y', 0.35)
  await snap('Alinhar à grade X')
  await page.keyboard.press('Control+z')
  await verify('X', -1.5)
  await create('Esfera', 2.3)
  await obj('Cubo').click({ modifiers: ['Control'] })
  await snap('Manter distâncias do grupo')
  await button('Intervalo de encaixe').click()
  if (process.argv[3]) await page.screenshot({ path: process.argv[3] + '/Grade.png' })
  await menu('Alinhar à grade X').click()
  await page.keyboard.press('Control+z')
  assert.equal(await page.locator('.tree-row.current').count(), 2)
  await page.keyboard.press('Control+y')
  await obj('Cubo').click()
  await verify('X', -1.9)
  await verify('Y', 0.35)
  await obj('Esfera').click()
  await verify('X', 1.9)
  await verify('Y', 0.35)
  check()
  console.log('Grade Web · passo, eixo único, centro do grupo, desfazer sem etapa vazia e refazer OK')
} catch (err) {
  await shot(page, 'erro-grade-web')
  throw err
} finally { await app.close() }
