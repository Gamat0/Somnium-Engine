// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { mkdirSync } from 'node:fs'
import { browser, file, freeMouse, watch } from './browser.mjs'

const target = file(process.argv[2] ?? 'dist/index.html')
const output = process.argv[3]
const title = 'Órbita do sul e a expedição das ilhas de âmbar'
const b = await browser()
const ctx = await b.newContext({ viewport: { width: 1280, height: 768 } })
const page = await ctx.newPage()
const check = watch(page)
const btn = (p, name) => p.getByRole('button', { name, exact: true }).first()
const fill = async (p, label, value) => {
  const field = p.getByLabel(label, { exact: true }).first()
  await field.fill(value)
  await field.blur()
}
async function shot(name) {
  if (!output) return
  mkdirSync(output, { recursive: true })
  await page.screenshot({ path: output + '/' + name + '.png', animations: 'disabled' })
}
async function rows(store = 'projects') {
  return page.evaluate(
    (table) =>
      new Promise((resolve, reject) => {
        const db = indexedDB.open('Somnium')
        db.onerror = () => reject(db.error)
        db.onsuccess = () => {
          const req = db.result.transaction(table).objectStore(table).getAll()
          req.onsuccess = () => {
            db.result.close()
            resolve(req.result)
          }
          req.onerror = () => reject(req.error)
        }
      }),
    store,
  )
}
const protectedShortcut = (key, ctrlKey = false) =>
  page.evaluate(
    ([key, ctrlKey]) => {
      const event = new KeyboardEvent('keydown', { key, ctrlKey, bubbles: true, cancelable: true })
      document.activeElement.dispatchEvent(event)
      return event.defaultPrevented
    },
    [key, ctrlKey],
  )
const tree = (p, name) => btn(p.locator('.tree'), name)
async function save(p) {
  await p.keyboard.press('Control+s')
  await p.waitForFunction(
    () =>
      document.querySelector('.statusbar')?.textContent.includes('Salvo ·') &&
      !document.querySelector('button[title="Salvar (Ctrl + S)"]')?.disabled,
  )
}
const open = async (p, name) => {
  await p.getByRole('article', { name, exact: true }).locator('.record-open').click()
  await p.locator('.studio').waitFor()
}
const leave = async () => {
  await btn(page, 'Voltar ao Hub').click()
  await page.locator('.hub').waitFor()
}
const has = (doc, name) => doc.scenes.some((s) => s.entities.some((e) => e.name === name))

