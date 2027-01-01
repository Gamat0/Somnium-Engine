// SPDX-License-Identifier: MIT
// O Player executa o assembly C# exportado em um Worker, sem carregar Roslyn.
import assert from 'node:assert/strict'
import { readFileSync, mkdirSync, existsSync } from 'node:fs'
import { resolve } from 'node:path'
import { spawn } from 'node:child_process'
import { once } from 'node:events'
import { createInterface } from 'node:readline'
import { browser, file, watch } from './browser.mjs'

const sample = 'build/studies/cursor'
const project = JSON.parse(readFileSync(sample + '.somnium', 'utf8'))

async function windows(folder) {
  const runtime = resolve(folder ?? 'build/d3d12', 'Runtime')
  const data = folder ? JSON.parse(readFileSync(resolve(folder, 'Jogo.json'), 'utf8')) : null
  if (data) {
    assert.ok(data.scripts.assembly && data.project.scripts.every((s) => !s.code))
    assert.equal(existsSync(resolve(runtime, 'compiler.bin')), false)
  }
  const child = spawn(
    folder ? resolve(runtime, 'node.exe') : process.execPath,
    ['--permission', '--allow-fs-read=.', '--allow-addons', 'simulation.mjs'],
    {
      cwd: runtime,
      windowsHide: true,
      timeout: 90000,
      stdio: ['pipe', 'pipe', 'inherit'],
    },
  )
  const done = once(child, 'close')
  const lines = createInterface({ input: child.stdout, crlfDelay: Infinity })[Symbol.asyncIterator]()
  async function send(data) {
    child.stdin.write(JSON.stringify(data) + '\n')
    const line = await lines.next()
    if (line.done) throw Error('A simulação Windows foi encerrada.')
    const reply = JSON.parse(line.value)
    if (reply.error) throw Error(reply.error)
    const errors = reply.events?.filter((event) => event.error)
    assert.ok(!errors?.length, JSON.stringify(errors))
    return reply
  }
  const tick = (key, cursorLock, clicks = []) =>
    send({
      op: 'tick',
      steps: 1,
      held: [],
      taps: key ? [key] : [],
      clicks,
      cursorLock,
      pointer: [0, 0],
      pad: [0, 0],
      rightStick: [0, 0],
      look: [0, 0],
      language: 'pt-BR',
    })
  try {
    const start = await send({
      op: 'start',
      project: data?.project ?? { ...project, fpsMouse: true },
      scripts: data?.scripts,
      scene: data?.project.start ?? project.start,
      language: 'pt-BR',
    })
    assert.equal(start.state.kernel, 'C++ x64')
    const first = await tick()
    assert.equal((first.cursor ?? start.cursor)?.mode, 0, 'C# livre tem precedência sobre Mouse FPS')
    const locked = (await tick('Digit3', 0)).cursor
    assert.deepEqual(locked, { mode: 1, visible: true, shape: null })
    assert.ok(!(await tick(null, 1)).cursor, 'Estado estável não envia imagens a cada frame')
    const released = await tick(null, 0)
    assert.ok(
      released.hud.some((item) => item.text.includes('Livre')),
      'Esc chega ao getter do C#',
    )
    const confined = await tick('Digit2', 0)
    assert.equal(confined.cursor.mode, 2)
    const invisible = await tick('KeyV', 2)
    assert.equal(invisible.cursor.visible, false)
    const auto = (await tick('Digit4', 2)).cursor
    assert.equal(auto.visible, true)
    assert.equal(auto.mode, 2)
    const { width, height, hotX, hotY, rgba, software } = auto.shape
    assert.deepEqual([width, height, hotX, hotY, software], [25, 25, 12, 12, false])
    const pixels = Buffer.from(rgba, 'base64')
    assert.equal(pixels.length, width * height * 4)
    assert.equal(pixels[3], 0)
    assert.equal(pixels[4 * (12 * 25 + 12) + 3], 255)
    const button = (data?.project ?? project).scenes[0].entities.find((e) => e.name === 'Software')
    assert.equal((await tick(null, 2, [button.id])).cursor.shape.software, true)
    assert.equal((await tick('Digit0', 2)).cursor.shape, null)
    await tick('Digit5', 2)
    const reset = await send({ op: 'restart' })
    const after = await tick()
    assert.equal((after.cursor ?? reset.cursor)?.shape ?? null, null)
    await send({ op: 'stop' })
    console.log('C++ x64 e C# · precedência sobre FPS, leitura real, modos, imagem, botão e reinício OK')
  } finally {
    child.stdin.end()
    child.kill()
    await done
  }
}

