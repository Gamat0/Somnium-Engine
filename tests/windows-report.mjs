// SPDX-License-Identifier: MIT
import { browser, file, watch } from './browser.mjs'
import { fileURLToPath } from 'node:url'
import { resolve, join, relative } from 'node:path'
import { existsSync, statSync } from 'node:fs'
import assert from 'node:assert/strict'
const root = resolve(process.argv[2] ?? 'reports/Somnium-0.19.0')
const b = await browser()
try {
  const page = await b.newPage({ viewport: { width: 1440, height: 920 } })
  const check = watch(page)
  await page.context().setOffline(true)
  await page.goto(file(join(root, 'index.html')))
  for (const game of ['Prisma.html', 'Web-Hangar.html']) {
    const link = page.locator('.hero a[href="' + game + '"]')
    assert.equal(await link.count(), existsSync(join(root, game)) ? 1 : 0, game)
  }
  const refs = await page.evaluate(async () => {
    for (const img of document.images) img.loading = 'eager'
    await Promise.all([...document.images].map((img) => img.decode()))
    for (const a of document.links)
      if (a.hash && !document.querySelector(a.hash)) throw Error('Âncora ausente ' + a.hash)
    return [...new Set([...document.links].filter((a) => !a.hash).map((a) => a.href))]
  })
  for (const href of refs) {
    assert.ok(href.startsWith('file:'))
    const path = fileURLToPath(href)
    assert.ok(!relative(resolve(root, '..'), path).startsWith('..'))
    const stat = statSync(path)
    assert.ok(stat.isFile() && stat.size > 0)
  }
  assert.equal(await page.locator('section>header>b').count(), 8)
  assert.ok((await page.locator('.gallery img').count()) >= 15)
  if (existsSync(join(root, 'editor-reimportar.png')))
    assert.equal(await page.locator('.gallery img[src$="editor-reimportar.png"]').count(), 1)
  if (existsSync(join(root, 'editor-busca-global.png'))) {
    for (const label of [
      'busca-global', 'usos', 'inspetor-depuracao', 'referencia', 'cena-2d', 'favoritos-camera', 'jogo-formatos', 'projeto-favoritos',
      'inspetor-filtro', 'historico-inspetor', 'layouts', 'painel-ampliado', 'renomear-lote',
      'conjuntos-selecao', 'pai-padrao',
    ]) {
      assert.equal(await page.locator(`.gallery img[src$="editor-${label}.png"]`).count(), 1, label)
    }
  }
  for (const key of ['editor-acompanhar', 'inspetor-massa-automatica-2d', 'Eventos/editor-eventos', 'Eventos/event-game'])
    if (existsSync(join(root, key + '.png')))
      assert.equal(await page.locator('.gallery img[src$="' + key + '.png"]').count(), 1, key)
  await page.screenshot({ path: join(root, 'previa-relatorio.png') })
  if (await page.locator('#comparar').count()) {
    const select = page.locator('#efeito')
    const total = await select.locator('option').count()
    assert.ok(total >= 18)
    assert.match(await select.locator('option').first().textContent(), /Órbita/)
    for (let i = 0; i < total; i++) {
      await select.selectOption({ index: i })
      assert.ok(
        await page.locator('#comparar').evaluate(async (box) => {
          const [a, b] = box.querySelectorAll('img')
          await Promise.all([a.decode(), b.decode()])
          return (
            a.src !== b.src &&
            b.src === box.querySelector('a').href &&
            a.naturalWidth === 1280 &&
            b.naturalWidth === 1280
          )
        }),
      )
    }
    await select.selectOption({ index: 0 })
    await page.locator('#divisao').press('End')
    assert.equal(
      await page.locator('#comparar').evaluate((box) => box.style.getPropertyValue('--cut')),
      '100%',
    )
    await page.locator('#divisao').fill('50')
    await page.locator('#comparar').screenshot({ path: join(root, 'comparar-perfis.png') })
  }
  await page.locator('a[href="#provas"]').first().click()
  await page.locator('details summary').first().click()
  assert.ok((await page.locator('details[open] li').count()) >= 100)
  await page.evaluate(() => {
    for (const d of document.querySelectorAll('details')) d.open = true
  })
  for (const width of [1440, 950, 768, 412, 360]) {
    await page.setViewportSize({ width, height: 790 })
    const extra = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth)
    assert.equal(extra, 0, 'Largura excedida em ' + width)
  }
  check()
  console.log(
    'Relatório offline · ' + refs.length + ' arquivos, imagens decodificadas, links e cinco larguras OK',
  )
} finally {
  await b.close()
}
