// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { browser, file, shot, watch } from './browser.mjs'

const app = await browser()
try {
  const page = await app.newPage({ viewport: { width: 1500, height: 875 } })
  const check = watch(page)
  const click = (name) => page.getByRole('button', { name, exact: true }).click()
  const panel = page.locator('.inspector')
  const field = (name) => panel.getByLabel(name, { exact: true })
  const scene = () => page.locator('.scene-row [title="Principal"]').click()
  const number = async (name, n) => {
    await field(name).fill(String(n))
    await field(name).blur()
  }
  const vector = (name) =>
    Promise.all(['X', 'Y', 'Z'].map(async (axis) => Number(await field(name + ' ' + axis).inputValue())))
  const preset = async (label, angles) => {
    await field('Posição solar').selectOption({ label })
    await field('Posição solar').blur()
    assert.deepEqual(await vector('Rotação'), angles)
  }
  // Mede o disco branco e as guias douradas no quadro que o editor apresentou.
  const frame = () =>
    page.locator('.world-view canvas').first().evaluate(async (source) => {
      await new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(done)))
      const copy = document.createElement('canvas')
      const w = (copy.width = source.width), h = (copy.height = source.height)
      const ctx = copy.getContext('2d')
      ctx.drawImage(source, 0, 0)
      const pixels = ctx.getImageData(0, 0, w, h).data
      let x = 0, y = 0, count = 0, rays = 0, light = 0
      for (let i = 0; i < pixels.length; i += 4) {
        const r = pixels[i], g = pixels[i + 1], b = pixels[i + 2]
        if (r > 245 && g > 184 && g < 220 && b > 72 && b < 136) rays++
        light += r + g + b
        if (Math.min(r, g, b) < 251) continue
        count++
        x += (i / 4) % w
        y += Math.floor(i / 4 / w)
      }
      return { count, x: x / w / (count || 1), y: y / h / (count || 1), rays, light }
    })
  await page.goto(file(process.argv[2] ?? 'dist/index.html'))
  await click('Novo projeto')
  await page.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await click('Criar projeto')
  await page.locator('.studio').waitFor()
  assert.equal(await field('Céu').inputValue(), 'skybox')
  assert.equal(await field('Sol').inputValue(), '')
  assert.equal(await field('Panorama').inputValue(), '')
  const initial = await frame()
  assert.ok(initial.count > 80 && initial.x > 0.4 && initial.x < 0.6)
  await shot(page, 'Skybox-Web-UI/Ambiente')
  await click('Selecionar luz · Sol')
  const position = await vector('Posição'), scale = await vector('Escala')
  assert.ok((await frame()).rays > initial.rays + 15, 'Guias visíveis na seleção')
  await click('Usar como sol do Skybox')
  await preset('Manhã', [-16, -158, 0])
  const sunrise = await frame()
  assert.ok(sunrise.count > 80 && sunrise.y < initial.y)
  await click('Jogo')
  const game = await frame()
  assert.ok(game.count > 80 && game.x < 0.4 && game.rays < 10, 'Jogo sem guias de edição')
  await click('Cena')
  await preset('Meio-dia', [-78, -180, 0])
  const noon = await frame()
  await preset('Entardecer', [-3, 159, 0])
  const sunset = await frame()
  assert.ok(sunset.count > 80 && sunset.x > sunrise.x + 0.2)
  await shot(page, 'Skybox-Web-UI/Entardecer')
  await preset('Noite', [24, 159, 0])
  const night = await frame()
  assert.ok(night.light < noon.light * 0.4 && night.count < 10)
  await page.keyboard.press('Control+z')
  assert.deepEqual(await vector('Rotação'), [-3, 159, 0])
  await page.keyboard.press('Control+y')
  assert.deepEqual(await vector('Rotação'), [24, 159, 0])
  assert.deepEqual(await vector('Posição'), position)
  assert.deepEqual(await vector('Escala'), scale)
  await number('Rotação X', -12)
  await number('Rotação Y', -160)
  assert.equal(await field('Posição solar').inputValue(), '-1')
  const custom = await frame()
  assert.ok(custom.count > 80 && custom.x < sunset.x - 0.2)
  await scene()
  const sunId = await field('Sol').inputValue()
  assert.ok(sunId)
  await field('Fundo').fill('#142638')
  assert.equal((await frame()).count, custom.count, 'A cor de fundo não desliga o Skybox')
  await field('Céu').selectOption('clear')
  assert.equal((await frame()).count, 0)
  assert.equal(await field('Sol').count(), 0)
  await field('Céu').selectOption('skybox')
  await number('Diâmetro (°)', 0)
  assert.equal((await frame()).count, 0)
  await number('Diâmetro (°)', 4)
  assert.ok((await frame()).count > custom.count)
  await number('Nuvens', 0.6)
  assert.equal(await field('Ajustar Nuvens').inputValue(), '0.6')
  const png = await page.evaluate(() => {
    const image = document.createElement('canvas')
    image.width = 128
    image.height = 64
    const context = image.getContext('2d')
    context.fillStyle = '#092556'
    context.fillRect(0, 0, 128, 64)
    context.fillStyle = '#a78254'
    context.fillRect(80, 0, 32, 64)
    return image.toDataURL().split(',')[1]
  })
  await page.locator('.files input[type=file]').setInputFiles({
    name: 'Horizonte.png', mimeType: 'image/png', buffer: Buffer.from(png, 'base64'),
  })
  await field('Panorama').selectOption({ index: 1 })
  const imageId = await field('Panorama').inputValue()
  assert.ok(imageId)
  assert.equal(await field('Nuvens').count(), 0)
  await number('Giro (°)', 90)
  await number('Exposição (EV)', -0.5)
  await page.keyboard.press('Control+s')
  await page.waitForFunction(() => document.querySelector('.statusbar')?.textContent.includes('Salvo'))
  await click('Voltar ao Hub')
  await page.locator('.record>button').first().click()
  assert.equal(await field('Céu').inputValue(), 'skybox')
  assert.equal(await field('Sol').inputValue(), sunId)
  assert.equal(await field('Panorama').inputValue(), imageId)
  assert.equal(Number(await field('Giro (°)').inputValue()), 90)
  assert.equal(Number(await field('Diâmetro (°)').inputValue()), 4)
  assert.equal(Number(await field('Exposição (EV)').inputValue()), -0.5)
  await field('Panorama').selectOption('')
  assert.equal(Number(await field('Nuvens').inputValue()), 0.6)
  await click('Selecionar luz · Sol')
  assert.deepEqual(await vector('Rotação'), [-12, -160, 0])
  await click('Sol do Skybox · Voltar ao automático')
  await scene()
  assert.equal(await field('Sol').inputValue(), '')
  assert.ok(await panel.evaluate((el) => el.scrollWidth <= el.clientWidth))
  check()
  console.log('Skybox no editor Web · céu, luz direcional, guias, quatro posições, histórico e persistência OK')
} finally {
  await app.close()
}
