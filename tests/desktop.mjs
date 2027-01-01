import { chromium } from 'playwright-core'
import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import net from 'node:net'
import { spawn } from 'node:child_process'
import { setTimeout as delay } from 'node:timers/promises'
import { watch, shot } from './browser.mjs'
import { checkPlanes } from './scene-planes.mjs'
import { unzipSync, strFromU8 } from 'fflate'
const test = path.resolve('build/desktop-' + Date.now())
const root = path.resolve(process.argv[2] || 'dist')
fs.mkdirSync(test, { recursive: true })
async function launch(exe, fn) {
  const server = net.createServer()
  await new Promise((ok) => server.listen(0, '127.0.0.1', ok))
  const port = server.address().port
  await new Promise((ok) => server.close(ok))
  const endpoint = 'http://127.0.0.1:' + port
  const child = spawn(exe, [], {
    windowsHide: true,
    env: {
      ...process.env,
      SOMNIUM_TEST_ROOT: test,
      WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:
        '--remote-debugging-port=' +
        port +
        ' --disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows',
    },
  })
  let browser
  try {
    for (let i = 0; i < 80; i++) {
      if (child.exitCode !== null) throw Error('Saiu com ' + child.exitCode)
      try {
        const info = await (await fetch(endpoint + '/json/list')).json()
        if (info.some((e) => e.type === 'page')) break
      } catch {}
      await delay(200)
    }
    browser = await chromium.connectOverCDP(endpoint, { timeout: 10000 })
    const ctx = browser.contexts()[0]
    const pg = ctx.pages()[0] ?? (await ctx.waitForEvent('page'))
    const check = watch(pg)
    await pg.waitForTimeout(700)
    console.log(
      'Janela',
      pg.url().slice(0, 200),
      await pg.title(),
      (await pg.locator('body').innerText()).slice(0, 180),
    )
    try {
      await fn(pg)
      check()
    } catch (error) {
      console.error('Último estado:', (await pg.locator('body').innerText()).slice(-1000))
      await shot(pg, 'desktop-error')
      throw error
    }
  } finally {
    await browser?.close().catch(() => {})
    if (child.exitCode === null) child.kill()
    await delay(650)
  }
}
console.log('Raiz de teste', test)
const hub = path.join(root, 'Somnium.exe')
let game
await launch(hub, async (pg) => {
  await pg.locator('.welcome').waitFor()
  await pg.evaluate(() => document.fonts.ready)
  await shot(pg, 'windows-hub')
  await pg.getByRole('button', { name: 'Ver todos os modelos', exact: true }).click()
  await pg.locator('.card').filter({ hasText: 'Rota das Estrelas' }).click()
  await pg.getByRole('button', { name: 'Criar projeto' }).click()
  await pg.locator('.studio').waitFor()
  const projects = path.join(test, 'Projetos')
  const saved = () =>
    fs.readFileSync(
      path.join(
        projects,
        fs.readdirSync(projects).find((f) => f.endsWith('.somnium')),
      ),
      'utf8',
    )
  const original = saved()
  const scripts = JSON.parse(original).scripts
  assert.ok(scripts.some((f) => f.name === 'LimiteDeQueda.cs'))
  const select = pg.getByRole('button', { name: 'Viajante', exact: true })
  await select.click()
  await pg.waitForTimeout(350)
  await pg.getByText('LimiteDeQueda (C#)', { exact: true }).waitFor()
  await pg.locator('.cs-property').filter({ hasText: 'Altura' }).first().waitFor({ timeout: 60000 })
  await shot(pg, 'windows-editor')
  await pg.keyboard.press('Control+k')
  const finder = pg.getByRole('combobox', { name: 'Buscar em tudo' })
  await finder.fill('t:script')
  await pg.locator('.finder-items').getByText('LimiteDeQueda.cs', { exact: true }).first().waitFor()
  await pg.keyboard.press('Escape')
  const switchLayout = async (name) => {
    await pg.getByTitle('Layout do editor').click()
    await pg.getByRole('menuitem', { name, exact: true }).click()
  }
  await switchLayout('Cena e jogo')
  await pg.locator('.world-view canvas').nth(1).waitFor()
  await pg.waitForTimeout(160)
  await shot(pg, 'windows-cena-e-jogo')
  await switchLayout('Padrão')
  await pg.locator('.world-view canvas').nth(1).waitFor({ state: 'detached' })
  assert.equal(saved(), original)
  console.log('Busca e layouts no WebView2 verificados com o projeto preservado.')
  await pg.getByRole('button', { name: 'LimiteDeQueda.cs', exact: true }).first().click()
  await pg.getByLabel('Código C#', { exact: true }).waitFor()
  await pg.getByTitle('Exportar arquivo .cs').click()
  await pg.getByText(/Script salvo em/).waitFor()
  const exported = fs
    .readdirSync(path.join(test, 'Exportados'), { recursive: true })
    .find((f) => f.endsWith('.cs'))
  assert.ok(exported?.endsWith('LimiteDeQueda.cs'))
  assert.equal(
    fs.readFileSync(path.join(test, 'Exportados', exported), 'utf8'),
    scripts.find((f) => f.name === 'LimiteDeQueda.cs').code,
  )
  await pg.getByTitle('Exportar projeto C#').click()
  await pg
    .getByText(/Projeto C# exportado em/)
    .first()
    .waitFor()
  const pkg = fs
    .readdirSync(path.join(test, 'Exportados'), { recursive: true })
    .find((f) => f.endsWith('.zip'))
  const workspace = unzipSync(fs.readFileSync(path.join(test, 'Exportados', pkg)))
  assert.equal(strFromU8(workspace['Somnium.dll'].slice(0, 2)), 'MZ')
  for (const f of scripts) assert.equal(strFromU8(workspace['Scripts/' + f.name]), f.code)
  console.log('ZIP com código C# e projeto para IDE verificado no Windows.')
  await pg.keyboard.press('F5')
  await pg.locator('.sn-hint').waitFor()
  await pg.locator('.sn-loading').waitFor({ state: 'hidden' })
  if (await pg.evaluate(() => !!document.pointerLockElement)) await pg.keyboard.press('Escape')
  await pg.getByRole('button', { name: 'Parar (F5)', exact: true }).click()
  console.log('O C# do Viajante compilou, foi executado e o arquivo .cs exportado é idêntico ao original.')
  await pg.getByLabel('Nome do objeto').fill('Viajante Ação')
  await pg.getByTitle('Salvar (Ctrl + S)').click()
  await pg.getByText('Projeto salvo', { exact: true }).waitFor()
  assert.ok(saved().includes('Viajante Ação'))
  const backups = path.join(test, 'Backups')
  assert.equal(fs.readFileSync(path.join(backups, fs.readdirSync(backups)[0]), 'utf8'), original)
  console.log('Projeto e cópia de segurança verificados.')
  await pg.getByRole('button', { name: 'Exportar', exact: true }).click()
  await pg.getByRole('button', { name: 'Exportar jogo' }).click()
  await pg.getByText('Arquivos gravados').waitFor()
  const dest = await pg.locator('.result .path').innerText()
  game = path.join(dest, 'Jogar.exe')
  assert.ok(fs.statSync(game).size > 0)
  const html = fs.readFileSync(path.join(dest, 'index.html'), 'utf8')
  assert.ok(
    html.includes('id="somnium-runtime"') &&
      !html.includes('id="somnium-compiler"') &&
      !html.includes('public class LimiteDeQueda'),
  )
  await pg.getByRole('button', { name: 'Concluir' }).click()
  await pg.getByTitle('Voltar ao Hub').click()
  await pg.locator('.record').waitFor()
  console.log('Build', dest)
})
await launch(game, async (pg) => {
  await pg.locator('canvas').waitFor()
  assert.equal(await pg.title(), 'Rota das Estrelas')
  await pg.locator('.sn-hint').waitFor()
  await pg.locator('.sn-loading').waitFor({ state: 'hidden' })
  await pg.keyboard.press('p')
  await pg.getByText('Jogo pausado', { exact: true }).waitFor()
  await pg.getByRole('button', { name: 'Continuar' }).click()
  await pg.locator('.sn-result').waitFor({ state: 'hidden' })
  await shot(pg, 'windows-player')
  console.log('Jogo Windows com C# carregado e controles de pausa verificados.')
})
await launch(hub, async (pg) => {
  await pg.locator('.record>button').first().click()
  await pg.getByText('Viajante Ação', { exact: true }).waitFor()
  console.log('Reabertura após sair verificada.')
  const dir = path.join(test, 'Projetos')
  const project = path.join(
    dir,
    fs.readdirSync(dir).find((f) => f.endsWith('.somnium')),
  )
  const external = JSON.parse(fs.readFileSync(project, 'utf8'))
  external.name = 'Alterado no disco'
  fs.writeFileSync(project, JSON.stringify(external))
  const newTime = new Date(Date.now() + 2500)
  fs.utimesSync(project, newTime, newTime)
  await pg.getByRole('button', { name: 'Viajante Ação', exact: true }).click()
  await pg.getByLabel('Nome do objeto').fill('Mudança concorrente')
  await pg.getByTitle('Salvar (Ctrl + S)').click()
  await pg.locator('.toast.error').waitFor()
  assert.match(await pg.locator('.toast').innerText(), /fora do editor/)
  assert.deepEqual(JSON.parse(fs.readFileSync(project, 'utf8')), external)
  await pg.getByTitle('Voltar ao Hub').click()
  await pg.getByRole('button', { name: 'Descartar' }).click()
  const oldDir = path.join(test, 'Backups')
  await pg.locator('.hub input[type=file]').setInputFiles(path.join(oldDir, fs.readdirSync(oldDir)[0]))
  await pg.getByRole('button', { name: 'Viajante', exact: true }).waitFor()
  assert.equal(fs.readdirSync(dir).filter((k) => k.endsWith('.somnium')).length, 2)
  console.log('Conflito preservado e versão anterior recuperada como cópia.')
})
await launch(hub, async (pg) => {
  const click = (name) => pg.getByRole('button', { name, exact: true }).click()
  const menu = (name) => pg.getByRole('menuitem', { name, exact: true })
  await click('Novo projeto')
  await pg.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await pg.getByLabel('Nome do projeto', { exact: true }).fill('Vista independente')
  await click('Criar projeto')
  await click('Objeto')
  await menu('Formas 3D').hover()
  await menu('Cubo').click()
  await pg.keyboard.press('Control+s')
  await pg.waitForFunction(() => document.querySelector('.statusbar')?.textContent.includes('Salvo'))
  const dir = path.join(test, 'Projetos')
  const name = fs
    .readdirSync(dir)
    .find(
      (f) =>
        f.endsWith('.somnium') &&
        JSON.parse(fs.readFileSync(path.join(dir, f), 'utf8')).name === 'Vista independente',
    )
  assert.ok(name)
  const read = () => JSON.parse(fs.readFileSync(path.join(dir, name), 'utf8')).scenes
  const original = read()
  await pg.keyboard.press('f')
  const canvas = pg.locator('.world-view canvas')
  const { x, y, width, height } = await canvas.boundingBox()
  const image = () => canvas.evaluate((el) => el.toDataURL())
  const initial = await image()
  await pg.mouse.move(x + width * 0.45, y + height * 0.55)
  await pg.mouse.down({ button: 'right' })
  await pg.mouse.move(x + width * 0.51, y + height * 0.54, { steps: 3 })
  await pg.mouse.wheel(0, -100)
  await pg.keyboard.down('Shift')
  await pg.locator('.flight-readout b').filter({ hasText: '18,75 u/s' }).waitFor()
  await pg.keyboard.down('e')
  await pg.waitForTimeout(100)
  await pg.keyboard.up('e')
  await pg.keyboard.up('Shift')
  await pg.mouse.up({ button: 'right' })
  await pg.locator('.flight-readout').waitFor({ state: 'detached' })
  assert.ok(initial !== (await image()), 'A vista precisa se mover no WebView2')
  await pg.keyboard.press('f')
  await click('Vista direita')
  await pg.locator('.view-kind').filter({ hasText: 'Direita' }).waitFor()
  await click('Alternar projeção da vista')
  await pg.keyboard.press('Control+s')
  await pg.waitForFunction(() => document.querySelector('.statusbar')?.textContent.includes('Salvo'))
  assert.deepEqual(read(), original)
  console.log('Câmera de edição verificada no WebView2 com arquivo de projeto intacto.')
  await checkPlanes(pg)
})
