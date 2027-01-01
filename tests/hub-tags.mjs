// SPDX-License-Identifier: MIT
// Cada execução abre um perfil temporário. Todos os projetos são criados pela interface.
import assert from 'node:assert/strict'
import { browser, file, watch } from './browser.mjs'

const b = await browser()
try {
  const page = await b.newPage({ viewport: { width: 1366, height: 768 } })
  const check = watch(page)
  await page.context().setOffline(true)
  const button = (name, root = page) => root.getByRole('button', { name, exact: true })
  const click = (name, root) => button(name, root).click()
  const project = (name) => page.getByRole('article', { name, exact: true })
  const search = page.getByLabel('Buscar projetos', { exact: true })
  const input = page.getByLabel('Etiquetas', { exact: true })
  const flat = 'Cais'
  const space = 'Mirante'
  const blank = 'Ilha'
  const all = [flat, space, blank]

  async function expectProjects(...expected) {
    const shown = await page
      .locator('.record:visible')
      .evaluateAll((rows) => rows.map((row) => row.getAttribute('aria-label')))
    assert.deepEqual(shown.sort(), expected.sort(), 'Projetos visíveis no Hub')
  }

  async function create(name, mode) {
    await click('Novo projeto')
    const dialog = page.getByRole('dialog', { name: 'Novo projeto' })
    await click('Cena ' + mode, dialog)
    await dialog.getByLabel('Nome do projeto', { exact: true }).fill(name)
    await click('Criar projeto', dialog)
    await click('Voltar ao Hub')
    await project(name).waitFor()
  }

  async function manage(name, action) {
    await click('Opções do projeto', project(name))
    await click(action, page.getByRole('dialog', { name, exact: true }))
  }

  async function edit(name, tags, action = 'Salvar') {
    await manage(name, 'Editar etiquetas')
    await input.fill(tags)
    await click(action)
    await input.waitFor({ state: 'hidden' })
  }

  async function filter(name) {
    await click('Filtrar')
    await click(name)
  }

  async function checkWidth() {
    await page.evaluate(() => document.fonts.ready)
    const overflow = await page
      .locator('.hub>main,.hub>aside,.hub .library,.hub .shelf,.hub .record,.hub .modal-body')
      .evaluateAll((nodes) =>
        nodes.filter((el) => el.scrollWidth > el.clientWidth + 1).map((el) => el.className || el.tagName),
      )
    assert.deepEqual(overflow, [], 'Estouro horizontal no Hub em 390 px')
  }

  await page.goto(file(process.argv[2] ?? 'dist/index.html'))
  await page.locator('.welcome').waitFor()
  await create(flat, '2D')
  await create(space, '3D')
  await create(blank, '2D')
  await click('Lista')
  await edit(flat, '#Ação; ação, História')
  await manage(space, 'Editar etiquetas')
  for (const invalid of ['A, B, C, D, E, F', 'x'.repeat(25)]) {
    await input.fill(invalid)
    assert.equal(await input.getAttribute('aria-invalid'), 'true')
    assert.ok(await button('Salvar').isDisabled())
  }
  await input.fill('')
  await click('#Ação', page.getByRole('dialog', { name: 'Editar etiquetas' }))
  assert.equal(await input.inputValue(), 'Ação')
  await click('Salvar')
  await edit(blank, 'Protótipo')
  await button('Filtrar por #Protótipo', project(blank)).waitFor()
  await edit(blank, '')
  await edit(flat, 'Rascunho', 'Cancelar')
  await click('Favorito', project(space))
  await click('Favorito', project(blank))
  await page.reload()
  await project(flat).waitFor()
  await expectProjects(...all)
  await manage(flat, 'Editar etiquetas')
  assert.equal(await input.inputValue(), 'Ação, História')
  await click('Cancelar')
  assert.equal(await button('Filtrar por #Protótipo', project(blank)).count(), 0)
  assert.ok(await button('Opções do projeto', project(flat)).evaluate((el) => el.matches(':focus')))
  const tagNav = page.getByRole('navigation', { name: 'Etiquetas dos projetos' })
  assert.equal(await button('Filtrar projetos por #Ação', tagNav).locator('small').innerText(), '2')
  await click('Filtrar projetos por #Ação', tagNav)
  await expectProjects(flat, space)
  await click('Filtrar projetos por #Ação', tagNav)
  await click('Ver todas as etiquetas', tagNav)
  await page.keyboard.press('Escape')
  assert.ok(await button('Ver todas as etiquetas', tagNav).evaluate((el) => el.matches(':focus')))
  await edit(blank, 'Ação contínua')
  await search.fill('#acao')
  await expectProjects(...all)
  await search.press('Escape')
  await click('Filtrar por #Ação', project(space))
  await expectProjects(flat, space)
  await click('Limpar tudo')
  await edit(blank, '')

  await search.fill('#acao')
  await expectProjects(flat, space)
  await search.press('Escape')
  await expectProjects(...all)
  await click('Filtrar por #Ação', project(flat))
  await expectProjects(flat, space)
  await click('Somente favoritos')
  await expectProjects(space)
  await filter('2D')
  await expectProjects()
  await click('Remover filtro 2D')
  await expectProjects(space)
  await click('Remover filtro #Ação')
  await expectProjects(space, blank)
  await filter('2D')
  await expectProjects(blank)
  await click('Limpar tudo')
  await expectProjects(...all)

  await filter('Sem etiquetas')
  await expectProjects(blank)
  await click('Limpar tudo')
  await filter('3D')
  await expectProjects(space)
  await click('Limpar tudo')
  await manage(space, 'Arquivar')
  await expectProjects(flat, blank)
  await click('Arquivados')
  await button('Filtrar por #Ação', project(space)).waitFor()
  await manage(space, 'Restaurar')
  await click('Projetos')
  await expectProjects(...all)
  // Nas duas colunas, a seta vertical mantém a coluna e a horizontal percorre a linha.
  await click('Grade')
  await page.setViewportSize({ width: 920, height: 620 })
  await page.keyboard.press('Control+k')
  const links = page.locator('.record-open')
  const focused = (i) => links.nth(i).evaluate((el) => el.matches(':focus'))
  await search.press('ArrowDown')
  assert.ok(await focused(0))
  await page.keyboard.press('ArrowDown')
  assert.ok(await focused(2))
  await page.keyboard.press('Home')
  await page.keyboard.press('ArrowRight')
  assert.ok(await focused(1))
  await page.keyboard.press('ArrowUp')
  assert.ok(await search.evaluate((el) => el.matches(':focus')))
  await click('Ver etiquetas do projeto', project(flat))
  await click('#História', page.getByRole('dialog', { name: 'Escolher etiqueta' }))
  await expectProjects(flat)
  await click('Limpar tudo')

  await page.setViewportSize({ width: 390, height: 844 })
  await click('Filtrar')
  await checkWidth()
  await click('Sem etiquetas')
  await expectProjects(blank)
  await click('Limpar tudo')
  for (const view of ['Lista', 'Grade']) {
    await click(view)
    assert.equal(await button(view).getAttribute('aria-pressed'), 'true')
    await expectProjects(...all)
    await checkWidth()
    await click('Filtrar por #Ação', project(space))
    await expectProjects(space, flat)
    await checkWidth()
    await click('Limpar tudo')
  }
  await manage(flat, 'Editar etiquetas')
  await input.waitFor()
  await checkWidth()
  await click('Cancelar')
  await edit(space, 'Ação, Personagem, Plataforma, Física, Aventura')
  await edit(blank, 'Teste, Exploração')
  await click('Filtrar')
  const tagSearch = page.getByLabel('Buscar etiqueta', { exact: true })
  await tagSearch.fill('fisica')
  await tagSearch.press('Enter')
  await expectProjects(space)
  await click('Limpar tudo')
  await page.keyboard.press('Control+k')
  await search.fill('Mirante')
  await search.press('Enter')
  await click('Voltar ao Hub')
  await project(space).waitFor()
  await expectProjects(...all)
  check()
  console.log('Hub offline, etiquetas, busca, filtros, arquivo, persistência e exibição em 390 px OK')
} finally {
  await b.close()
}
