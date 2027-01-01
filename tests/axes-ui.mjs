// SPDX-License-Identifier: MIT
import { browser, file, watch, shot } from './browser.mjs'
import assert from 'node:assert/strict'
const b = await browser()
const pg = await b.newPage({ viewport: { width: 1390, height: 900 } })
const check = watch(pg)
pg.setDefaultTimeout(12000)
const btn = (name) => pg.getByRole('button', { name, exact: true }).first()
const click = (name) => btn(name).click()
const field = (name) => pg.getByLabel(name, { exact: true }).first()
const open = async () => {
  await click('Configurar projeto')
  await click('Eixos')
}
try {
  await pg.context().setOffline(true)
  await pg.goto(file('dist/index.html'))
  await click('Novo projeto')
  await pg.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await field('Nome do projeto').fill('Exemplo de eixos')
  await click('Criar projeto')
  await pg.locator('.studio').waitFor()
  await open()
  await click('Configurar Horizontal')
  assert.equal(await pg.locator('.axis-options button').count(), 2)
  await click('Novo eixo')
  await field('Nome do eixo').fill('Remo')
  await field('Botão negativo').fill('KeyA')
  await click('Capturar · Botão positivo')
  await pg.keyboard.press('d')
  assert.equal(await field('Botão positivo').inputValue(), 'KeyD')
  await field('Sensibilidade').fill('1')
  await click('Testar eixo')
  await pg.keyboard.down('d')
  await pg.waitForFunction(
    () => document.querySelector('[aria-label="Leitura bruta"]').textContent === '1.000',
  )
  await pg.waitForFunction(
    () => Number(document.querySelector('[aria-label="Leitura suavizada"]').textContent) > 0.12,
  )
  await shot(pg, 'axes-web')
  await pg.keyboard.up('d')
  await pg.waitForFunction(
    () => Number(document.querySelector('[aria-label="Leitura suavizada"]').textContent) === 0,
  )
  await click('Duplicar')
  await field('Tipo de entrada').selectOption('joystick')
  await field('Controle').selectOption('2')
  await field('Canal').selectOption('4')
  for (const width of [860, 700, 640, 390]) {
    await pg.setViewportSize({ width, height: 730 })
    const sizes = await pg
      .locator('.axis-dialog .modal-body')
      .evaluate((el) => [el.clientWidth, el.scrollWidth])
    assert(sizes[1] <= sizes[0] + 1, 'Estouro na largura ' + width + ' ' + sizes)
  }
  await pg.setViewportSize({ width: 1390, height: 900 })
  await click('Aplicar')
  await open()
  assert.equal(await pg.locator('.axis-options button').count(), 4)
  await pg.locator('.axis-options button').last().click()
  assert.equal(await field('Controle').inputValue(), '2')
  assert.equal(await field('Nome do eixo').inputValue(), 'Remo')
  await click('Excluir')
  await click('Cancelar')
  await open()
  assert.equal(await pg.locator('.axis-options button').count(), 4)
  await click('Controles')
  await click('+ Nova ação')
  await field('Ação 1').fill('Desviar')
  await field('Botões da ação 1').fill('KeyQ,pad:y')
  await click('Aplicar')
  await click('Configurar projeto')
  await click('Controles')
  assert.equal(await field('Ação 1').inputValue(), 'Desviar')
  await click('Cancelar')
  check()
  console.log(
    'Eixos Web · captura, teste ao vivo, configuração, persistência, cancelamento, ações e 4 larguras OK',
  )
} catch (err) {
  await shot(pg, 'axes-erro')
  throw err
} finally {
  await b.close()
}
