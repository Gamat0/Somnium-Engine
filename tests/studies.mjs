// SPDX-License-Identifier: MIT
import { browser, file, fixedClock, watch, shot } from './browser.mjs'
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { decompressSync, strFromU8 } from 'fflate'
import assert from 'node:assert/strict'

const published = process.argv[2]
const duet = published?.endsWith('.html')
const cases = duet
  ? [['Faróis', published]]
  : published
    ? [
        ['Perfil PBR', 'Web-PBR.html'],
        ['Grafo', 'Web-Graph.html'],
        ['Camadas', 'Web-Camadas.html'],
        ['Níveis', 'Web-LOD.html'],
        ['Lanternas', 'Web-Bosque.html'],
        ['Hangar', 'Web-Hangar.html'],
      ]
    : [
        ['Cais', 'cais.html'],
        ['Observatório', 'observatory.html'],
        ['Vagalumes', 'fireflies.html'],
        ['Lanternas', 'forest.html'],
        ['Hangar', 'hangar.html'],
        ['Faróis', 'duet.html'],
        ['Impactos', 'impact.html'],
        ['Luz', 'pipelines.html'],
        ['Skybox', 'skybox.html'],
      ]
const b = await browser()
try {
  for (const [label, name] of cases) {
    const path = duet ? name : join(published ?? 'build/studies', name)
    const html = readFileSync(path, 'utf8')
    const payload = html.match(/<script id="somnium" type="application\/octet-stream">([^<]+)</)
    assert.ok(payload)
    const p = JSON.parse(strFromU8(decompressSync(Buffer.from(payload[1], 'base64'))))
    const scene = p.scenes.find((s) => s.id === p.start)
    assert.ok(scene)
    const assets = new Set(p.assets.map((a) => a.id))
    let details = 0
    for (const group of [...p.scenes, ...p.prefabs])
      for (const obj of group.entities) {
        for (const key of ['asset', 'normalMap', 'metalRoughMap', 'occlusionMap', 'emissionMap']) {
          const id = obj.mesh?.[key]
          if (!id) continue
          assert.ok(assets.has(id), label + ' sem ' + key)
          if (key !== 'asset') details++
        }
      }
    if (label === 'Perfil PBR') assert.ok(details >= 4)
    if (label === 'Lanternas') assert.equal(scene.additive.length, 2)
    if (label === 'Hangar') {
      const robot = scene.entities.find((e) => e.name === 'Lume')
      assert.equal(robot.mesh.clip, 'VOAR')
      const model = Buffer.from(p.assets.find((a) => a.id === robot.mesh.asset).data.split(',')[1], 'base64')
      const doc = JSON.parse(model.subarray(20, 20 + model.readUInt32LE(12)))
      assert.deepEqual(
        doc.animations.map((a) => a.name),
        ['VOAR', 'ACENAR'],
      )
      assert.equal(doc.materials.length, 9)
    }
    if (label === 'Vagalumes') {
      assert.equal(scene.mode, '2D')
      assert.equal(scene.entities.filter((o) => o.mesh?.shape === 'sprite').length, 9)
      const hero = scene.entities.find((o) => o.name === 'Estrela 5')
      assert.equal(hero.components.length, 1)
      assert.deepEqual(hero.mesh.spriteSize, [2, 2])
      assert.equal(scene.entities.filter((o) => o.collider?.sensor).length, 8)
      assert.equal(p.assets.length, 1)
    }
    if (label === 'Observatório') {
      assert.equal(scene.entities.filter((o) => o.mesh).length, 34)
      assert.equal(scene.entities.filter((o) => o.prefab).length, 7)
      assert.equal(Object.keys(p.managed.classes).length, 2)
    }
    const pg = await b.newPage({ viewport: { width: 960, height: 540 } })
    const check = watch(pg)
    await fixedClock(pg)
    await pg.context().setOffline(true)
    await pg.goto(file(path))
    await pg.waitForFunction(() => window.started(), null, { polling: 40 })
    const read = async (n) =>
      pg.evaluate(async (steps) => {
        await window.advance(steps)
        const src = document.querySelector('canvas')
        const c = document.createElement('canvas')
        c.width = 320
        c.height = 180
        const ctx = c.getContext('2d')
        ctx.drawImage(src, 0, 0, c.width, c.height)
        const data = ctx.getImageData(0, 0, c.width, c.height).data
        const pixels = new Uint32Array(data.buffer)
        const counts = new Map()
        for (const p of pixels) counts.set(p, (counts.get(p) ?? 0) + 1)
        let gold = 0,
          blue = 0
        for (let i = 0; i < data.length; i += 4) {
          if (data[i] > 130 && data[i] > data[i + 2] * 1.3) gold++
          if (data[i + 2] > 140 && data[i] < data[i + 2] * 0.78) blue++
        }
        return { colors: counts.size, details: pixels.length - Math.max(...counts.values()), gold, blue }
      }, n)
    await read(0)
    const data = await read(18)
    assert.ok(data.colors >= 5 && data.details > 100, label + ' sem imagem ' + JSON.stringify(data))
    if (['Vagalumes', 'Observatório'].includes(label))
      assert.ok(data.gold > 15 && data.blue > 15, label + ' sem cores ' + JSON.stringify(data))
    await shot(pg, 'study-' + (duet ? 'duet-export' : name.split('.')[0]))
    if (label === 'Cais') {
      assert.deepEqual(scene.entities.filter((e) => e.light).map((e) => e.light.spriteLayers), [[1], [2], [1]])
      const samples = async (key) => {
        if (key) {
          await pg.keyboard.down(key)
          await read(3)
          await pg.keyboard.up(key)
          await read(1)
        }
        return pg.evaluate(() => {
          const surface = document.createElement('canvas')
          surface.width = 384
          surface.height = 216
          const ctx = surface.getContext('2d')
          ctx.drawImage(document.querySelector('canvas'), 0, 0, 384, 216)
          const value = (x, y) => ctx.getImageData(x, y, 1, 1).data.slice(0, 3).reduce((n, k) => n + k)
          return [value(247, 64), value(246, 140), value(111, 91), value(270, 132)]
        })
      }
      const normal = await samples()
      const night = await samples('1')
      const dim = await samples('2')
      assert.deepEqual([normal[0], normal[2]], [night[0], night[2]])
      assert.ok(night[1] < 0.5 * normal[1], 'A tecla 1 reduz a luz da baía')
      assert.deepEqual(night.slice(0, 2), dim.slice(0, 2))
      assert.ok(dim[2] < 0.5 * night[2], 'A tecla 2 reduz a luz das lanternas')
      await shot(pg, 'study-cais-mastro')
      const off = await samples('3')
      assert.deepEqual(off.slice(0, 3), dim.slice(0, 3))
      assert.ok(off[3] + 120 < dim[3], 'A luz local alcança a vela e deixa a outra parte da baía intacta')
      await shot(pg, 'study-cais-noite')
      assert.deepEqual(await samples('3'), dim)
      await samples('1')
      assert.deepEqual(await samples('2'), normal)
      console.log('Luzes do Cais · soma RGB no céu, baía, lanterna e vela', normal, night, dim, off)
    }
    if (label === 'Skybox') {
      assert.equal(scene.sky, 'skybox')
      assert.equal(scene.entities.find(e => e.id === scene.sun)?.light?.type, 'sun')
      const frames = []
      for (const key of ['1', '2', '3', '4']) {
        await pg.keyboard.down(key)
        await read(3)
        await pg.keyboard.up(key)
        frames.push(await read(2))
        await shot(pg, 'study-skybox-' + key)
      }
      assert.equal(new Set(frames.map(f => f.colors)).size, 4)
      assert.ok(frames[1].blue > frames[3].blue, 'A luz solar diminui à noite')
      assert.deepEqual(await read(2), frames[3], 'A escolha manual mantém o céu no mesmo horário.')
    }
    if (label === 'Luz') {
      assert.equal(p.scenes.length, 4)
      for (const [key, label] of [
        ['2', 'Volume URP'],
        ['3', 'Volume HDRP'],
        ['4', 'Órbita de âmbar'],
        ['Space', 'Materiais'],
      ]) {
        await pg.keyboard.down(key)
        await read(3)
        await pg.keyboard.up(key)
        await read(1)
        assert.equal(await pg.locator('.sn-prompt').textContent(), label)
        await shot(pg, 'study-light-' + key)
        const press = async (k) => {
          await pg.keyboard.down(k)
          await read(3)
          await pg.keyboard.up(k)
          return read(1)
        }
        if (key === '2' || key === '3') {
          const original = await read(2)
          const graded = await press('t')
          assert.notDeepEqual(graded, original, label + ' deve responder à tecla T')
          await shot(pg, 'study-cinema-' + key)
          assert.notDeepEqual(await press('h'), graded)
          assert.deepEqual(await press('h'), graded, label + ' deve preservar a gradação')
          assert.deepEqual(await press('t'), original, label + ' deve recuperar o perfil original')
        }
        if (key === '4') {
          const initial = await read(2)
          for (const k of ['z', 'x', 'g', 'n']) {
            const changed = await press(k)
            assert.notDeepEqual(changed, initial, k)
            await shot(pg, 'study-orbit-' + k)
            assert.deepEqual(await press(k), initial, k + ' deve restaurar a imagem')
          }
          await press('g')
          const partial = await press('i')
          assert.notDeepEqual(partial, initial)
          await shot(pg, 'study-orbit-i')
        }
      }
      const original = await read(1)
      for (let i = 0; i < 2; ++i) {
        await pg.keyboard.down('m')
        await read(4)
        await pg.keyboard.up('m')
        const current = await read(2)
        if (i === 0) {
          assert.notDeepEqual(current, original)
          await shot(pg, 'study-light-emission')
        } else assert.deepEqual(current, original)
      }
    }
    if (label === 'Impactos') {
      assert.equal(scene.entities.filter((o) => o.collider?.shape === 'capsule').length, 3)
      await pg.keyboard.down('Space')
      const after = await read(4)
      await pg.keyboard.up('Space')
      assert.notDeepEqual(after, data)
      await shot(pg, 'study-impact-end')
      await pg.keyboard.down('r')
      await read(4)
      await pg.keyboard.up('r')
      assert.deepEqual(await read(1), data)
      const press = async (key) => {
        await pg.keyboard.down(key)
        await read(4)
        await pg.keyboard.up(key)
        return read(2)
      }
      const bypass = await press('i')
      assert.notDeepEqual(bypass, data, 'O marcador deve mudar para o coletor')
      assert.notDeepEqual(await press('Space'), after, 'A cápsula azul deve passar pela parede')
      await shot(pg, 'study-impact-filter')
      assert.deepEqual(await press('r'), data, 'O reinício deve restaurar a parede e a previsão')
    }
    if (label === 'Faróis') {
      const route = [
        [30, 'w', 'ArrowUp'],
        [24, 'd', 'ArrowLeft'],
        [23, 'w', 'ArrowUp'],
        [24, 'a', 'ArrowRight'],
        [25, 'w', 'ArrowUp'],
        [30, 'Space', 'Enter'],
      ]
      for (const [steps, a, b] of route) {
        await pg.keyboard.down(a)
        await pg.keyboard.down(b)
        await read(steps)
        await pg.keyboard.up(b)
        await pg.keyboard.up(a)
      }
      await read(60)
      await shot(pg, 'study-duet-win')
      assert.equal(await pg.locator('.sn-result strong').textContent(), 'Os dois faróis estão acesos!')
      assert.ok(await pg.locator('.sn-result').isVisible())
    }
    if (label === 'Hangar') {
      await pg.keyboard.down('Space')
      await read(3)
      await pg.keyboard.up('Space')
      const prompt = await pg.locator('.sn-prompt').textContent()
      assert.ok(prompt.includes('ACENAR'), prompt)
      const wave = await read(72)
      assert.ok(wave.colors > 100 && wave.gold > 15)
      await shot(pg, 'study-hangar-wave')
    }
    if (label === 'Vagalumes') {
      await read(1)
      await pg.keyboard.down('ArrowLeft')
      await read(89)
      await pg.keyboard.up('ArrowLeft')
      await pg.keyboard.down('Space')
      await read(45)
      await pg.keyboard.up('Space')
      await pg.keyboard.down('ArrowRight')
      await pg.keyboard.down('Space')
      const end = await read(175)
      await pg.keyboard.up('Space')
      await pg.keyboard.up('ArrowRight')
      assert.ok(
        end.blue === 0 && end.gold > 40,
        'As oito luzes precisam reunir-se no centro. ' + JSON.stringify(end),
      )
      await shot(pg, 'study-fireflies-end')
    }
    check()
    console.log(label, scene.mode, data, details + ' mapas de superfície')
    await pg.close()
  }
} finally {
  await b.close()
}
