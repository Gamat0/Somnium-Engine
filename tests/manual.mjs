import { browser, file, watch, shot } from './browser.mjs'
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
const b = await browser()
try {
  const page = await b.newPage({ viewport: { width: 1360, height: 870 } })
  const check = watch(page)
  await page.context().setOffline(true)
  const btn = (name) => page.getByRole('button', { name, exact: true }).first()
  await page.goto(file('dist/Manual.html'))
  await page.getByRole('heading', { name: 'Seu primeiro jogo na Somnium' }).waitFor()
  await page.evaluate(() => document.fonts.ready)
  await shot(page, 'manual')
  await page.getByRole('link', { name: 'Scripts em C#' }).click()
  await page.getByRole('heading', { name: 'Scripts em C#', exact: true }).waitFor()
  await page.getByRole('link', { name: 'corpos, contatos e sprites', exact: true }).first().click()
  await page.getByRole('heading', { name: 'Corpos, contatos e sprites em C#', exact: true }).waitFor()
  await page.goBack()
  await page.getByRole('heading', { name: 'Scripts em C#', exact: true }).waitFor()
  await page.getByRole('link', { name: 'guia de edição em uma IDE' }).click()
  await page.waitForURL('**/Manual.html#ide')
  await page.goBack()
  await page.getByRole('heading', { name: 'Scripts em C#', exact: true }).waitFor()
  const query = page.getByLabel('Buscar no manual')
  await page.keyboard.press('Control+k')
  assert.ok(await query.evaluate((e) => e.matches(':focus')))
  await query.fill('luz pulsante')
  await page.locator('.guide-match').filter({ hasText: 'Faça uma luz pulsar' }).first().click()
  await page.locator('.paper pre').first().waitFor()
  await page.waitForFunction(() => document.querySelector('.guide article')?.scrollTop > 0)
  await shot(page, 'manual-extension')
  assert.ok(page.url().includes('#extensoes/'))
  await page.reload()
  await page.waitForFunction(() => document.querySelector('.guide article')?.scrollTop > 0)
  await page.evaluate(() => {
    Object.defineProperty(navigator, 'clipboard', {
      configurable: true,
      value: {
        writeText: async (s) => {
          window.copied = s
        },
      },
    })
  })
  await btn('Copiar').click()
  await page.waitForFunction(() => window.copied?.includes('const pulse: Behavior'))
  assert.equal(await page.evaluate(() => window.copied), await page.locator('pre>code').first().textContent())
  assert.match(await page.locator('.copy-code').first().innerText(), /Copiado|Ctrl/)
  await btn('Identidade visual').click()
  await page.getByText('Trocar uma peça por vez', { exact: true }).last().waitFor()
  await page.goBack()
  await page.getByRole('heading', { name: 'Escreva uma extensão' }).waitFor()
  for (const [width, height] of [
    [1360, 870],
    [1024, 680],
    [393, 852],
  ]) {
    await page.setViewportSize({ width, height })
    for (const section of await page.locator('.guide nav>button:not(.sub-link)').all()) {
      await section.click()
      assert.ok(
        await page.locator('.guide article').evaluate((e) => e.scrollWidth <= e.clientWidth + 1),
        'Estouro lateral em ' + (await section.innerText()) + ' (' + width + ')',
      )
      assert.ok((await page.locator('.guide article h1').count()) === 1)
      assert.equal(
        await page.locator('.guide article a[href*=".md"]:not([href^="https:"])').count(),
        0,
        'Referência externa ao manual offline em ' + (await section.innerText()),
      )
    }
  }
  await page.setViewportSize({ width: 1360, height: 870 })
  for (const [name, slug] of [['Jardim das Marés', 'jardim'], ['Mirante do Sol', 'mirante']]) {
    await btn('Modelos e estilos').click()
    await page.getByRole('link', { name, exact: true }).click()
    await page.waitForURL('**/Manual.html#' + slug)
    await page.getByRole('heading', { name, exact: true }).waitFor()
  }
  await page.goto(file('dist/index.html'))
  await btn('Abrir guia rápido').click()
  await page.getByRole('link', { name: 'Scripts em C#' }).click()
  await page.getByRole('heading', { name: 'Scripts em C#', exact: true }).waitFor()
  assert.equal(page.url(), file('dist/index.html'))
  await btn('Compilar e modificar').click()
  await shot(page, 'manual-internal')
  await page.keyboard.press('Escape')
  await btn('Preferências').click()
  await btn('Código aberto e licenças').click()
  await page.getByRole('heading', { name: 'Licenças e créditos' }).waitFor()
  const fullLicense = readFileSync('dist/Licencas.txt', 'utf8').replace(/\r\n?/g, '\n')
  assert.ok(
    (await page.locator('.guide pre').textContent()) === fullLicense,
    'Os créditos precisam manter o texto integral.',
  )
  assert.equal(await page.locator('.guide article a').count(), 0)
  check()
  console.log('Manual offline, navegação, busca, exemplos, licenças e três tamanhos de janela OK')
} finally {
  await b.close()
}
