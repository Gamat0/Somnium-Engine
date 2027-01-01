// SPDX-License-Identifier: MIT
// Compara o centro de cada texel do exemplo, na mesma resolução dos dois testes
// de viewport. O canvas exclui a interface HTML e inclui o pós-processamento.
import { browser, file, fixedClock, watch } from './browser.mjs'
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import assert from 'node:assert/strict'

const folder = process.argv[2]
if (!folder) throw Error('Indique a saída de scripts/windows-checks.mjs com viewport e viewport-warp.')
const app = await browser()
try {
  const page = await app.newPage({ viewport: { width: 1152, height: 648 } })
  const check = watch(page)
  await fixedClock(page)
  await page.context().setOffline(true)
  await page.goto(file(process.argv[3] ?? 'build/studies/cais.html'))
  await page.waitForFunction(() => window.started(), null, { polling: 40 })
  const tick = (steps) => page.evaluate(n => window.advance(n), steps)
  await tick(0)
  await tick(18)
  for (const state of ['cais', 'cais-noite']) {
    if (state === 'cais-noite') {
      for (const key of ['1', '2']) {
        await page.keyboard.down(key)
        await tick(3)
        await page.keyboard.up(key)
        await tick(1)
      }
    }
    for (const backend of ['viewport', 'viewport-warp']) {
      const reference = readFileSync(join(folder, backend + '-' + state + '.png')).toString('base64')
      const summary = await page.evaluate(async (png) => {
        const source = document.querySelector('canvas')
        const target = new Image()
        target.src = 'data:image/png;base64,' + png
        await target.decode()
        const w = target.naturalWidth, h = target.naturalHeight
        if (w !== 1152 || h !== 648 || source.width !== w || source.height !== h)
          throw Error('Resoluções diferentes ' + [source.width, source.height, w, h])
        const canvas = document.createElement('canvas')
        canvas.width = w
        canvas.height = h
        const ctx = canvas.getContext('2d', { willReadFrequently: true })
        function pixels(input) {
          ctx.clearRect(0,0,w,h)
          ctx.drawImage(input,0,0)
          return ctx.getImageData(0,0,w,h).data
        }
        const native = pixels(target), web = pixels(source)
        const delta = (x,y) => {
          const i = ((3*y + 1)*w + 3*x + 1)*4
          let max = 0
          for(let c=0;c<3;c++) max = Math.max(max,Math.abs(native[i+c]-web[i+c]))
          return max
        }
        const samples = []
        for(let y=0;y<216;y++) for(let x=0;x<384;x++) samples.push(delta(x,y))
        samples.sort((a,b)=>a-b)
        return {
          texels: samples.length,
          median: samples[samples.length/2],
          p99: samples[Math.floor(samples.length*.99)],
          max: samples.at(-1),
          sky: delta(247,64), water: delta(246,140), lantern: delta(111,91), sail: delta(270,132),
        }
      }, reference)
      console.log(backend, state, JSON.stringify(summary))
      assert.equal(summary.texels, 82944)
      // Diferenças pequenas de arredondamento são esperadas entre os drivers.
      assert.ok(summary.p99 <= 1 && summary.max <= 2, 'Verifique a mistura linear de sprites translúcidos no WebGL')
    }
  }
  check()
} finally {
  await app.close()
}
