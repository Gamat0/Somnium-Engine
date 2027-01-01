// O navegador de teste usa um perfil temporário, sem projetos do usuário.
import { browser, file, watch } from './browser.mjs'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'

const b = await browser()
try {
  const page = await b.newPage({ viewport: { width: 1366, height: 768 } })
  const check = watch(page)
  await page.context().setOffline(true)
  const btn = (name) => page.getByRole('button', { name, exact: true }).first()
  const click = (name) => btn(name).click()
  const pick = (name) => page.locator('.creator nav button').filter({ hasText: name }).click()
  const field = page.getByLabel('Nome do projeto', { exact: true })
  const cards = page.locator('.record')
  const names = () => page.locator('.record b').allTextContents()
  async function back() {
    await click('Voltar ao Hub')
    await cards.first().waitFor()
  }
  async function sizes() {
    for (const [width, height] of [
      [1440, 900],
      [1024, 680],
      [390, 844],
      [1366, 768],
    ]) {
      await page.setViewportSize({ width, height })
      await page.evaluate(async () => {
        await document.fonts.ready
        await Promise.all([...document.images].map((e) => e.decode()))
      })
      const overflows = await page
        .locator('.hub>main,.hub>aside,.hub .modal-body,.hub .card')
        .evaluateAll((elements) =>
          elements
            .filter((el) => el.scrollWidth > el.clientWidth + 1)
            .map((el) => el.className || el.tagName),
        )
      assert.deepEqual(overflows, [], 'Estouro horizontal em ' + width + 'px')
    }
  }
  await page.goto(file(process.argv[2] ?? 'dist/index.html'))
  await page.locator('.welcome').waitFor()
  await sizes()
  await click('Ver todos os modelos')
  await sizes()
  for (const mode of ['3D', '2D']) {
    await click(mode)
    const modes = await page.locator('.model .dimension').allTextContents()
    assert.ok(modes.length && modes.every((m) => m === mode), 'Filtro de modelos ' + mode)
    assert.equal(await page.locator('.blank-models .card').count(), 2)
  }
  await page.locator('.card').filter({ hasText: 'Rota das Estrelas' }).click()
  await sizes()
  assert.equal(await field.inputValue(), 'Rota das Estrelas')
  await pick('Cena 3D')
  assert.equal(await field.inputValue(), 'Meu jogo')
  await field.fill('   ')
  assert.ok(await btn('Criar projeto').isDisabled())
  await field.fill('Órbita 10')
  await pick('Cena 2D')
  assert.equal(await field.inputValue(), 'Órbita 10')
  await field.press('Enter')
  await back()
  assert.deepEqual(await names(), ['Órbita 10'])
  await click('Novo projeto')
  await field.fill('Órbita 2')
  await click('Criar projeto')
  await back()
  assert.deepEqual(await names(), ['Órbita 2', 'Órbita 10'])
  await page.keyboard.press('Control+k')
  const search = page.getByLabel('Buscar projetos')
  assert.ok(await search.evaluate((e) => e.matches(':focus')))
  await search.fill('  orbita 10  ')
  assert.deepEqual(await names(), ['Órbita 10'])
  await search.fill('outro')
  await page.getByText('Nenhum resultado', { exact: true }).waitFor()
  await search.press('Escape')
  assert.equal(await cards.count(), 2)
  await click('Lista')
  await page.getByLabel('Ordenar', { exact: true }).selectOption('name')
  assert.deepEqual(await names(), ['Órbita 2', 'Órbita 10'])
  await click('Favorito')
  await click('Favoritos')
  assert.deepEqual(await names(), ['Órbita 2'])
  await click('Projetos')
  await click('Manual')
  await page.keyboard.press('Control+k')
  assert.ok(await page.getByLabel('Buscar no manual').evaluate((e) => e.matches(':focus')))
  await page.keyboard.press('Escape')

  // A importação por arrasto deve criar uma cópia com outro identificador.
  await click('Opções do projeto')
  const saved = page.waitForEvent('download')
  await click('Exportar arquivo .somnium')
  const project = JSON.parse(await readFile(await (await saved).path(), 'utf8'))
  project.name = 'Órbita 1 — ' + 'projeto longo '.repeat(6).trim()
  async function drop(name) {
    await page.locator('.hub').evaluate(
      (hub, { name, text }) => {
        const dataTransfer = new DataTransfer()
        dataTransfer.items.add(new File([text], name))
        for (const type of ['dragover', 'drop'])
          hub.dispatchEvent(new DragEvent(type, { bubbles: true, cancelable: true, dataTransfer }))
      },
      { name, text: JSON.stringify(project) },
    )
  }
  await drop('errado.txt')
  await page.getByText(/Solte um único arquivo/).waitFor()
  assert.equal(await cards.count(), 2)
  await drop('copia.somnium')
  await back()
  assert.deepEqual(await names(), [project.name, 'Órbita 2', 'Órbita 10'])
  assert.equal(await btn('Lista').getAttribute('aria-pressed'), 'true')
  assert.equal(await page.getByLabel('Ordenar', { exact: true }).inputValue(), 'name')
  await sizes()
  await click('Grade')
  await sizes()
  check()
  console.log('Hub offline, modelos, nome, busca, ordenação, arrasto e quatro tamanhos de janela OK')
} finally {
  await b.close()
}
