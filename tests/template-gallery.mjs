// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { existsSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync, statSync } from 'node:fs'
import { join, dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { unzipSync } from 'fflate'
import { browser, file, watch } from './browser.mjs'

const { version } = JSON.parse(readFileSync('package.json'))
const name = 'Somnium-' + version + '-Exemplos'
let root = process.argv[2]
if (!root) {
  mkdirSync('build', { recursive: true })
  root = mkdtempSync('build/gallery-')
  const archive = unzipSync(readFileSync('release/' + name + '.zip'))
  for (const [key, bytes] of Object.entries(archive)) {
    assert.ok(key.startsWith(name + '/') && !key.includes('..') && !key.includes('\\') && !key.includes(':'))
    const out = join(root, key)
    mkdirSync(dirname(out), { recursive: true })
    writeFileSync(out, bytes, { flag: 'wx' })
  }
  root = join(root, name)
}
root = resolve(root)
const checkPath = (url) => {
  const path = fileURLToPath(url)
  assert.ok(path.startsWith(join(root, '/')) && existsSync(path) && statSync(path).size > 0, path)
  return path
}
const b = await browser()
try {
  const p = await b.newPage({ viewport: { width: 1440, height: 942 } })
  const check = watch(p)
  await p.context().setOffline(true)
  await p.goto(file(join(root, 'index.html')) + '#tides')
  const items = p.locator('#catalog button')
  const styles = p.locator('#styles button')
  assert.equal(await items.count(), 8)
  assert.equal(await styles.count(), 4)
  assert.equal(await p.locator('h1').textContent(), 'Jardim das Marés')
  // Evite rajadas de dezenas de downloads em menos de um segundo no Edge.
  // Cada clique continua precisando produzir um arquivo integral na primeira tentativa.
  let nextDownload = 0
  const downloadFile = async (id) => {
    const delay = nextDownload - Date.now()
    if (delay > 0) await new Promise((done) => setTimeout(done, delay))
    const [download] = await Promise.all([p.waitForEvent('download'), p.locator(id).click()])
    const data = readFileSync(await download.path())
    nextDownload = Date.now() + 165
    return { name: download.suggestedFilename(), data }
  }
  assert.equal(await p.locator('#studies article').count(), 10)
  assert.equal(await p.locator('#studies a[target]').count(), 11)
  assert.equal(await p.locator('#studies a[download]').count(), 17)
  const workshop = JSON.parse((await downloadFile('[data-study="pendulum"] a[download$=".somnium"]')).data)
  assert.equal(workshop.template, 'pendulum')
  const workshopZip = await downloadFile('[data-study="pendulum"] a[download$=".zip"]')
  const workshopScript = workshop.scripts.find((s) => s.name === 'Oficina.cs')
  assert.equal(Buffer.from(unzipSync(workshopZip.data)['Scripts/Oficina.cs']).toString(), workshopScript.code)
  const harbor = JSON.parse((await downloadFile('[data-study="cais"] a[download$=".somnium"]')).data)
  assert.equal(harbor.scenes[0].entities.filter((e) => e.light?.type === 'global2d').length, 2)
  const spot = harbor.scenes[0].entities.find((e) => e.light?.type === 'spot2d')
  assert.deepEqual(spot.light.spriteLayers, [1])
  assert.equal(spot.components[0].values.tecla, 3)
  assert.equal(spot.light.outerAngle2D, 68)
  const lamps = unzipSync((await downloadFile('[data-study="cais"] a[download$=".zip"]')).data)
  assert.equal(Buffer.from(lamps['Scripts/LuzesDoCais.cs']).toString(), harbor.scripts[0].code)
  const signals = JSON.parse((await downloadFile('#signals a[download$=".somnium"]')).data)
  assert.equal(signals.name, 'Eventos no Inspetor')
  const scripts = unzipSync((await downloadFile('#signals a[download$=".zip"]')).data)
  for (const script of signals.scripts) assert.equal(Buffer.from(scripts['Scripts/' + script.name]).toString(), script.code)
  const [lights] = await Promise.all([p.waitForEvent('popup'), p.locator('#signals a[target]').click()])
  const cleanLights = watch(lights)
  const buttons = lights.locator('.sn-ui')
  await buttons.getByRole('button', { name: /Âmbar.*acesa/ }).click({ timeout: 60000 })
  await buttons.getByRole('button', { name: /Âmbar.*apagada/ }).waitFor()
  await buttons.getByRole('button', { name: /Pulso/ }).click()
  await buttons.getByText(/Pulsos\s+1.*Na reserva\s+12/).waitFor({ timeout: 45000 })
  cleanLights()
  await lights.close()
  const rotors = JSON.parse((await downloadFile('[data-study="torque"] a[download$=".somnium"]')).data)
  assert.equal(rotors.template, 'torque')
  const sources = await downloadFile('[data-study="torque"] a[download$=".zip"]')
  const program = rotors.scripts.find((s) => s.name === 'Rotores.cs')
  assert.equal(Buffer.from(unzipSync(sources.data)['Scripts/Rotores.cs']).toString(), program.code)
  const farol = p.locator('[data-study="skybox"]')
  const solar = await downloadFile('[data-study="skybox"] a[download$=".somnium"]')
  assert.equal(solar.name, 'Farol da Enseada.somnium')
  const study = JSON.parse(solar.data)
  assert.equal(study.scenes[0].sky, 'skybox')
  assert.equal(study.assets.filter((a) => a.kind === 'model').length, 12)
  assert.equal(study.scenes[0].entities.find((e) => e.id === study.scenes[0].sun).light.type, 'sun')
  const zip = await downloadFile('[data-study="skybox"] a[download$=".zip"]')
  assert.equal(Buffer.from(unzipSync(zip.data)['Scripts/CicloSolar.cs']).toString(), study.scripts[0].code)
  for (const selector of await p.locator('#studies a[download]').evaluateAll((list) => list.map((a) => '#' + a.id))) {
    const { name, data } = await downloadFile(selector)
    assert.deepEqual(data, readFileSync(join(root, name.endsWith('.zip') ? 'IDE' : 'Projetos', name)))
  }
  const [game] = await Promise.all([p.waitForEvent('popup'), farol.locator('a[target]').click()])
  const cleanSky = watch(game)
  await game.locator('.sn-loading').waitFor({ state: 'hidden', timeout: 60000 })
  await game.locator('canvas').first().waitFor({ timeout: 60000 })
  await game.keyboard.press('4')
  cleanSky()
  await game.close()
  const images = new Set()
  let editors = 0
  for (let i = 0; i < 8; i++) {
    await items.nth(i).click()
    const title = await p.locator('h1').textContent()
    const links = await p.locator('a[href]').evaluateAll((list) => list.map((a) => a.href))
    const targets = links.filter((url) => !url.startsWith('blob:')).map(checkPath)
    const original = readFileSync(join(root, 'Projetos', title + '.somnium'))
    const project = JSON.parse(original)
    assert.equal(project.name, title)
    assert.equal(targets[0], join(root, 'Jogos', title + '.html'))
    assert.equal(await p.locator('#code').isVisible(), project.scripts.length > 0)
    if (project.scripts.length) {
      const zip = await downloadFile('#code')
      assert.equal(zip.name, title + '.zip')
      assert.deepEqual(zip.data, readFileSync(join(root, 'IDE', title + '.zip')))
      const archive = unzipSync(zip.data)
      const get = (path) => Buffer.from(archive[path]).toString()
      assert.equal(JSON.parse(get('Somnium.json')).project.id, project.id)
      for (const s of project.scripts) assert.equal(get('Scripts/' + s.name), s.code)
      editors++
    }
    for (let j = 0; j < 4; j++) {
      await styles.nth(j).click()
      assert.equal(await styles.nth(j).getAttribute('aria-pressed'), 'true')
      const src = await p.locator('#after').evaluate(async (img) => {
        await img.decode()
        return img.src
      })
      images.add(checkPath(src))
      const saved = await downloadFile('#project')
      const styleName = await styles.nth(j).textContent()
      assert.equal(saved.name, title + (j ? ' - ' + styleName : '') + '.somnium')
      if (!j) assert.deepEqual(saved.data, original)
      else {
        const copy = JSON.parse(saved.data)
        assert.equal(copy.id, project.id)
        for (const [i, scene] of copy.scenes.entries()) {
          const layer = scene.volumes.pop()
          assert.equal(layer.name, 'Estilo • ' + styleName)
          if (!project.scenes[i].volumes) delete scene.volumes
        }
        assert.deepEqual(copy, project)
      }
      assert.equal(await p.locator('#toggle').isDisabled(), j === 0)
      const playURL = new URL(await p.locator('#play').evaluate((a) => a.href))
      assert.equal(playURL.hash, ['', '#estilo=amber', '#estilo=moon', '#estilo=noir'][j])
      if (j === 1 + (i % 3)) {
        const [game] = await Promise.all([p.waitForEvent('popup'), p.locator('#play').click()])
        const clean = watch(game)
        await game.locator('.sn-loading').waitFor({ state: 'hidden', timeout: 60000 })
        await game.locator('canvas').first().waitFor({ timeout: 60000 })
        await game
          .locator(title === 'Órbita Zero' ? '.sn-ui button' : '.sn-hint')
          .first()
          .waitFor({ timeout: 60000 })
        assert.equal(await game.title(), title + ' · ' + styleName)
        clean()
        await game.close()
        await p.bringToFront()
      }
    }
  }
  assert.equal(images.size, 32)
  assert.equal(editors, 7)
  await items.nth(0).click()
  await styles.nth(2).click()
  await p.locator('#toggle').click()
  await p.keyboard.press('ArrowRight')
  assert.equal(await p.locator('#split').inputValue(), '51')
  assert.ok(await p.locator('#compare').isVisible())
  for (const width of [320, 390, 640, 768, 1024, 1280, 1440, 1920]) {
    await p.setViewportSize({ width, height: 920 })
    await p.evaluate(() => window.scrollTo(0, 0))
    const dimensions = await p.evaluate(async () => {
      await Promise.all([...document.images].map((img) => img.decode()))
      const frame = document.querySelector('#frame').getBoundingClientRect()
      const right = document.querySelector('#divide').getBoundingClientRect().left
      return [
        document.documentElement.scrollWidth,
        frame.width / frame.height,
        (right - frame.left) / frame.width,
      ]
    })
    assert.ok(
      dimensions[0] <= width &&
        Math.abs(dimensions[1] - 16 / 9) < 0.002 &&
        Math.abs(dimensions[2] - 0.51) < 0.001,
      JSON.stringify({ width, dimensions }),
    )
    if (width === 390 || width === 1440)
      await p.screenshot({ path: 'reports/galeria-' + width + '.png', fullPage: true })
  }
  await styles.first().click()
  assert.ok(await p.locator('#compare').isHidden())
  assert.ok(await p.locator('#project').isVisible())
  check()
  console.log('Galeria offline OK · 8 jogos, 32 prévias, 10 estudos, eventos, 15 projetos C# e 8 larguras')
  console.log(root)
} finally {
  await b.close()
}
