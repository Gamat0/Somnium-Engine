// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import fs from 'node:fs'
import { checkPlanes } from './scene-planes.mjs'
import { Matrix4, Vector3 } from 'three'
import { browser, file, freeMouse, shot, watch, observeCameraMatrices } from './browser.mjs'

const b = await browser()
const pg = await b.newPage({ viewport: { width: 1520, height: 940 } })
const errors = watch(pg)
const button = (name) => pg.getByRole('button', { name, exact: true })
const click = (name) => button(name).click()
const menu = (name) => pg.getByRole('menuitem', { name, exact: true })
const key = (code) => pg.keyboard.press(code)
const scene = pg
  .locator('.world-view')
  .filter({ has: pg.locator('.scene-tools') })
  .locator('canvas')
const game = pg
  .locator('.world-view')
  .filter({ hasNot: pg.locator('.scene-tools') })
  .locator('canvas')
const flight = pg.locator('.flight-readout')
const nextFrame = () =>
  pg.evaluate(
    () => new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))),
  )
const save = async () => {
  await key('Control+s')
  await pg.waitForFunction(() => document.querySelector('.statusbar')?.textContent.includes('Salvo'))
}
const exported = async () => {
  await click('Exportar')
  await pg.getByText('Projeto editável', { exact: true }).click()
  const download = pg.waitForEvent('download')
  await click('Exportar projeto')
  const p = JSON.parse(fs.readFileSync(await (await download).path(), 'utf8'))
  await click('Concluir')
  return p.scenes
}
const image = (el) => el.evaluate((c) => c.toDataURL())
const frame = async (el = scene) => {
  await nextFrame()
  const data = await el.evaluate((c) => c.matrices)
  assert.ok(data?.viewMatrix && data?.projectionMatrix, 'Matrizes de câmera enviadas ao WebGL')
  const view = new Matrix4().fromArray(data.viewMatrix)
  const projection = new Matrix4().fromArray(data.projectionMatrix)
  const inverse = view.clone().invert()
  const position = new Vector3().setFromMatrixPosition(inverse)
  const back = new Vector3().setFromMatrixColumn(inverse, 2).normalize()
  const project = (p) => p.clone().applyMatrix4(view).applyMatrix4(projection)
  return { position, back, project, parallel: projection.elements[15] === 1 }
}
const near = (a, b, msg) => assert.ok(a.distanceTo(b) < 0.0001, msg + ' ' + a.toArray() + ' / ' + b.toArray())
const drag = async (button, dx, dy, alt = false) => {
  const r = await scene.boundingBox()
  const x = r.x + r.width * 0.47,
    y = r.y + r.height * 0.45
  await pg.mouse.move(x, y)
  if (alt) await pg.keyboard.down('Alt')
  await pg.mouse.down({ button })
  await pg.mouse.move(x + dx, y + dy, { steps: 4 })
  await pg.mouse.up({ button })
  if (alt) await pg.keyboard.up('Alt')
  return frame()
}
const prepare = async () => {
  // Observe as matrizes realmente usadas na renderização sem expor a câmera
  // ou adicionar acessos de teste à versão distribuída do editor.
  await observeCameraMatrices(pg)
  await pg.addInitScript(() => {
    const lock = HTMLCanvasElement.prototype.requestPointerLock
    window.cameraLockCalls = 0
    HTMLCanvasElement.prototype.requestPointerLock = function (...args) {
      window.cameraLockCalls++
      return lock.apply(this, args)
    }
    document.addEventListener(
      'pointerdown',
      (e) => {
        if (e.target instanceof HTMLCanvasElement) e.target.cameraPointer = e.pointerId
      },
      true,
    )
  })
  await freeMouse(pg)
  await pg.goto(file(process.argv[2] ?? 'dist/index.html'))
  await click('Novo projeto')
  await pg.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await click('Criar projeto')
  await scene.waitFor()
  await click('Objeto')
  await menu('Formas 3D').hover()
  await menu('Cubo').click()
  await save()
}
const pivot = new Vector3()
function centered(view) {
  const p = view.project(pivot)
  assert.ok(Math.hypot(p.x, p.y) < 0.0001 && Math.abs(p.z) < 1, 'O cubo deve ficar no centro da vista')
}
function framed(view) {
  centered(view)
  let extent = 0
  for (const x of [-0.5, 0.5])
    for (const y of [-0.5, 0.5])
      for (const z of [-0.5, 0.5]) {
        const p = view.project(new Vector3(x, y, z))
        extent = Math.max(extent, Math.abs(p.x), Math.abs(p.y))
      }
  assert.ok(Math.abs(extent - 0.8) < 0.001, 'F deve respeitar a margem de enquadramento (' + extent + ')')
}

