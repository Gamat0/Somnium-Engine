// SPDX-License-Identifier: MIT
import { browser, file, watch, shot } from './browser.mjs'
import assert from 'node:assert/strict'
import { createHash } from 'node:crypto'
const b = await browser()
try {
  const p = await b.newPage({ viewport: { width: 1366, height: 820 } })
  const ok = watch(p)
  await p.context().setOffline(true)
  await p.goto(file(process.argv[2] ?? 'dist/index.html'))
  const click = (name) => p.getByRole('button', { name, exact: true }).first().click()
  const choose = (text) => p.locator('.creator nav button').filter({ hasText: text }).click()
  const look = p.locator('.look-picker button[aria-pressed=true]')
  const panel = p.locator('.inspector')
  const field = (name) => panel.getByLabel(name, { exact: true })
  const set = async (name, value) => {
    const f = field(name)
    await f.fill(String(value))
    await f.blur()
  }
  const view = p.locator('.creator form > .cover')
  await click('Novo projeto')
  await choose('Mirante do Sol')
  const title = p.getByLabel('Nome do projeto', { exact: true })
  await title.fill('Experimento no mirante')
  const previews = new Set()
  for (const name of ['Original', 'Âmbar', 'Luar', 'Noir']) {
    await click(name)
    assert.equal(await look.innerText(), name)
    await view.locator('img').evaluate((im) => im.decode())
    previews.add(
      createHash('sha256')
        .update(await view.screenshot())
        .digest('hex'),
    )
  }
  assert.equal(previews.size, 4)
  await choose('Jardim das Marés')
  assert.equal(await look.innerText(), 'Noir')
  await choose('Cena 3D')
  assert.equal(await p.locator('.look-picker').count(), 0)
  await choose('Mirante do Sol')
  assert.equal(await look.innerText(), 'Original')
  await click('Luar')
  assert.equal(await title.inputValue(), 'Experimento no mirante')
  for (const [width, height] of [
    [1366, 820],
    [1024, 680],
    [390, 844],
    [1440, 900],
  ]) {
    await p.setViewportSize({ width, height })
    await p.evaluate(async () => {
      await document.fonts.ready
      await Promise.all(Array.from(document.images, (im) => im.decode()))
    })
    assert.ok(
      await p
        .locator('.creator,.creator form,.look-picker,.modal-body')
        .evaluateAll((nodes) => nodes.every((n) => n.scrollWidth <= n.clientWidth + 1)),
      'Largura ' + width,
    )
    if (width === 390 || width === 1440) await shot(p, 'estilos-hub-' + width)
  }
  await click('Criar projeto')
  await p.locator('.studio').waitFor()
  const volumes = field('Volume selecionado')
  const current = () => volumes.locator('option:checked').textContent()
  assert.match(await current(), /Estilo • Luar/)
  await panel.getByText('Bloom', { exact: true }).click()
  assert.equal(await field('Cor do brilho').inputValue(), '#8becff')
  await field('Predefinição do volume').selectOption('noir')
  assert.match(await current(), /Estilo • Noir/)
  await panel.getByText('Óptica e película', { exact: true }).click()
  assert.equal(+(await field('Eixo Y').inputValue()), 0.56)
  assert.equal(+(await field('Resposta').inputValue()), 0.85)
  await set('Centro óptico X', 0.32)
  const toggle = field('Substituir Centro óptico X')
  assert.ok(await toggle.isChecked())
  await toggle.uncheck()
  assert.equal(await toggle.isChecked(), false)
  await set('Escala da lente', 1.37)
  await set('Peso do volume', 0.62)
  await shot(p, 'estilos-inspetor')
  await click('Adicionar volume global')
  assert.match(await current(), /Volume [0-9]/)
  await click('Remover volume')
  assert.match(await current(), /Estilo • Noir/)
  await p.keyboard.press('Control+z')
  assert.ok((await volumes.locator('option').count()) >= 2)
  await p.keyboard.press('Control+y')
  assert.match(await current(), /Estilo • Noir/)
  await p.keyboard.press('Control+s')
  await p.getByText('Projeto salvo', { exact: true }).waitFor()
  await click('Voltar ao Hub')
  await p.locator('.record>button').first().click()
  await p.locator('.studio').waitFor()
  assert.match(await current(), /Estilo • Noir/)
  assert.equal(+(await field('Peso do volume').inputValue()), 0.62)
  await panel.getByText('Óptica e película', { exact: true }).click()
  assert.equal(+(await field('Escala da lente').inputValue()), 1.37)
  assert.equal(+(await field('Centro óptico X').inputValue()), 0.32)
  assert.equal(await toggle.isChecked(), false)
  await field('Predefinição do volume').selectOption('cinema-amber')
  assert.match(await current(), /Cinema âmbar/)
  for (const [title, channel, expected] of [
    ['Lift (sombras)', 'Lift B', 1.04],
    ['Gamma (meios-tons)', 'Gamma W', 0.03],
    ['Gain (luzes)', 'Gain R', 1.1],
  ]) {
    await panel.getByText(title, { exact: true }).click()
    assert.equal(+(await field(channel).inputValue()), expected)
    assert.ok(await field('Substituir ' + channel).isChecked())
  }
  await field('Substituir Gamma G').uncheck()
  for (const channel of ['R', 'G', 'B', 'W'])
    assert.equal(await field('Substituir Gamma ' + channel).isChecked(), false)
  assert.ok(await field('Substituir Lift W').isChecked())
  assert.ok(await field('Substituir Gain W').isChecked())
  await field('Substituir Gamma W').check()
  await set('Gamma W', -0.26)
  await shot(p, 'estilos-cinema')
  await p.keyboard.press('Control+s')
  await p.getByText('Projeto salvo', { exact: true }).waitFor()
  await click('Voltar ao Hub')
  await p.locator('.record>button').first().click()
  await p.locator('.studio').waitFor()
  assert.match(await current(), /Cinema âmbar/)
  await panel.getByText('Gamma (meios-tons)', { exact: true }).click()
  assert.equal(+(await field('Gamma W').inputValue()), -0.26)
  assert.ok(await field('Substituir Gamma R').isChecked())
  ok()
  console.log(
    'Hub Web · quatro prévias, quatro larguras, troca de estilo, máscaras, peso, histórico e reabertura OK',
  )
} finally {
  await b.close()
}
