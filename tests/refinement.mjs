// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { browser, file, freeMouse, watch, shot } from './browser.mjs'

const b = await browser()
const pg = await b.newPage({ viewport: { width: 1520, height: 940 } })
const errors = watch(pg)
const btn = (name) => pg.getByRole('button', { name, exact: true })
const click = (name) => btn(name).click()
const entry = (name) => pg.getByRole('menuitem', { name, exact: true }).click()
const key = (code) => pg.keyboard.press(code)
const layout = async (name) => {
  await pg.getByTitle('Layout do editor').click()
  await entry(name)
}
const rect = async (locator) => {
  const r = await locator.boundingBox()
  assert.ok(r)
  return r
}
const tab = (name) => pg.locator('.work-tab[data-panel="' + name + '"]')
const name = () => pg.getByLabel('Nome do objeto').inputValue()
const stack = (k) => pg.locator('.work-stack').filter({ has: tab(k) })
const checkBounds = async () => {
  const list = await pg
    .locator('.work-stack:visible')
    .evaluateAll((panels) => panels.map((el) => el.getBoundingClientRect().toJSON()))
  for (const a of list) {
    assert.ok(a.width > 0 && a.height > 0)
    for (const b of list)
      if (a !== b) assert.ok(a.right <= b.left || b.right <= a.left || a.bottom <= b.top || b.bottom <= a.top)
  }
  const overflow = await pg.locator('.main-panels').evaluate((el) => el.scrollWidth - el.clientWidth)
  assert.equal(overflow, 0)
}
const drag = async (k, target, fx, fy, cancel = false) => {
  const a = await rect(tab(k)),
    r = await rect(target)
  const x = a.x + a.width / 2,
    y = a.y + a.height / 2
  await pg.mouse.move(x, y)
  await pg.mouse.down()
  await pg.mouse.move(x - 6, y + 7)
  await pg.mouse.move(r.x + r.width * fx, r.y + r.height * fy, { steps: 8 })
  await pg.locator('.tab-target').waitFor()
  if (cancel) await key('Escape')
  await pg.mouse.up()
  await pg.locator('.tab-shield').waitFor({ state: 'detached' })
}
const announce = (msg) => console.log('  ✓ ' + msg)
try {
  pg.setDefaultTimeout(12500)
  await freeMouse(pg)
  await pg.goto(file(process.argv[2] ?? 'dist/index.html'))
  await pg.getByRole('button', { name: 'Ver todos os modelos', exact: true }).click()
  await pg.locator('.card').filter({ hasText: 'Ilhas de Âmbar' }).click()
  await click('Criar projeto')
  await click('Guardião')
  await pg.evaluate(() => document.fonts.ready)
  await pg.waitForFunction(
    () => !document.querySelector('.statusbar').textContent.includes('Compilando'),
    {},
    { timeout: 60000 },
  )
  await checkBounds()
  await shot(pg, 'editor-final')
  await click('Fixar Inspetor')
  await click('Sol')
  assert.equal(await name(), 'Guardião')
  const x = pg.getByLabel('Posição X', { exact: true })
  const before = Number(await x.inputValue())
  await x.fill(String(before + 1))
  await x.blur()
  await click('Desafixar Inspetor')
  assert.equal(await name(), 'Sol')
  await click('Guardião')
  assert.equal(Number(await x.inputValue()), before + 1)
  // A seleção muda antes de voltar a edição, mesmo se o Inspetor continua fixado.
  await click('Fixar Inspetor')
  const activeRow = pg.locator('.tree .tree-row.current .node span')
  await key('Control+z')
  assert.equal(await activeRow.textContent(), 'Sol')
  assert.equal(await name(), 'Guardião')
  assert.equal(Number(await x.inputValue()), before + 1)
  await key('Control+z')
  assert.equal(await activeRow.textContent(), 'Sol')
  assert.equal(Number(await x.inputValue()), before)
  await click('Desafixar Inspetor')
  assert.equal(await name(), 'Sol')
  await click('Guardião')
  assert.equal(Number(await x.inputValue()), before)
  await click('Menu da aba Inspetor')
  await entry('Recolher componentes')
  assert.equal(await pg.locator('.inspector .fold .fields:visible').count(), 0)
  await click('Menu da aba Inspetor')
  await entry('Expandir componentes')
  await x.waitFor()
  announce('Inspetor fixado, histórico e cabeçalhos')
  await key('Control+k')
  const query = pg.getByRole('combobox', { name: 'Buscar em tudo' })
  await query.fill('guardiao')
  await pg.locator('.finder-items').getByRole('option').first().waitFor()
  await shot(pg, 'busca-global')
  await key('Enter')
  assert.equal(await name(), 'Guardião')
  await click('Restaurar vista')
  await click('Busca global')
  await query.fill('t:script')
  const script = pg.locator('.finder-items button').first()
  const title = await script.locator('span').first().innerText()
  await key('Shift+Enter')
  await pg.locator('.file-grid button').filter({ hasText: title }).waitFor()
  await click('Busca global')
  await query.fill('> nova cena')
  await key('Enter')
  await pg.getByRole('dialog', { name: 'Nova cena' }).waitFor()
  await key('Escape')
  await click('Recursos')
  announce('Busca global de objetos, arquivos e comandos')
  const firstWidth = (await rect(stack('scene'))).width
  await drag('camera', stack('scene'), 0.94, 0.46, true)
  assert.equal((await rect(stack('scene'))).width, firstWidth)
  await drag('camera', stack('scene'), 0.94, 0.46)
  assert.equal(await pg.locator('.world-view canvas').count(), 2)
  await checkBounds()
  const half = (await rect(stack('scene'))).width
  assert.ok(half < firstWidth && half > firstWidth * 0.4)
  await click('Proporção da prévia')
  await entry('9∶16 · 720 × 1280')
  const camera = pg
    .locator('.world-view')
    .filter({ hasNot: pg.locator('.scene-tools') })
    .locator('canvas')
  await pg.waitForFunction(() => {
    const preview = [...document.querySelectorAll('.world-view')]
      .find((div) => !div.querySelector('.scene-tools'))
      ?.querySelector('canvas')
    return preview && Math.abs(preview.offsetWidth / preview.offsetHeight - 9 / 16) < 0.01
  })
  const old = await rect(camera)
  await pg.getByLabel('Escala da prévia').press('ArrowRight')
  assert.ok((await rect(camera)).width > old.width)
  await click('Ajustar ao painel')
  await click('Proporção da prévia')
  await entry('Personalizar tamanho…')
  await pg.getByRole('dialog').getByLabel('Largura').fill('900')
  await pg.getByRole('dialog').getByLabel('Altura').fill('900')
  await click('Usar na prévia')
  await pg.waitForFunction(() => document.querySelector('.resolution')?.textContent.includes('900 × 900'))
  await click('Silenciar prévia')
  await click('Estatísticas do jogo')
  await shot(pg, 'cena-e-jogo')
  await layout('Salvar layout…')
  await pg.getByRole('dialog').getByLabel('Nome do layout').fill('Estúdio')
  await pg.getByRole('dialog').getByRole('button', { name: 'Salvar', exact: true }).click()
  await drag('camera', tab('scene'), 0.1, 0.5)
  assert.equal(await pg.locator('.world-view canvas').count(), 1)
  assert.deepEqual(
    await stack('scene')
      .locator('.work-tab')
      .evaluateAll((list) => list.map((b) => b.dataset.panel)),
    ['camera', 'scene'],
  )
  await layout('Estúdio')
  assert.equal(await pg.locator('.world-view canvas').count(), 2)
  await tab('console').click({ button: 'right' })
  await entry('Fechar aba')
  assert.equal(await tab('console').count(), 0)
  await key('Control+4')
  await tab('console').waitFor()
  await click('Projeto')
  await checkBounds()
  announce('Arraste, cancelamento, divisão, reordenação, cenas simultâneas, formato, zoom e layout salvo')
  await click('Maximizar ao jogar')
  await key('F5')
  await pg.locator('.sn-game canvas').waitFor({ timeout: 60000 })
  await pg.waitForFunction(
    () => document.querySelector('.game-stats')?.textContent.includes('FPS'),
    {},
    { timeout: 30000 },
  )
  assert.equal((await rect(stack('camera'))).width, 1520)
  assert.equal(await pg.locator('.sn-game').count(), 1)
  const game = await rect(pg.locator('.sn-game canvas'))
  assert.ok(Math.abs(game.width / game.height - 1) < 0.01)
  await click('Proporção da prévia')
  await entry('Projeto · 1280 × 720')
  await pg.waitForFunction(() => {
    const c = document.querySelector('.sn-game canvas')
    return Math.abs(c.offsetWidth / c.offsetHeight - 16 / 9) < 0.02
  })
  await click('Ativar som da prévia')
  await click('Parar (F5)')
  await pg.locator('.sn-game').waitFor({ state: 'detached' })
  assert.equal((await rect(stack('scene'))).width, half)
  await click('Maximizar ao jogar')
  announce('Jogo maximizado, mudança de proporção sem reinício e restauração')
  await click('Desempenho')
  await click('Congelar gráfico')
  await pg.getByLabel('Métrica do gráfico').selectOption('ms')
  await pg.getByLabel('Histórico de CPU por quadro').waitFor()
  assert.equal(await pg.getByLabel('Métrica do gráfico').locator('option').count(), 8)
  await shot(pg, 'desempenho')
  await click('Retomar gráfico')
  await click('Console')
  await click('Limpar console')
  const records = pg.locator('.record-line').filter({ hasText: 'Projeto verificado' })
  await click('Verificar')
  await records.first().waitFor()
  await click('Verificar')
  await records.nth(1).waitFor()
  await click('Agrupar mensagens iguais')
  assert.equal(await records.count(), 1)
  await click('Mensagens')
  assert.equal(await records.count(), 0)
  await click('Mensagens')
  const filter = pg.getByLabel('Filtrar console')
  await filter.fill('texto inexistente')
  assert.equal(await records.count(), 0)
  await filter.fill('VERIFICADO')
  await pg.getByLabel('Registros do Console').press('ArrowDown')
  assert.equal(await records.getAttribute('aria-selected'), 'true')
  await shot(pg, 'console')
  await key('Escape')
  assert.equal(await records.getAttribute('aria-selected'), 'false')
  await click('Pausar o jogo em caso de erro')
  assert.equal(await btn('Pausar o jogo em caso de erro').getAttribute('aria-pressed'), 'true')
  await click('Pausar o jogo em caso de erro')
  await click('Projeto')
  announce('Métricas, congelamento, agrupamento, filtros, navegação e pausa por erro')
  await tab('hierarchy').click({ button: 'middle' })
  assert.equal(await tab('hierarchy').count(), 0)
  await key('F2')
  await pg.locator('.tree input').first().waitFor()
  await key('Escape')
  await layout('Estúdio')
  for (const label of [
    'Coluna dupla',
    'Panorâmico',
    'Programação',
    'Vertical',
    'Horizontal',
    'Cena e jogo',
    'Padrão',
  ]) {
    await layout(label)
    for (const [width, height] of [
      [1920, 1080],
      [1024, 640],
      [1366, 768],
    ]) {
      await pg.setViewportSize({ width, height })
      await pg.waitForTimeout(80)
      await checkBounds()
    }
  }
  await layout('Estúdio')
  await click('Voltar ao Hub')
  if (await pg.getByRole('dialog').count()) await click('Descartar')
  await pg.locator('.record>button').first().click()
  await pg.locator('.studio').waitFor()
  assert.equal(await pg.locator('.world-view canvas').count(), 2)
  await pg.getByTitle('Layout do editor').click()
  await pg.getByRole('menuitem', { name: 'Excluir layout', exact: true }).hover()
  await pg.getByRole('menu', { name: 'Excluir layout' }).getByRole('menuitem', { name: 'Estúdio' }).click()
  await pg.getByRole('dialog').getByRole('button', { name: 'Excluir', exact: true }).click()
  await layout('Restaurar layout')
  assert.equal(await pg.locator('.world-view canvas').count(), 1)
  announce('Sete layouts, redimensionamento, persistência, exclusão e restauração')
  errors()
} catch (error) {
  console.error((await pg.locator('body').innerText()).slice(-870))
  await shot(pg, 'refinamento-erro')
  throw error
} finally {
  await b.close()
}