async function web() {
  const app = await browser()
  try {
    const page = await app.newPage({ viewport: { width: 1280, height: 720 } })
    const verify = watch(page)
    const key = (code) => page.keyboard.press(code)
    const state = (value) => page.getByText(value, { exact: true }).waitFor({ timeout: 12000 })
    const frame = page.locator('.sn-frame')
    const lock = (active) =>
      page.waitForFunction((flag) => !!document.pointerLockElement === flag, active, { timeout: 7000 })
    const cursor = (text) =>
      page.waitForFunction(
        (value) => document.querySelector('.sn-frame')?.style.getPropertyValue('--sn-cursor').includes(value),
        text,
        { timeout: 8000 },
      )
    await page.context().setOffline(true)
    await page.goto(file(sample + '.html'))
    await state('Livre   /   visível')
    await page.getByRole('button', { name: /Mira automática/ }).click()
    await cursor('12 12')
    await key('v')
    await cursor('none')
    await state('Livre   /   oculto')
    await key('v')
    await cursor('12 12')
    await key('5')
    await page.mouse.move(856, 492)
    const arrow = page.locator('.game-pointer.custom')
    await arrow.waitFor({ state: 'visible' })
    const position = await arrow.boundingBox()
    assert.ok(Math.abs(position.x - 844) < 1 && Math.abs(position.y - 480) < 1, 'Hotspot de 12 px')
    await page.mouse.click(856, 492)
    await page.getByText(/Acertos\s+1/).waitFor()
    if (process.argv.includes('--shot')) {
      mkdirSync('reports/cursor', { recursive: true })
      await page.mouse.move(1000, 484)
      await page.screenshot({ path: 'reports/cursor/controle.png' })
    }
    await key('2')
    await lock(true)
    await state('Confinado   /   visível')
    await key('3')
    await state('Travado   /   oculto')
    await arrow.waitFor({ state: 'hidden' })
    await key('Escape')
    await lock(false)
    await state('Livre   /   visível')
    await page.locator('.sn-frame canvas').click({ position: { x: 45, y: 260 } })
    await lock(true)
    await state('Travado   /   oculto')
    await key('1')
    await lock(false)
    await state('Livre   /   visível')
    await key('0')
    await page.waitForFunction(() => !document.querySelector('.game-pointer')?.classList.contains('custom'))
    assert.equal(await frame.evaluate((el) => el.style.getPropertyValue('--sn-cursor')), '')
    verify()
    console.log(
      'Player Web offline · C# real, visibilidade, imagens, clique, movimento, Esc e restauração OK',
    )
  } finally {
    await app.close()
  }
}

async function editor() {
  const app = await browser()
  try {
    const page = await app.newPage({ viewport: { width: 1440, height: 900 } })
    const verify = watch(page)
    await page.context().setOffline(true)
    await page.goto(file('dist/index.html'))
    await page.locator('.hub input[type=file]').setInputFiles({
      name: 'Cursores.somnium',
      mimeType: 'application/json',
      buffer: Buffer.from(JSON.stringify({ ...project, fpsMouse: true })),
    })
    await page.getByRole('button', { name: 'Jogar (F5)', exact: true }).click()
    const preview = page.locator('.sn-game')
    await preview.getByText(/Livre\s+\/\s+visível/).waitFor()
    assert.equal(await page.evaluate(() => !!document.pointerLockElement), false)
    await page.keyboard.press('3')
    await preview.getByText(/Travado\s+\/\s+oculto/).waitFor()
    await page.waitForFunction(() => !!document.pointerLockElement)
    await page.keyboard.press('Control+Shift+p')
    await preview.locator('.sn-covered').waitFor()
    await page.waitForFunction(() => !document.pointerLockElement)
    await page.keyboard.press('Control+Shift+p')
    await page.waitForFunction(() => !!document.pointerLockElement)
    await page.keyboard.press('F5')
    await preview.waitFor({ state: 'detached' })
    await page.waitForFunction(() => !document.pointerLockElement)
    assert.equal(await page.locator('.game-pointer').count(), 0)
    verify()
    console.log('Editor Web · abrir .somnium, compilar, substituir FPS, pausar, continuar e parar OK')
  } finally {
    await app.close()
  }
}

if (process.argv.includes('--x64')) await windows()
if (process.argv.includes('--player')) await windows(process.argv[process.argv.indexOf('--player') + 1])
await web()
await editor()
