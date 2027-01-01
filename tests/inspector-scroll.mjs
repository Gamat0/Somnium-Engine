// SPDX-License-Identifier: MIT
// node tests/inspector-scroll.mjs [index.html]
import assert from 'node:assert/strict'
import { browser, file, watch } from './browser.mjs'

const b = await browser()
try {
  const page = await b.newPage({ viewport: { width: 1366, height: 768 } })
  const check = watch(page)
  const press = (name) => page.getByRole('button', { name, exact: true }).click()
  const panel = page.locator('.inspector.property-inspector')
  const frames = (number) =>
    page.evaluate(async (n) => {
      for (let i = 0; i < n; i++) await new Promise(requestAnimationFrame)
    }, number)
  await page.goto(file(process.argv[2] ?? 'dist/index.html'))
  await press('Novo projeto')
  await page.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await press('Criar projeto')
  await press('Objeto')
  await page.getByRole('menuitem', { name: 'Formas 3D', exact: true }).hover()
  await page.getByRole('menuitem', { name: 'Cubo', exact: true }).click()
  const add = panel.getByRole('button', { name: 'Adicionar componente', exact: true })
  for (const query of ['fisica', 'partículas', 'luz']) {
    await add.click()
    const search = panel.getByLabel('Buscar componente', { exact: true })
    await search.fill(query)
    await search.press('Enter')
    await search.waitFor({ state: 'hidden' })
    if (query === 'fisica') await panel.getByLabel('Tipo de corpo').selectOption('dynamic')
  }
  assert.ok((await panel.locator('.fold').count()) >= 5, 'Objeto com vários componentes')

  // A própria roda percorre o painel. Meça todos os quadros, não só a posição
  // final, para detectar saltos que retornam ao limite no quadro seguinte.
  for (const [width, height, focus] of [
    [1280, 660, false],
    [1536, 900, false],
    [1366, 768, true],
  ]) {
    await page.setViewportSize({ width, height })
    if (focus) await panel.getByLabel('Massa (kg)', { exact: true }).focus()
    const box = await panel.boundingBox()
    await page.mouse.move(box.x + box.width * 0.45, box.y + (focus ? box.height - 36 : box.height * 0.62))
    await page.mouse.wheel(0, -10000)
    await page.waitForFunction(() => document.querySelector('.inspector').scrollTop <= 1)
    await frames(3)
    await panel.evaluate((el) => {
      const end = el.querySelector('.attach > button')
      const sample = () => {
        const r = el.getBoundingClientRect()
        return [el.scrollTop, el.scrollHeight - el.clientHeight, end.getBoundingClientRect().bottom - r.bottom]
      }
      const samples = [sample()]
      let id
      const tick = () => {
        samples.push(sample())
        id = requestAnimationFrame(tick)
      }
      tick()
      el.finishScroll = () => {
        cancelAnimationFrame(id)
        return samples
      }
    })
    for (let i = 0; i < 18; i++) {
      await page.mouse.wheel(0, 120)
      await frames(1)
    }
    await frames(12)
    const samples = await panel.evaluate((el) => el.finishScroll())
    const [top, limit, offset] = samples.at(-1)
    assert.ok(limit > 150 && Math.abs(limit - top) <= 1, 'A roda alcança o fim do Inspetor')
    assert.ok(offset <= 1 && offset >= -60, 'Adicionar componente continua visível no fim')
    assert.ok(
      samples.every(([y, h], i) => Math.abs(h - limit) <= 1 && (!i || y >= samples[i - 1][0] - 1)),
      'Rolar para baixo não volta nem altera a altura da lista',
    )
    const bottom = samples.findIndex(([y]) => y >= limit - 1)
    assert.ok(
      samples.length - bottom >= 10 && samples.slice(bottom).every(([, , v]) => Math.abs(v - offset) <= 1),
      'O último componente não oscila ao insistir na roda nem após soltá-la',
    )
    await page.mouse.wheel(0, -120)
    await page.waitForFunction((last) => document.querySelector('.inspector').scrollTop < last - 1, limit)
    console.log(`Inspetor Web · ${width}×${height} · ${samples.length} quadros · fim estável em ${top}px`)
  }
  check()
} finally {
  await b.close()
}
