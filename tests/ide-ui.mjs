import { browser, file, watch, shot } from './browser.mjs'
import fs from 'node:fs'
import { unzipSync, zipSync, strFromU8, strToU8 } from 'fflate'
import assert from 'node:assert/strict'

const b = await browser()
try {
  const pg = await b.newPage({ viewport: { width: 1400, height: 860 }, acceptDownloads: true })
  const check = watch(pg)
  await pg.context().setOffline(true)
  const click = (name) => pg.getByRole('button', { name, exact: true }).first().click()
  const field = (name) => pg.getByLabel(name, { exact: true }).first()
  await pg.goto(file('dist/index.html'))
  await pg.getByRole('button', { name: 'Ver todos os modelos', exact: true }).click()
  await pg.locator('.card').filter({ hasText: 'Rota das Estrelas' }).click()
  await click('Criar projeto')
  await click('Viajante')
  await field('Altura').waitFor({ timeout: 50000 })
  await field('Altura').fill('-12')
  await field('Altura').blur()
  await click('LimiteDeQueda.cs')
  const download = pg.waitForEvent('download')
  await click('Exportar projeto C#')
  await (await download).saveAs('build/ide.zip')
  const original = unzipSync(fs.readFileSync('build/ide.zip'))
  assert.equal(strFromU8(original['Somnium.dll'].slice(0, 2)), 'MZ')
  const name = 'Scripts/LimiteDeQueda.cs'
  const before = strFromU8(original[name])
  const after = before.replace('Game.Restart();', 'Game.Win("Acabou!");')
  assert.notEqual(before, after)
  const edit = zipSync({
    'Scripts/': new Uint8Array(),
    [name]: strToU8(after),
    'Scripts/Brilho.cs': strToU8('using Somnium; public class Brilho : SomniumBehaviour {}'),
    'Scripts/Vazio.cs': strToU8('using Somnium; public class Vazio : SomniumBehaviour {}'),
  })
  const upload = async () => {
    const waiting = pg.waitForEvent('filechooser')
    await click('Atualizar scripts')
    await (
      await waiting
    ).setFiles({ name: 'Editado.zip', mimeType: 'application/zip', buffer: Buffer.from(edit) })
    await pg.getByRole('dialog', { name: 'Revisar scripts C#' }).waitFor()
  }
  const dump = async () => {
    const wait = pg.waitForEvent('download')
    await click('Exportar projeto C#')
    await (await wait).saveAs('build/ide-review.zip')
    return unzipSync(fs.readFileSync('build/ide-review.zip'))
  }
  await upload()
  await click('Cancelar')
  assert.equal(strFromU8((await dump())[name]), before)
  await upload()
  await field('Incluir Vazio.cs').uncheck()
  await shot(pg, 'ide')
  await click('Aplicar alterações')
  await pg.getByText('Compilado', { exact: true }).first().waitFor()
  await field('Altura').waitFor()
  assert.equal(Number(await field('Altura').inputValue()), -12)
  const result = await dump()
  assert.equal(strFromU8(result[name]), after)
  assert.ok('Scripts/Brilho.cs' in result && !('Scripts/Vazio.cs' in result))
  assert.ok('Scripts/SomDoSalto.cs' in result)
  await click('Cena')
  await pg.keyboard.press('Control+z')
  const restored = await dump()
  assert.equal(strFromU8(restored[name]), before)
  assert.ok(!('Scripts/Brilho.cs' in restored))
  assert.equal(Number(await field('Altura').inputValue()), -12)
  const one = pg.locator('.cs-editor input[accept=".cs"]')
  await one.setInputFiles({ name: 'LimiteDeQueda.cs', mimeType: 'text/plain', buffer: Buffer.from(after) })
  await click('Aplicar alterações')
  assert.equal(strFromU8((await dump())[name]), after)
  check()
  console.log('Exportação da IDE, comparação seletiva, cancelamento, desfazer e arquivo individual OK')
} finally {
  await b.close()
}
