// SPDX-License-Identifier: MIT
import { browser, file, watch, shot } from './browser.mjs'
import assert from 'node:assert/strict'
const b = await browser()
try {
  const p = await b.newPage({ viewport: { width: 1366, height: 820 } })
  const ok = watch(p)
  await p.context().setOffline(true)
  await p.goto(file(process.argv[2] ?? 'dist/index.html'))
  const click = (name) => p.getByRole('button', { name, exact: true }).first().click()
  const pick = (text) => p.locator('.creator nav button').filter({ hasText: text }).click()
  const title = p.getByLabel('Nome do projeto', { exact: true })
  await click('Novo projeto')
  assert.equal(await p.locator('button.test-model').count(), 0)
  await title.fill('Minha aventura')
  const samples = [
    'Jardim das Marés',
    'Mirante do Sol',
    'As Duas Portas',
    'Órbita Zero',
    'Prisma',
    'Rota das Estrelas',
    'Ilhas de Âmbar',
    'Estação Boreal',
  ]
  for (const [i, text] of samples.entries()) {
    await pick(text)
    await p.keyboard.press('Control+' + ((i % 4) + 1))
    const style = await p.locator('.look-picker [aria-pressed=true]').innerText()
    assert.equal(style, ['Original', 'Âmbar', 'Luar', 'Noir'][i % 4])
    if (i === 0) await p.keyboard.press('F5')
    else await click('Testar modelo')
    const dlg = p.locator('dialog.play-template')
    await dlg.waitFor()
    const f = p.frameLocator('.play-template iframe')
    await f
      .locator(text === 'Órbita Zero' ? '.sn-ui button' : '.sn-hint')
      .waitFor({ state: 'visible', timeout: 18000 })
    await f.locator('.sn-loading').waitFor({ state: 'hidden', timeout: 18000 })
    const iframe = await dlg.locator('iframe').elementHandle()
    const child = await iframe.contentFrame()
    assert.ok(
      await child.evaluate(() => {
        try {
          localStorage.getItem('preview')
          return false
        } catch {
          return true
        }
      }),
    )
    await p.waitForFunction(() => document.querySelector('iframe') === document.activeElement)
    if (i < 2) {
      await shot(p, 'teste-modelo-' + i)
      await p.keyboard.press('p')
      await f.locator('.sn-result').waitFor({ state: 'visible' })
      assert.equal(await f.locator('.sn-result strong').textContent(), 'Jogo pausado')
    }
    const detached = p.waitForEvent('framedetached', { predicate: (frame) => frame === child, timeout: 6000 })
    await click('Voltar ao modelo')
    await detached
    assert.ok(child.isDetached())
    await title.waitFor()
    assert.equal(await title.inputValue(), 'Minha aventura')
    assert.equal(await p.locator('.look-picker [aria-pressed=true]').innerText(), style)
    assert.equal(p.frames().length, 1)
    console.log('Prévia OK', text, style)
  }
  await click('Cancelar')
  await p.locator('.welcome').waitFor()
  assert.equal(await p.locator('.record').count(), 0)
  ok()
} finally {
  await b.close()
}