try {
  await freeMouse(page)
  await page.goto(target)
  await btn(page, 'Novo projeto').click()
  await fill(page, 'Nome do projeto', title)
  await btn(page, 'Criar projeto').click()
  await page.locator('.studio').waitFor()
  const [original] = await rows()
  await btn(page, 'Adicionar objeto (Ctrl + Shift + A)').click()
  await btn(page.getByRole('dialog'), 'Jogador').click()
  await fill(page, 'Nome do objeto', 'Piloto')
  await save(page)
  const [saved] = await rows()
  assert.ok(has(saved, 'Piloto'))
  assert.deepEqual(await rows('previous'), [original])
  await save(page)
  assert.deepEqual(await rows('previous'), [original], 'Salvar sem editar deve preservar a versão anterior')
  assert.equal((await rows())[0].updated, saved.updated)
  console.log('Web · criar e salvar de novo preserva a cópia anterior')
  await leave()
  await open(page, title)
  await tree(page, 'Piloto').click()
  await fill(page, 'Nome do objeto', 'Nave')
  await page.keyboard.press('Control+z')
  await tree(page, 'Piloto').waitFor()
  await page.keyboard.press('Control+y')
  await tree(page, 'Nave').waitFor()
  await btn(page, 'Jogar (F5)').click()
  await page.locator('.sn-game').waitFor()
  assert.ok(await protectedShortcut('s', true), 'Ctrl+S em Play não salva a página do navegador')
  await page.keyboard.press('F5')
  await btn(page, 'Jogar (F5)').waitFor()
  assert.equal(await page.getByLabel('Nome do objeto', { exact: true }).inputValue(), 'Nave')
  await page.keyboard.press('Control+z')
  await tree(page, 'Piloto').waitFor()
  await leave()
  console.log('Web · reabrir, desfazer, refazer e parar preservam seleção e autoria')

  await btn(page, 'Opções do projeto').click()
  await btn(page, 'Recuperar versão anterior como cópia').click()
  await page.getByRole('article', { name: title + ' (recuperado)' }).waitFor()
  const recovered = (await rows()).find((p) => p.id !== original.id)
  assert.ok(recovered && !has(recovered, 'Piloto'))
  await page.evaluate(() =>
    localStorage.setItem(
      'somnium.prefs',
      JSON.stringify({ autosave: true, grid: true, snap: false, step: 0.5, stats: false }),
    ),
  )
  await open(page, title)
  await page.evaluate(() => localStorage.removeItem('somnium.prefs'))
  const other = await ctx.newPage()
  const checkOther = watch(other)
  await other.goto(target)
  await open(other, title)
  await tree(other, 'Piloto').click()
  await fill(other, 'Nome do objeto', 'Outra janela')
  await save(other)
  await other.close()
  checkOther()
  await page.bringToFront()
  await tree(page, 'Piloto').click()
  await fill(page, 'Nome do objeto', 'Local')
  await page
    .locator('.statusbar')
    .filter({ hasText: /outra janela.*Ctrl\+S/ })
    .waitFor()
  assert.match(await page.locator('.statusbar').innerText(), /Alterações pendentes/)
  assert.equal(await page.getByRole('dialog').count(), 0)
  assert.ok(
    has(
      (await rows()).find((p) => p.id === original.id),
      'Outra janela',
    ),
  )
  await shot('web-automatico')
  console.log(
    'Web · salvamento automático em conflito mantém as alterações pendentes e avisa sem interromper',
  )
  await btn(page, 'Voltar ao Hub').click()
  await btn(page, 'Salvar e sair').click()
  await page.getByRole('dialog', { name: 'Projeto alterado em outra janela' }).waitFor()
  assert.ok(await protectedShortcut('F5'), 'Não recarregar a página sobre a confirmação')
  assert.ok(await protectedShortcut('s', true), 'Ctrl+S no diálogo não salva a página')
  await btn(page, 'Continuar editando').click()
  await tree(page, 'Local').waitFor()
  assert.ok(
    has(
      (await rows()).find((p) => p.id === original.id),
      'Outra janela',
    ),
  )
  await page.keyboard.press('Control+s')
  await page.getByRole('dialog', { name: 'Projeto alterado em outra janela' }).waitFor()
  await shot('web-conflito')
  const copyAction = btn(page, 'Salvar cópia e voltar ao Hub')
  const copyName = page.getByLabel('Nome da cópia', { exact: true })
  await copyName.fill('  ')
  assert.ok(await copyAction.isDisabled())
  await copyName.fill('  Cópia da equipe  ')
  await copyAction.click()
  await page.locator('.hub').waitFor()
  const projects = await rows()
  assert.equal(projects.length, 3)
  assert.ok(
    has(
      projects.find((p) => p.id === original.id),
      'Outra janela',
    ),
  )
  const local = projects.find((p) => has(p, 'Local'))
  assert.ok(local && local.id !== original.id && local.name === 'Cópia da equipe')
  assert.ok(
    has(
      (await rows('previous')).find((p) => p.id === original.id),
      'Piloto',
    ),
  )
  console.log('Web · recuperação e conflito de duas janelas preservam as duas edições')

  const upload = (doc) =>
    page.locator('.hub input[type=file]').setInputFiles({
      name: 'Projeto.somnium.json',
      mimeType: 'application/json',
      buffer: Buffer.from(JSON.stringify(doc)),
    })
  await page.locator('.hub input[type=file]').setInputFiles({
    name: 'Incompleto.somnium',
    mimeType: 'application/json',
    buffer: Buffer.from('{"id":'),
  })
  await page
    .getByText(/Confira se o arquivo .* está completo/)
    .first()
    .waitFor()
  assert.deepEqual(await rows(), projects)
  await upload({ somniumFolder: 1, project: {}, files: {} })
  await page
    .getByText(/Salvar como.*somnium/i)
    .first()
    .waitFor()
  assert.deepEqual(await rows(), projects)
  await upload(saved)
  await page.locator('.studio').waitFor()
  await tree(page, 'Piloto').waitFor()
  const imported = (await rows()).find((p) => !projects.some((old) => p.id === old.id))
  assert.ok(imported && has(imported, 'Piloto'))
  assert.ok(
    has(
      (await rows()).find((p) => p.id === original.id),
      'Outra janela',
    ),
  )
  await leave()
  assert.equal(imported.name, original.name, 'O título do jogo permanece intacto')
  const label = imported.name + ' · Importado ' + imported.id.slice(0, 8)
  await page.reload()
  await page.getByRole('article', { name: original.name + ' · ID ' + original.id.slice(0, 8) }).waitFor()
  await page.getByRole('article', { name: label }).waitFor()
  await shot('web-projetos')
  await open(page, label)
  await tree(page, 'Piloto').waitFor()
  await leave()
  await open(page, original.name + ' · ID ' + original.id.slice(0, 8))
  await tree(page, 'Outra janela').waitFor()
  await leave()
  check()
  console.log('Web · distinguir o índice de pasta e importar como projeto independente')

  await page.setViewportSize({ width: 390, height: 844 })
  const search = page.getByLabel('Buscar projetos', { exact: true })
  await search.fill(imported.id.slice(0, 8))
  assert.equal(await page.getByRole('article').count(), 1)
  await page.getByRole('article', { name: label }).waitFor()
  await search.fill('')
  for (const mode of ['Lista', 'Grade']) {
    await btn(page, mode).click()
    const labels = page.locator('.record-open .project-id')
    assert.equal(await labels.count(), 2)
    assert.ok(
      await labels.evaluateAll((els) =>
        els.every((el) => {
          const box = el.getBoundingClientRect()
          const button = el.closest('.record-open').getBoundingClientRect()
          return (
            box.width > 0 &&
            box.left >= button.left &&
            box.right <= button.right + 1 &&
            el.scrollWidth <= el.clientWidth + 1
          )
        }),
      ),
      mode + ' deve manter visível o identificador mesmo com títulos longos',
    )
    await shot('web-compacto-' + mode.toLowerCase())
  }
  console.log('Web · localizar homônimos pelo ID na lista e em cartões com 390 px')
} catch (e) {
  await shot('web-falha')
  throw e
} finally {
  await b.close()
}