const axis = async (name, axis, cone = false) => {
  if (cone) await click('Vista ' + name)
  else {
    await click('Escolher vista por eixo')
    await menu('Vista ' + name).click()
  }
  await pg.waitForFunction(([x, y, z]) => {
    const view = document.querySelector('.world-view:has(.scene-tools) canvas')?.matrices?.viewMatrix
    return view && Math.hypot(view[2] - x, view[6] - y, view[10] - z) < 0.00001
  }, axis)
  const state = await frame()
  near(state.back, new Vector3(...axis), name)
  centered(state)
}
const locks = () => pg.evaluate(() => window.cameraLockCalls)
const lockScene = async () => {
  const r = await scene.boundingBox()
  await pg.mouse.move(r.x + r.width * 0.91, r.y + r.height * 0.55)
  await pg.mouse.down({ button: 'right' })
  await flight.waitFor()
  await pg.waitForFunction(() => document.pointerLockElement?.dataset.motion === 'look')
}
const unlocked = async () => {
  await flight.waitFor({ state: 'hidden' })
  await pg.waitForFunction(() => !document.pointerLockElement)
  assert.ok(await scene.evaluate((c) => !c.dataset.motion && !c.hasPointerCapture(c.cameraPointer)))
}
async function testLock() {
  const before = await frame()
  await lockScene()
  await scene.evaluate((canvas) => {
    const pointerId = canvas.cameraPointer
    canvas.dispatchEvent(new PointerEvent('lostpointercapture', { pointerId }))
    // Quatro voltas, posição de tela fixa e fluxo de compatibilidade duplicado.
    for (let i = 0; i < 27; i++) {
      const event = { buttons: 2, clientX: 1200, clientY: 460, movementX: 240, movementY: 0 }
      canvas.dispatchEvent(new PointerEvent('pointermove', { pointerId, ...event }))
      canvas.dispatchEvent(new MouseEvent('mousemove', event))
    }
  })
  const after = await frame()
  near(after.position, before.position, 'Giro contínuo fixa a posição do olho')
  const expected = before.back.clone().applyAxisAngle(new Vector3(0, 1, 0), -27 * 240 * 0.004)
  near(after.back, expected, 'Movimento relativo sem repetição nem limite de tela')
  await pg.mouse.up({ button: 'right' })
  await unlocked()
  await lockScene()
  await pg.keyboard.down('d')
  await nextFrame()
  await pg.evaluate(() => document.exitPointerLock())
  await unlocked()
  const stopped = await frame()
  near(stopped.position, (await frame()).position, 'Perder Pointer Lock limpa as teclas')
  await pg.keyboard.up('d')
  await pg.mouse.up({ button: 'right' })
  await lockScene()
  await pg.evaluate(() => document.dispatchEvent(new Event('visibilitychange')))
  await unlocked()
  await pg.mouse.up({ button: 'right' })

  // API antiga sem Promise e navegador que só entrega MouseEvent sob bloqueio.
  await scene.evaluate((canvas) => {
    canvas.requestPointerLock = () => {
      HTMLCanvasElement.prototype.requestPointerLock.call(canvas)
    }
  })
  await lockScene()
  const legacy = await frame()
  await scene.evaluate((c) => c.dispatchEvent(new MouseEvent('mousemove', { buttons: 2, movementX: -80 })))
  const legacyExpected = legacy.back.clone().applyAxisAngle(new Vector3(0, 1, 0), 80 * 0.004)
  near((await frame()).back, legacyExpected, 'Movimento relativo na API antiga')
  await scene.evaluate((c) =>
    c.dispatchEvent(new PointerEvent('pointercancel', { pointerId: c.cameraPointer })),
  )
  await unlocked()
  await pg.mouse.up({ button: 'right' })

  for (const mode of ['denied', 'unsupported', 'legacy', 'throw']) {
    await scene.evaluate((canvas, mode) => {
      canvas.requestPointerLock =
        mode === 'unsupported'
          ? undefined
          : () => {
              if (mode === 'throw') throw new DOMException('Bloqueado', 'SecurityError')
              if (mode === 'denied') return Promise.reject(new DOMException('Bloqueado', 'NotAllowedError'))
              queueMicrotask(() => document.dispatchEvent(new Event('pointerlockerror')))
            }
    }, mode)
    const start = await frame()
    const dragOnly = await drag('right', 50, 0)
    near(dragOnly.position, start.position, 'Posição sem Pointer Lock')
    assert.ok(dragOnly.back.distanceTo(start.back) > 0.1, 'Arraste disponível em ' + mode)
    await unlocked()
  }

  await scene.evaluate((canvas) => {
    canvas.requestPointerLock = () =>
      new Promise((ok, fail) => {
        canvas.allowLate = () => {
          delete canvas.requestPointerLock
          return canvas.requestPointerLock().then(() => {
            ok()
            return document.pointerLockElement === canvas
          }, fail)
        }
      })
  })
  await pg.mouse.down({ button: 'right' })
  await flight.waitFor()
  await pg.mouse.up({ button: 'right' })
  await flight.waitFor({ state: 'hidden' })
  assert.equal(await scene.evaluate((canvas) => canvas.allowLate()), true, 'Permissão chegou após soltar')
  await unlocked()
  console.log('Pointer Lock, captura, recusa, navegador sem suporte e resposta tardia OK')
}

