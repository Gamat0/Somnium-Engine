// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { build } from 'esbuild'
import { browser, file, watch } from './browser.mjs'

const source = await build({
  stdin: {
    resolveDir: process.cwd(),
    contents: [
      'export * as T from "three"',
      'export { Stage } from "./engine/stage"',
      'export { project, entity, part, validate } from "./engine/model"',
    ].join('\n'),
  },
  bundle: true, globalName: 'LocalTest', write: false, loader: { '.hlsl': 'text' },
})
const browserApp = await browser()
try {
  const page = await browserApp.newPage({ viewport: { width: 1480, height: 925 } })
  const check = watch(page)
  await page.route('https://somnium.test/', (route) => route.fulfill({ body: '<!doctype html>', contentType: 'text/html' }))
  await page.goto('https://somnium.test/')
  await page.context().setOffline(true)
  await page.addScriptTag({ content: source.outputFiles[0].text })
  const results = await page.evaluate(() => {
    const { T, Stage, project, entity, part, validate } = LocalTest
    const p = project('Holofote', '2D'), s = p.scenes[0]
    s.background = '#000000'
    const mesh = part('mesh', { shape:'sprite', color:'#ffffff', spriteSize:[4,4], spriteLit:true, spriteLayer:2147483647 })
    const sprite = entity('Painel', { mesh })
    const light = part('light',{ type:'spot2d', power:1, color:'#ff0000', range:1.5, innerRadius:0.5, spriteLayers:[2147483647,2147483647] })
    const parent = entity('Pai')
    const lamp = entity('Foco',{ parent:parent.id, light })
    const fill = entity('Base',{ light:part('light',{ type:'global2d', power:0.25, color:'#0000ff' }) })
    s.entities.push(sprite,parent,lamp,fill)
    const stage = new Stage(document.createElement('canvas'), (msg) => { throw Error(msg) })
    stage.resize(257,257)
    const eye = new T.OrthographicCamera(-2,2,2,-2,0.1,100)
    eye.position.z = 10
    const gl = stage.renderer.getContext()
    const pixel = (x,y) => {
      const out = new Uint8Array(4)
      gl.readPixels(128+x,128+y,1,1,gl.RGBA,gl.UNSIGNED_BYTE,out)
      return [...out].slice(0,3)
    }
    const sample = () => {
      stage.sync(s,p)
      stage.draw(0,eye)
      return [pixel(0,0),pixel(64,0),pixel(0,64),pixel(115,0),pixel(-64,0)]
    }
    const r = { full: sample() }
    light.falloff2D=0
    r.tight=sample()
    light.falloff2D=1
    r.soft=sample()
    light.falloff2D=0.5
    light.innerAngle2D=30
    light.outerAngle2D=90
    r.spot=sample()
    parent.rotation[2]=-90
    r.turn=sample()
    // Em 257 px, o centro da amostra à direita é 64*4/257, pouco antes de x=1.
    // Coloque-a dentro do cone e confira também o ponto que ficou para trás.
    parent.position[0]=0.75
    r.moved=sample()
    light.outerAngle2D=0
    r.closed=sample()
    light.outerAngle2D=360
    light.innerRadius=light.range
    parent.position[0]=0
    r.hard=sample()
    parent.active=false
    r.hidden=sample()
    parent.active=true
    light.spriteLayers=[2147483646]
    r.layer=sample()
    light.spriteLayers=[]
    r.empty=sample()
    delete light.spriteLayers
    light.enabled=false
    r.off=sample()
    light.enabled=true
    light.range=0
    r.zero=sample()
    light.range=1.5
    stage.sceneLighting=false
    r.editor=sample()
    stage.sceneLighting=true
    mesh.spriteLit=false
    r.legacy=sample()
    mesh.spriteLit=true
    r.again=sample()
    mesh.opacity=0.5
    r.translucent=sample()
    mesh.opacity=1
    light.type='global2d'
    r.global=sample()
    light.type='spot2d'
    for (let i=0;i<8;i++)
      s.entities.push(entity('L'+i, { light:part('light', { type:'spot2d', color:'#00ff00', power:0.05, range:3, innerRadius:3 }) }))
    r.limit=sample()
    light.enabled=false
    r.next=sample()
    const saved=validate(p)
    r.saved=saved.scenes[0].entities.find((o)=>o.id===lamp.id).light
    stage.dispose()
    return r
  })
  const at = (key,i=0) => results[key][i]
  const near = (v,w) => assert.ok(Math.abs(v-w)<=3, v+' ≠ '+w)
  assert.deepEqual(at('full'),[255,0,137])
  near(at('full',1)[0],188)
  near(at('tight',1)[0],137)
  near(at('soft',1)[0],219)
  assert.deepEqual(at('full',3),[0,0,137])
  for (const key of ['closed','hidden','layer','empty','off','zero'])
    for (const pixel of results[key]) assert.deepEqual(pixel,[0,0,137],key)
  assert.equal(at('spot',1)[0],0)
  near(at('spot',2)[0],188)
  near(at('turn',1)[0],188)
  assert.equal(at('turn',2)[0],0)
  assert.equal(at('moved',1)[0],255)
  assert.equal(at('moved')[0],0)
  assert.equal(at('hard',1)[0],255)
  assert.deepEqual(at('editor'),[255,255,255])
  assert.deepEqual(results.legacy,results.editor)
  assert.deepEqual(results.again,results.hard)
  near(at('translucent')[0],188)
  near(at('translucent')[2],99)
  assert.deepEqual(at('global',3),[255,0,137])
  near(at('limit')[1],160)
  near(at('next')[1],170)
  assert.equal(results.saved.type,'spot2d')
  assert.equal(results.saved.innerRadius,1.5)
  check()
  console.log('WebGL · luz local por pixel, orientação, pais, queda, camadas, oito fontes e reativação OK')
  await page.goto(file(process.argv[2] ?? 'dist/index.html'))
  const click = (name) => page.getByRole('button',{name,exact:true}).click()
  const menu = (name) => page.getByRole('menuitem',{name,exact:true})
  const field = (name) => page.getByLabel(name,{exact:true})
  await click('Novo projeto')
  await page.locator('.creator nav button').filter({hasText:'Cena 2D'}).click()
  await click('Criar projeto')
  for (const item of ['Sprite','Luz local 2D']) {
    await click('Objeto')
    await menu('Arte 2D').hover()
    await menu(item).click()
    if (item==='Sprite') {
      await field('Receber luz 2D').check()
      for (const axis of ['Largura','Altura']) {
        const box=field(axis+' do sprite')
        await box.fill('10')
        await box.blur()
      }
    }
  }
  assert.equal(await field('Raio externo').inputValue(),'5')
  for(const [name,value] of [['Raio externo','4'],['Raio interno','1'],['Ângulo externo','120'],['Ângulo interno','55'],['Queda da luz','0.85']]){
    const box=field(name)
    await box.fill(value)
    await box.blur()
    assert.equal(await box.inputValue(),value,name)
  }
  await page.keyboard.press('Control+z')
  assert.equal(await field('Queda da luz').inputValue(),'0.5')
  await page.keyboard.press('Control+y')
  assert.equal(await field('Queda da luz').inputValue(),'0.85')
  if(process.argv[3]) await page.screenshot({path:process.argv[3]+'/Luz-local.png'})
  await click('Exportar')
  await page.getByText('Projeto editável',{exact:true}).click()
  const down=page.waitForEvent('download')
  await click('Exportar projeto')
  const doc=JSON.parse(readFileSync(await (await down).path(),'utf8'))
  const l=doc.scenes[0].entities.find((e)=>e.light?.type==='spot2d').light
  assert.deepEqual([l.range,l.innerRadius,l.outerAngle2D,l.innerAngle2D,l.falloff2D],[4,1,120,55,0.85])
  check()
  console.log('Web · Inspetor da luz local, desfazer, refazer e exportação OK')
} finally {
  await browserApp.close()
}
