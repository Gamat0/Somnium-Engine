// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { mkdirSync, writeFileSync } from 'node:fs'
import { build } from 'esbuild'
import { browser, watch } from './browser.mjs'

const bundle = await build({
  stdin: {
    contents: [
      'export { Stage } from "./engine/stage"',
      'export { project, entity, part, object } from "./engine/model"',
      'export { playerData } from "./engine/export"',
    ].join('\n'),
    resolveDir: process.cwd(),
  },
  loader: { '.hlsl': 'text' },
  globalName: 'Sky',
  bundle: true, write: false,
})
const browserApp = await browser()
try {
  const page = await browserApp.newPage()
  const check = watch(page)
  await page.route('https://somnium.test/', r => r.fulfill({ body: '<!doctype html><title>Skybox</title>', contentType: 'text/html' }))
  await page.goto('https://somnium.test/')
  await page.context().setOffline(true)
  await page.addScriptTag({ content: bundle.outputFiles[0].text })
  const result = await page.evaluate(async () => {
    const { Stage, project, entity, part, playerData } = Sky
    const canvas = document.createElement('canvas')
    const stage = new Stage(canvas, msg => { throw Error(msg) })
    const p = project('Skybox', '3D', 'space')
    const scene = p.scenes[0]
    const [cam, sun] = scene.entities
    const w = 480, h = 270
    p.width = w
    p.height = h
    p.shadows = false
    stage.resize(w, h)
    const gl = stage.renderer.getContext()
    const frames = {}
    function draw(key, capture = false) {
      stage.sync(scene,p)
      stage.draw(0)
      const pixels = new Uint8Array(w*h*4)
      gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,pixels)
      let x = 0, y = 0, count = 0, sum = 0
      for (let i=0; i<pixels.length; i+=4) {
        sum += pixels[i]+pixels[i+1]+pixels[i+2]
        if (Math.min(pixels[i],pixels[i+1],pixels[i+2]) < 235) continue
        count++
        x += (i/4)%w+0.5
        y += h-Math.floor(i/(4*w))-0.5
      }
      function sample(x,y) {
        const i = 4*((h-y-1)*w+x)
        return [...pixels.slice(i,i+3)]
      }
      const lamp = stage.scene.children.find(o => o.isDirectionalLight && o.visible)
      frames[key] = {
        x:x/(count||1), y:y/(count||1), count, sum,
        color:sample(155,82), center:sample(240,135), above:sample(240,80), below:sample(240,190),
        direction:lamp?.position.clone().normalize().toArray(), power:lamp?.intensity, shadows:lamp?.castShadow,
        shot:capture?canvas.toDataURL():null,
      }
    }
    draw('template',true)
    cam.rotation = [0,0,0]
    sun.rotation = [-12,-160,0]
    sun.light.color = '#ffffff'
    delete sun.light.aimFromRotation
    Object.assign(scene,{ skyExposure:-1.5, skyClouds:0, sunSize:6 })
    draw('left',true)
    cam.position = [98,-53,71]
    sun.position = [-500,124,16]
    draw('translated')
    sun.rotation[1] = 160
    draw('right')
    const parent = entity('Pai', { rotation:[0,40,0], scale:[-3,0.5,9] })
    scene.entities.push(parent)
    sun.parent = parent.id
    draw('inherited')
    parent.active = false
    draw('inactive')
    parent.active = true
    const strong = entity('Outra', { rotation:[-12,160,0], renderLayer:2,
      light:part('light',{ type:'sun',color:'#ffffff',power:4 }) })
    scene.entities.push(strong)
    draw('brightest')
    scene.sun = sun.id
    draw('selected')
    sun.light.enabled = false
    draw('disabled')
    sun.light.enabled = true
    cam.camera.cullingMask = 4
    draw('masked')
    cam.camera.cullingMask = 1
    cam.camera.projection = 'orthographic'
    draw('ortho')
    cam.camera.size = 90
    draw('zoom')
    cam.camera.projection = 'perspective'
    sun.light.color = '#ff0000'
    draw('red')
    sun.light.color = '#ffffff'
    sun.light.power = 0
    draw('off')
    sun.light.power = 2
    scene.sunSize = 0
    draw('hidden')
    scene.sunSize = 3
    draw('small')
    scene.sunSize = 6
    cam.rotation = [0,20,0]
    draw('turn')
    cam.rotation = [0,0,0]
    cam.camera.fov = 40
    draw('lens')
    cam.camera.fov = 60
    sun.rotation = [28,160,0]
    draw('night',true)
    sun.light.power = 0
    draw('nightOff')
    sun.light.color = '#000000'
    sun.light.power = 2
    draw('nightBlack')
    sun.light.color = '#ffffff'
    sun.rotation = [-12,160,0]
    sun.light.type = 'point'
    draw('point')
    sun.light.type = 'sun'
    sun.light.shadows = false
    draw('restored')
    sun.light.shadows = true
    draw('shadowOn')
    stage.showSky = false
    draw('sceneOff')
    stage.showSky = true
    const overlay = entity('Overlay',{ camera:part('camera',{ renderType:'overlay', cullingMask:4, backgroundColor:'#ff0000' }) })
    scene.entities.push(overlay)
    cam.camera.cameraStack = [overlay.id]
    draw('stack')
    cam.camera.cameraStack = []
    const pano = document.createElement('canvas')
    pano.width=128
    pano.height=64
    const ctx = pano.getContext('2d')
    ctx.fillStyle='#00ff00'
    ctx.fillRect(0,0,128,32)
    ctx.fillStyle='#0000ff'
    ctx.fillRect(0,32,128,32)
    ctx.fillStyle='#ff0000'
    ctx.fillRect(80,0,32,64)
    const image = { id:strong.id, name:'Panorama.png', kind:'image', data:pano.toDataURL() }
    p.assets = [image, {...image,id:parent.id}]
    scene.skyImage = image.id
    scene.skyExposure = 0
    scene.sunSize = 0
    stage.sync(scene,p)
    await Promise.all(stage.pending)
    draw('panorama')
    scene.skyRotation = 90
    draw('rotated')
    scene.sunSize = 6
    draw('panSun')
    scene.skyTint = '#0000ff'
    draw('tinted')
    const saved = playerData(p).project
    stage.dispose()
    return { frames, exported:saved.assets.length===1 && saved.assets[0].id===saved.scenes[0].skyImage
      && saved.scenes[0].sun===sun.id && saved.scenes[0].sky==='skybox' }
  })
  const { frames:f } = result
  const out = process.argv[2] ?? 'reports/Skybox'
  mkdirSync(out,{recursive:true})
  for(const [key,frame] of Object.entries(f)) {
    if(frame.shot) writeFileSync(out+'/Web-'+key+'.png',Buffer.from(frame.shot.split(',')[1],'base64'))
    delete frame.shot
  }
  writeFileSync(out+'/Web.json',JSON.stringify(f,null,2))
  check()
  assert.ok(result.exported, 'O jogo inclui apenas o panorama em uso.')
  const rad = Math.PI/180, focal = 135/Math.tan(30*rad)
  const near = (a,b,why) => assert.ok(Math.abs(a-b)<1.5, why+' '+a+' vs '+b)
  for(const key of ['left','translated','inherited','selected','ortho','zoom','stack','panSun']) {
    const v = f[key]
    near(v.x,240-focal*Math.tan(20*rad), key+' X')
    near(v.y,135-focal*Math.tan(12*rad)/Math.cos(20*rad), key+' Y')
  }
  for (const key of ['right','brightest','disabled','masked'])
    near(f[key].x,480-f.left.x,key)
  near(f.turn.x,240,'giro da câmera')
  near(f.lens.x,105,'campo de visão')
  for(const key of ['inactive','off','hidden','night','sceneOff']) assert.equal(f[key].count,0,key)
  assert.ok(f.inherited.direction[0]<0 && f.brightest.direction[0]>0 && f.selected.power===2)
  assert.equal(f.translated.sum, f.left.sum)
  assert.ok(f.red.color[0]>240 && f.red.color[1]<150)
  assert.ok(f.night.sum < f.left.sum*0.35)
  assert.equal(f.nightOff.sum, f.night.sum)
  assert.equal(f.nightBlack.sum, f.night.sum)
  assert.equal(f.point.count, 0)
  assert.equal(f.restored.count, f.left.count)
  assert.equal(f.restored.shadows, false)
  assert.equal(f.shadowOn.shadows, true)
  assert.ok(f.small.count < f.left.count*0.35 && f.small.count>0)
  assert.deepEqual(f.panorama.above,[0,255,0])
  assert.deepEqual(f.panorama.below,[0,0,255])
  assert.deepEqual(f.rotated.center,[255,0,0])
  assert.ok(f.tinted.center[0] < 3)
  console.log('Skybox WebGL 2 OK • direção, tamanho, cor, hierarquia, máscaras, câmeras, ciclo solar, panorama e exportação.')
} finally {
  await browserApp.close()
}