async function testEraseAndDispose() {
  await click('Restaurar vista')
  await click('2D')
  await click('Adicionar objeto (Ctrl + Shift + A)')
  await pg.getByRole('dialog').getByRole('button', { name: 'Mapa de blocos', exact: true }).click()
  await button('Pintar blocos (B)').waitFor()
  const tiles = async () => Object.keys((await exported())[0].entities.find((e) => e.tiles).tiles.data).length
  const r = await scene.boundingBox()
  const x = r.x + r.width / 2
  const y = r.y + r.height / 2
  const count = await locks()
  await pg.mouse.click(x, y)
  const filled = await tiles()
  assert.ok(filled > 0, 'Um bloco pintado')
  await pg.mouse.click(x, y, { button: 'right' })
  assert.equal(await tiles(), filled - 1, 'Botão direito da pintura apaga um bloco')
  assert.equal(await locks(), count, 'A pintura não solicita o bloqueio')
  await click('Mover (W)')
  await click('2D')
  assert.equal((await frame()).parallel, true, 'Sair do 2D recupera a vista ortográfica anterior')
  await pg.mouse.move(x, y)
  await pg.mouse.down({ button: 'right' })
  await pg.waitForFunction(() => document.pointerLockElement?.dataset.motion === 'orbit')
  assert.equal(await flight.count(), 0)
  await pg.mouse.up({ button: 'right' })
  await unlocked()
  await click('Escolher vista por eixo')
  await menu('Perspectiva').click()
  assert.equal((await frame()).parallel, false, 'O voo livre usa a vista em perspectiva')
  await save()
  await lockScene()
  await button('Voltar ao Hub').evaluate((b) => b.click())
  await scene.waitFor({ state: 'detached' })
  await pg.waitForFunction(() => !document.pointerLockElement)
  await pg.mouse.up({ button: 'right' })
  console.log('Pintura e saída do editor com voo ativo OK')
}

