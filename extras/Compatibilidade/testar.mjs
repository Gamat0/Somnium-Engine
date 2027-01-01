// SPDX-License-Identifier: MIT
import { browser, file, watch } from '../../tests/browser.mjs'
import { readFileSync, mkdtempSync, mkdirSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import assert from 'node:assert/strict'
import { unzipSync } from 'fflate'
const version = JSON.parse(readFileSync('package.json')).version
mkdirSync('build', { recursive: true })
const folder = mkdtempSync('build/conversor-')
console.log('Provas em ' + folder)
const b = await browser()
try {
  const page = await b.newPage({ viewport: { width: 1366, height: 840 } })
  const check = watch(page)
  const external = []
  page.on('request', (request) => {
    if (/^https?:/.test(request.url())) external.push(request.url())
  })
  page.setDefaultTimeout(60000)
  await page.context().setOffline(true)
  const pageArg = process.argv.slice(2).find((a) => !a.startsWith('--'))
  await page.goto(file(pageArg ?? 'release/Somnium-' + version + '-Conversor.html'))
  const click = (id) => page.locator('#' + id).click()
  const state = async (expected) => {
    await page.waitForFunction(() => ['ok', 'error'].includes(document.querySelector('#state').dataset.state))
    assert.equal(
      await page.locator('#state').getAttribute('data-state'),
      expected,
      await page.locator('#messages').innerText(),
    )
  }
  const obtain = async (id) => {
    const next = page.waitForEvent('download')
    await click(id)
    return readFileSync(await (await next).path())
  }
  await click('demo')
  await state('ok')
  const source = page.locator('#source'),
    target = page.locator('#converted')
  assert.match(await source.inputValue(), /UnityEngine/)
  assert.match(await target.inputValue(), /worldPosition/)
  assert.match(await target.inputValue(), /UnityCircleCast/)
  assert.equal(await page.locator('#total').textContent(), '3')
  const convertedZip = await obtain('export')
  writeFileSync(join(folder, 'Scripts.zip'), convertedZip)
  const zip = unzipSync(convertedZip)
  const text = (bytes) => Buffer.from(bytes).toString('utf8')
  const info = JSON.parse(text(zip['Compatibilidade.json']))
  assert.equal(info.components.length, 3)
  assert.equal(info.ok, true)
  for (const item of ['Sonda', 'Perfis', 'Impacto']) {
    assert.match(text(zip['Scripts/' + item + '.cs']), /SomniumBehaviour/)
    assert.doesNotMatch(text(zip['Scripts/' + item + '.cs']), /using UnityEngine/)
  }
  const project = await obtain('ide')
  writeFileSync(join(folder, 'Projeto.zip'), project)
  const projectFiles = unzipSync(project)
  assert.equal(text(projectFiles['Scripts/Sonda.cs']), await source.inputValue())
  assert.match(text(projectFiles['Projeto.csproj']), /Somnium\.Compiler\.dll/)
  assert.equal(JSON.parse(text(projectFiles['Somnium.json'])).engine, version)
  assert.match(text(projectFiles['LICENCA-Somnium.txt']), /MIT License/)
  for (const lib of ['Somnium.dll', 'Somnium.Compiler.dll'])
    assert.equal(text(projectFiles[lib].subarray(0, 2)), 'MZ')
  for (const [width, height] of [
    [1366, 840],
    [901, 770],
    [390, 820],
    [320, 815],
  ]) {
    await page.setViewportSize({ width, height })
    assert.equal(
      await page.evaluate(() => document.documentElement.scrollWidth - innerWidth),
      0,
      'Largura ' + width,
    )
    if (width === 1366 || width === 390)
      await page.screenshot({ path: join(folder, 'conversor-' + width + '.png') })
  }
  console.log('Três exemplos compilados, ZIP válido e quatro larguras.')
  await page.setViewportSize({ width: 1280, height: 800 })
  await click('new')
  await page.locator('#name').fill('Veiculo.cs')
  await source.fill(
    'using UnityEngine;\npublic class Veiculo : MonoBehaviour {\n    void Start() { GetComponent<WheelCollider>(); }\n}',
  )
  await page.keyboard.press('Control+Enter')
  await state('error')
  assert.ok(await page.locator('#export').isDisabled())
  assert.ok(await page.locator('#ide').isDisabled())
  const error = JSON.parse(await obtain('report'))
  assert.equal(error.ok, false)
  assert.ok(error.diagnostics.some((d) => d.file === 'Veiculo.cs' && d.line === 3 && d.code === 'CS0246'))
  await page.locator('#messages button.error').first().click()
  assert.equal(
    await target.evaluate((el) => el.value.slice(el.selectionStart, el.selectionEnd)),
    'WheelCollider',
  )
  await page.screenshot({ path: join(folder, 'diagnostico.png') })
  await source.fill((await source.inputValue()).replace('WheelCollider', 'CapsuleCollider'))
  await click('compile')
  await click('cancel')
  await page.getByText('Análise cancelada', { exact: true }).waitFor()
  assert.ok(await page.locator('#export').isDisabled())
  assert.ok(await page.locator('#ide').isDisabled())
  await click('compile')
  await state('ok')
  console.log('Tipo ausente, diagnóstico, localização, cancelamento e correção confirmados.')
  const files = page.locator('#files')
  const sample = {
    name: 'Ferramenta.cs',
    mimeType: 'text/plain',
    buffer: Buffer.from(
      'using UnityEngine;\npublic class Ferramenta : MonoBehaviour { public Veiculo carro; }\n',
    ),
  }
  await files.setInputFiles([sample, { ...sample, name: 'ferramenta.cs' }])
  await page.getByText(/já contém/).waitFor()
  assert.equal(await page.locator('#total').textContent(), '4')
  await files.setInputFiles(sample)
  await page.getByText('1 arquivo adicionado', { exact: true }).waitFor()
  assert.equal(await page.locator('#total').textContent(), '5')
  await click('compile')
  await state('ok')
  assert.equal(JSON.parse(await obtain('report')).components.length, 5)
  await page.locator('#name').fill('..exemplo.cs')
  await click('compile')
  await page.getByText(/Nome inválido/).waitFor()
  assert.ok(await page.locator('#export').isDisabled())
  for (const button of ['help', 'credits']) {
    await click(button)
    assert.ok(await page.locator('dialog').isVisible())
    await page.keyboard.press('Escape')
  }
  await page.reload()
  await click('new')
  assert.equal(await page.locator('#total').textContent(), '1')
  assert.equal(await page.locator('#name').inputValue(), 'Script1.cs')
  await source.fill('using UnityEngine; public class Script1 : MonoBehaviour { public float energia = 3f; }')
  await click('compile')
  await state('ok')
  const solo = unzipSync(await obtain('export'))
  assert.deepEqual(Object.keys(solo).sort(), ['Compatibilidade.json', 'Scripts/Script1.cs'])
  assert.equal(JSON.parse(text(solo['Compatibilidade.json'])).components[0].fields[0].name, 'energia')
  await source.fill(text(solo['Scripts/Script1.cs']))
  assert.ok(await page.locator('#ide').isDisabled())
  await click('compile')
  await state('ok')
  const standard = await obtain('ide')
  const regular = unzipSync(standard)
  assert.ok(!regular['Somnium.Compiler.dll'])
  assert.equal(text(regular['Scripts/Script1.cs']), await source.inputValue())
  assert.match(text(regular['Projeto.csproj']), /Compile Include=/)
  writeFileSync(join(folder, 'Nativo.zip'), standard)
  assert.deepEqual(external, [])
  check()
  console.log('Arquivos relacionados, colisões de nomes, validação e execução offline OK.')
} finally {
  await b.close()
}
if (process.argv.includes('--sdk')) {
  const { validateProjects } = await import('./validar-ide.mjs')
  await validateProjects(folder)
}
