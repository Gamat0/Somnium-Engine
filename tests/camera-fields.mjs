// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { mkdirSync } from 'node:fs'
import { browser, file, watch } from './browser.mjs'

const b = await browser()
try {
  const page = await b.newPage({ viewport: { width: 1440, height: 960 } })
  const check = watch(page)
  page.setDefaultTimeout(8000)
  await page.context().setOffline(true)
  const click = (name) => page.getByRole('button', { name, exact: true }).click()
  const panel = page.locator('.inspector')
  const field = (name) => panel.getByLabel(name, { exact: true })
  const number = async (name) => Number(await field(name).inputValue())
  const set = async (name, n) => {
    await field(name).fill(String(n))
    await field(name).blur()
  }
  await page.goto(file(process.argv[2] ?? 'dist/index.html'))
  await click('Novo projeto')
  await page.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await click('Criar projeto')
  await page.locator('.studio').waitFor()
  await click('Câmera principal')
  const near = 'Corte próximo', far = 'Corte distante', angle = 'Campo de visão'
  assert.equal(await number(near), 0.3)
  assert.equal(await number(far), 1000)
  assert.equal(await number(angle), 60)
  const [width, height] = (await panel.locator('.camera-resolution span').innerText()).split(' × ').map(Number)
  await field('Eixo do FOV').selectOption('horizontal')
  assert.ok(Math.abs((await number(angle)) - Math.atan(Math.tan(Math.PI / 6) * width / height) * 360 / Math.PI) < 0.001)
  await set(angle, 90)
  await field('Eixo do FOV').selectOption('vertical')
  assert.ok(Math.abs((await number(angle)) - Math.atan(height / width) * 360 / Math.PI) < 0.001)
  await set(angle, 60)
  await field('Projeção').selectOption('orthographic')
  assert.equal(await field(angle).count(), 0)
  assert.equal(await number('Tamanho ortográfico'), 5)
  await set('Tamanho ortográfico', 2.5)
  await set(near, 2)
  await set(far, 1)
  assert.ok((await number(far)) > (await number(near)))
  await click('Restaurar planos de corte')
  assert.equal(await number(near), 0.3)
  assert.equal(await number(far), 1000)
  await page.keyboard.press('Control+z')
  assert.equal(await number(near), 2)
  await click('Restaurar planos de corte')
  await field('Projeção').selectOption('perspective')
  assert.equal(await number(angle), 60)
  await field('Projeção').selectOption('orthographic')
  assert.equal(await number('Tamanho ortográfico'), 2.5)
  await field('Pós-processamento').uncheck()
  assert.equal(await field('Suavizar bordas (FXAA)').count(), 0)
  await field('Pós-processamento').check()
  await field('Suavizar bordas (FXAA)').check()
  await field('Projeção').selectOption('perspective')
  await field(angle).focus()
  mkdirSync('reports/camera-web', { recursive: true })
  for (const width of [1440, 1120]) {
    await page.setViewportSize({ width, height: 960 })
    assert.ok(await panel.locator('.camera-section').evaluateAll(sections =>
      sections.length >= 5 && sections.every((s) => s.scrollWidth <= s.clientWidth + 1)))
    await page.screenshot({ path: 'reports/camera-web/camera-' + width + '.png' })
  }
  check()
  console.log('Câmera Web OK · FOV nos dois eixos, tamanho ortográfico, planos, histórico, efeitos e duas larguras')
} finally {
  await b.close()
}
