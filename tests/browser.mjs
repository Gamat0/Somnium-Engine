import { chromium } from 'playwright-core'
import { pathToFileURL } from 'node:url'
import fs from 'node:fs'
import assert from 'node:assert/strict'
export const file = (path) => pathToFileURL(path).href
export async function browser() {
  const b = await chromium.launch({
    channel: process.env.SOMNIUM_BROWSER ?? 'msedge',
    headless: true,
    args: ['--enable-unsafe-swiftshader'],
  })
  return b
}
// As suítes que precisam usar painéis durante o Play selecionam a mesma
// preferência disponível ao usuário. game-pointer.mjs testa o padrão real.
export async function freeMouse(page) {
  await page.addInitScript(() => localStorage.setItem('somnium.studio.confinePlay', 'false'))
}
export function watch(page) {
  const errors = []
  page.setDefaultTimeout(30000)
  page.on('pageerror', (e) => {
    errors.push(String(e))
    console.error(e)
  })
  page.on('console', (e) => {
    if (e.type() === 'error') {
      errors.push(e.text())
      console.error(e.text().slice(0, 250))
    }
  })
  return () => assert.deepEqual(errors, [])
}
export async function shot(page, name) {
  fs.mkdirSync('reports', { recursive: true })
  await page.screenshot({ path: 'reports/' + name + '.png', animations: 'disabled' })
}

// Aguarda a simulação síncrona ou assíncrona antes do próximo quadro.
export async function fixedClock(pg) {
  await pg.addInitScript(() => {
    let id = 0,
      now = 1000
    const queue = new Map()
    window.requestAnimationFrame = (fn) => {
      queue.set(++id, fn)
      return id
    }
    window.cancelAnimationFrame = (id) => queue.delete(id)
    window.advance = async (n) => {
      do {
        const step = Math.min(5, n)
        now += (step * 1000) / 60
        const list = [...queue.values()]
        queue.clear()
        await Promise.all(list.map((fn) => fn(now)))
        n -= step
      } while (n > 0)
    }
    window.started = () => queue.size > 0
  })
}

// Uma vista e o mapa de sombras compartilham o canvas. O Three pode atualizar
// só a projeção da luz quando a projeção da câmera continua em cache.
// Guarde as matrizes de cena inclusive nas passagens com pós-processamento.
export async function observeCameraMatrices(page) {
  await page.addInitScript(() => {
    const gl = WebGL2RenderingContext.prototype
    const link = gl.linkProgram
    const get = gl.getUniformLocation
    const send = gl.uniformMatrix4fv
    const shadows = new WeakSet()
    const names = new WeakMap()
    gl.linkProgram = function (program) {
      const shaders = this.getAttachedShaders(program) ?? []
      const depth = /^\s*#define\s+SHADER_TYPE\s+(?:MeshDepthMaterial|MeshDistanceMaterial)\b/m
      if (shaders.some((shader) => depth.test(this.getShaderSource(shader) ?? ''))) shadows.add(program)
      else shadows.delete(program)
      return link.call(this, program)
    }
    gl.getUniformLocation = function (program, name) {
      const loc = get.call(this, program, name)
      if (loc && !shadows.has(program) && (name === 'viewMatrix' || name === 'projectionMatrix'))
        names.set(loc, name)
      return loc
    }
    gl.uniformMatrix4fv = function (loc, transpose, value, ...rest) {
      const name = names.get(loc)
      if (name) {
        this.canvas.matrices ??= {}
        this.canvas.matrices[name] = Array.from(value)
      }
      return send.call(this, loc, transpose, value, ...rest)
    }
  })
}