try {
  await prepare()
  const original = await exported()
  const cam = original[0].entities.find((e) => e.id === original[0].camera)
  assert.ok(cam?.camera)
  await lockScene()
  await button('Jogo').evaluate((b) => b.click())
  await game.waitFor()
  await pg.waitForFunction(() => !document.pointerLockElement)
  await pg.mouse.up({ button: 'right' })
  await click('Cena')
  await scene.waitFor()
  await pg.getByTitle('Layout do editor').click()
  await menu('Cena e jogo').click()
  await game.waitFor()
  await key('f')
  const start = await frame()
  framed(start)
  const preview = await image(game)
  assert.ok(preview.length > 1000)
  const initialGame = await frame(game)
  near(initialGame.position, new Vector3(...cam.position), 'A prévia usa a câmera da cena salva')

  await testLock()
  await click('Restaurar vista')
  await key('f')
  const look = await drag('right', 50, -23)
  near(look.position, start.position, 'O botão direito deve olhar no lugar')
  assert.ok(look.back.distanceTo(start.back) > 0.1)
  await key('f')
  const focused = await frame()
  framed(focused)
  near(focused.back, look.back, 'F deve preservar o ângulo')
  const orbit = await drag('left', -92, 38, true)
  centered(orbit)
  assert.ok(orbit.position.distanceTo(focused.position) > 0.2)
  assert.ok(Math.abs(orbit.position.length() - focused.position.length()) < 0.0001)
  const pan = await drag('middle', 48, -18)
  near(orbit.back, pan.back, 'Deslocamento paralelo ao plano da vista')
  const area = await scene.boundingBox()
  const panned = pan.project(pivot)
  assert.ok(Math.abs((panned.x * area.width) / 2 - 48) < 1 && Math.abs((panned.y * area.height) / 2 - 18) < 1)
  await key('f')
  const beforeZoom = await frame()
  await pg.mouse.move(area.x + area.width / 2, area.y + area.height / 2)
  await pg.mouse.wheel(0, -100)
  const zoomed = await frame()
  assert.ok(zoomed.position.length() < beforeZoom.position.length())
  await pg.mouse.wheel(0, 100)
  near((await frame()).position, beforeZoom.position, 'Zoom reversível')
  console.log('Olhar, órbita, panorâmica, enquadramento pelo F e roda em perspectiva OK')

  await pg.mouse.down({ button: 'right' })
  await flight.waitFor()
  assert.equal(await flight.locator('b').textContent(), '5 u/s')
  await pg.mouse.wheel(0, -100)
  await flight.getByText('6,25 u/s', { exact: true }).waitFor()
  await pg.keyboard.down('Shift')
  await flight.getByText('18,75 u/s', { exact: true }).waitFor()
  near((await frame()).position, beforeZoom.position, 'A roda no voo só ajusta a velocidade')
  await shot(pg, 'camera-voo')
  await pg.keyboard.up('Shift')
  await flight.getByText('6,25 u/s', { exact: true }).waitFor()
  const right = new Vector3(0, 1, 0).cross(beforeZoom.back).normalize()
  const up = new Vector3(0, 1, 0)
  for (const [code, dir, sign] of [
    ['w', beforeZoom.back, -1],
    ['s', beforeZoom.back, 1],
    ['a', right, -1],
    ['d', right, 1],
    ['q', up, -1],
    ['e', up, 1],
  ]) {
    const prev = await frame()
    await pg.keyboard.down(code)
    await nextFrame()
    await pg.keyboard.up(code)
    const current = await frame()
    const delta = current.position.clone().sub(prev.position)
    assert.ok(
      delta.length() > 0.001 && delta.normalize().dot(dir) * sign > 0.999,
      'Voo na direção de ' + code,
    )
    near(current.back, prev.back, 'Voo sem giro involuntário')
  }
  await pg.keyboard.down('w')
  await nextFrame()
  await pg.mouse.up({ button: 'right' })
  await flight.waitFor({ state: 'hidden' })
  const released = await frame()
  near((await frame()).position, released.position, 'Soltar o botão encerra o voo mesmo com W pressionado')
  await pg.keyboard.up('w')
  assert.ok(await button('Mover (W)').evaluate((el) => el.classList.contains('active')))
  assert.equal(await pg.getByLabel('Nome do objeto').inputValue(), 'Cubo')
  await pg.keyboard.down('Shift')
  await pg.mouse.down({ button: 'right' })
  await flight.getByText('18,75 u/s', { exact: true }).waitFor()
  await pg.keyboard.up('Shift')
  await pg.keyboard.down('e')
  await key('Escape')
  await flight.waitFor({ state: 'hidden' })
  const escaped = await frame()
  near((await frame()).position, escaped.position, 'Esc limpa o movimento')
  await pg.keyboard.up('e')
  await pg.mouse.up({ button: 'right' })
  await pg.mouse.down({ button: 'right' })
  await flight.waitFor()
  await pg.evaluate(() => window.dispatchEvent(new Event('blur')))
  await flight.waitFor({ state: 'hidden' })
  await pg.mouse.up({ button: 'right' })
  console.log('Voo WASD/Q/E, velocidade, Shift, atalhos, Esc e perda de foco OK')

  await key('f')
  await axis('direita', [1, 0, 0], true)
  await axis('esquerda', [-1, 0, 0])
  await axis('superior', [0, 1, 0], true)
  await axis('inferior', [0, -1, 0])
  await axis('traseira', [0, 0, -1])
  await axis('frontal', [0, 0, 1])
  await key('f')
  const front = await frame()
  framed(front)
  await click('Alternar projeção da vista')
  const ortho = await frame()
  assert.equal(ortho.parallel, true)
  const edge = new Vector3(0.5, 0, 0)
  assert.ok(Math.abs(ortho.project(edge).x - front.project(edge).x) < 0.00001)
  await key('f')
  const orthoFit = await frame()
  framed(orthoFit)
  await pg.mouse.move(area.x + area.width / 2, area.y + area.height / 2)
  await pg.mouse.wheel(0, 100)
  assert.ok((await frame()).project(edge).x < orthoFit.project(edge).x)
  await click('Alternar perspectiva e ortográfica')
  assert.equal((await frame()).parallel, false)
  await key('f')
  await click('Escolher vista por eixo')
  await shot(pg, 'camera-eixos')
  await menu('Ortográfica').click()
  assert.equal((await frame()).parallel, true)
  await click('Escolher vista por eixo')
  await menu('Perspectiva').click()
  assert.equal((await frame()).parallel, false)
  await click('2D')
  const flat = await frame()
  assert.equal(flat.parallel, true)
  const count = await locks()
  const flatPan = await drag('right', 49, -18)
  assert.equal(await locks(), count, 'A vista 2D não solicita o bloqueio')
  near(flat.back, flatPan.back, '2D sem rotação')
  assert.ok(flat.position.distanceTo(flatPan.position) > 0.01)
  assert.equal(await flight.count(), 0)
  await click('2D')
  await click('Restaurar vista')
  await key('f')
  framed(await frame())
  assert.ok(
    preview === (await image(game)),
    'A prévia estática do jogo deve permanecer idêntica pixel por pixel',
  )
  assert.deepEqual(await exported(), original, 'A navegação não pode editar a cena ou a câmera salva')
  console.log('Seis eixos e vistas opostas, projeções, 2D e prévia idêntica OK')

  await click('Jogar (F5)')
  const player = pg.locator('.sn-game canvas')
  await player.waitFor()
  await pg.waitForFunction(() => document.querySelector('.sn-game canvas')?.matrices?.viewMatrix)
  const live = await frame(player)
  const old = await frame()
  const changed = await drag('right', 44, 12)
  assert.ok(changed.back.distanceTo(old.back) > 0.1)
  near(old.position, changed.position, 'Olhar durante a simulação')
  await pg.mouse.down({ button: 'right' })
  await pg.keyboard.down('d')
  await nextFrame()
  await pg.keyboard.up('d')
  await pg.mouse.up({ button: 'right' })
  assert.ok(changed.position.distanceTo((await frame()).position) > 0.001)
  await key('f')
  framed(await frame())
  const after = await frame(player)
  near(live.position, after.position, 'Posição da câmera em execução')
  near(live.back, after.back, 'Rotação da câmera em execução')
  await click('Parar (F5)')
  await player.waitFor({ state: 'detached' })
  await click('Câmera principal')
  await pg.locator('.camera-inset').waitFor()
  await key('f')
  await drag('left', -53, -13, true)
  await drag('right', 27, 14)
  await drag('middle', 18, 24)
  assert.equal(await pg.getByLabel('Nome do objeto').inputValue(), 'Câmera principal')
  assert.ok(preview === (await image(game)), 'Navegar com a câmera principal selecionada preserva a prévia')
  await save()
  assert.deepEqual(
    await exported(),
    original,
    'Nem simular nem salvar deve transferir a câmera da Cena para o jogo',
  )
  console.log('Cena e Jogo simultâneos, câmera do Player e dados exportados inalterados OK')
  // A miniatura da câmera principal também escreve matrizes no mesmo canvas.
  await click('Cubo')
  await pg.locator('.camera-inset').waitFor({ state: 'detached' })
  const chosen = await drag('middle', 52, -13)
  await click('Vista inicial')
  await menu('Salvar vista inicial').click()
  const saved = (await exported())[0]
  near(new Vector3(...saved.editorView.position), chosen.position, 'Vista salva na cena')
  assert.deepEqual(
    saved.entities,
    original[0].entities,
    'Salvar a vista não altera os objetos ou a câmera de jogo',
  )
  await drag('middle', -110, 28)
  await click('Restaurar vista')
  const restored = await frame()
  near(restored.position, chosen.position, 'Restaurar a vista inicial')
  near(restored.back, chosen.back, 'Restaurar a orientação')
  await click('Vista inicial')
  await menu('Remover vista inicial').click()
  assert.deepEqual(await exported(), original, 'Remover a vista restaura exatamente o modelo original')
  console.log('Vista inicial · salvar, restaurar e remover sem alterar o Player OK')
  await checkPlanes(pg)
  await testEraseAndDispose()
  errors()
} finally {
  await b.close()
}
