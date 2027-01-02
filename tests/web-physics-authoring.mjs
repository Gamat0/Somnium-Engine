// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { mkdirSync } from 'node:fs'
import { build } from 'esbuild'
import { browser, watch } from './browser.mjs'

// Um triângulo em dois nós, com clipe que desloca o filho no primeiro quadro.
function sampleGlb() {
  const floats = new Float32Array([0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 0, 3, 0, 0, 4, 0])
  const binary = Buffer.from(floats.buffer)
  const model = {
    asset: { version: '2.0' },
    buffers: [{ byteLength: binary.length }],
    bufferViews: [
      { buffer: 0, byteOffset: 0, byteLength: 36 },
      { buffer: 0, byteOffset: 36, byteLength: 8 },
      { buffer: 0, byteOffset: 44, byteLength: 24 },
    ],
    accessors: [
      { bufferView: 0, componentType: 5126, count: 3, type: 'VEC3', min: [0, 0, 0], max: [1, 1, 0] },
      { bufferView: 1, componentType: 5126, count: 2, type: 'SCALAR', min: [0], max: [1] },
      { bufferView: 2, componentType: 5126, count: 2, type: 'VEC3' },
    ],
    meshes: [{ primitives: [{ attributes: { POSITION: 0 } }] }],
    nodes: [
      { translation: [2, 0, 0], children: [1] },
      { name: 'Peca', mesh: 0 },
    ],
    animations: [
      {
        name: 'Inicio',
        samplers: [{ input: 1, output: 2 }],
        channels: [{ sampler: 0, target: { node: 1, path: 'translation' } }],
      },
    ],
    scenes: [{ nodes: [0] }],
    scene: 0,
  }
  const raw = JSON.stringify(model)
  const json = Buffer.from(raw.padEnd(Math.ceil(raw.length / 4) * 4, ' '))
  const header = (values) => Buffer.from(Uint32Array.from(values).buffer)
  return (
    'data:model/gltf-binary;base64,' +
    Buffer.concat([
      header([0x46546c67, 2, 28 + json.length + binary.length, json.length, 0x4e4f534a]),
      json,
      header([binary.length, 0x004e4942]),
      binary,
    ]).toString('base64')
  )
}

const bundle = await build({
  stdin: {
    resolveDir: process.cwd(),
    loader: 'tsx',
    contents: `
import { createRoot } from 'react-dom/client'
import { Inspector } from './editor/inspector'
import { History } from './editor/history'
import { ColliderGizmo } from './editor/collider-gizmo'
import { entity, project, part, validate, problems } from './engine/model'
import { eventMethods } from './engine/script-events'
import { bakeCollider } from './editor/physics-mesh'
import * as T from 'three'
import './editor/base.css'
import './editor/studio.css'
const root = createRoot(document.querySelector('#fixture'))
let h
export function begin(mode, data) {
  const p=project('Teste de física', mode)
  p.assets.push({id:'glb',kind:'model',name:'Peca.glb',data})
  const body=entity('Corpo', {id:'body',position:[1,2,0],scale:[2,3,1],
    rotation:[0,0,90],mesh:part('mesh'),collider:part('collider',{type:'dynamic',friction:.25})})
  const target=entity('Base', {id:'base',position:[3,2,0],rotation:[0,0,90],scale:[-2,.5,1],
    mesh:part('mesh'),collider:part('collider',{offset:[1,0,0]})})
  p.scenes[0].entities.push(body,target)
  h=new History(validate(p))
  select('body')
}
function render() {
  root.render(<Inspector p={h.p} s={h.scene} e={h.selected} edit={edit} />)
}
function edit(fn,group){ h.edit(fn,group);render() }
export function select(id){h.select(id);render()}
export function get(){return h.selected.collider}
export function settings() {
  const { gravityX, gravity, gravityZ, maxTranslationSpeed2D } = h.scene
  return [gravityX, gravity, gravityZ, maxTranslationSpeed2D]
}
export function back(){h.undo();render()}
export function forward(){h.redo();render()}
export function reopen(){
  const selected=h.selected?.id ?? ''
  h=new History(validate(JSON.parse(JSON.stringify(h.p))))
  select(selected)
  return problems(h.p)
}
export function native(){
  const methods={ '$HingeJoint':[{}], '$HingeJoint2D':[{}] }
  return eventMethods(h.selected,()=>undefined,methods,h.scene).map(g=>g.component)
}
export function shape(key){
  edit(s=>{const o=s.entities.find(e=>e.id===h.selected.id)
    o.mesh.shape=key
    o.mesh.asset=key==='model'?'glb':''
  })
}
export function unlink(){edit(s=>{s.entities.find(e=>e.id===h.selected.id).mesh.asset=''})}
export function collapse(){edit(s=>{s.entities.find(e=>e.id==='base').scale[0]=0})}
export async function rejected(){
  const result=[]
  for(const [mode,extra] of [
    ['2D',{}], ['3D',{parent:'other'}], ['3D',{terrain:{solid:true}}],
    ['3D',{tiles:{solid:true}}], ['3D',{collider:part('collider',{type:'dynamic'})}],
    ['3D',{collider:part('collider',{type:'kinematic'})}],
  ]){
    const obj=entity('Teste',{mesh:part('mesh'),collider:part('collider'),...extra})
    try {await bakeCollider(obj,mode);result.push(false)}
    catch {result.push(true)}
  }
  return result
}
export function outline(){
  const e=h.selected
  const node=new T.Group()
  node.position.fromArray(e.position)
  node.rotation.z=Math.PI/2
  node.scale.fromArray(e.scale)
  const gizmo=new ColliderGizmo(node,e.collider,false)
  const corners=()=>{
    gizmo.updateMatrixWorld(true)
    const box=new T.Box3().setFromObject(gizmo)
    return [box.min.toArray(),box.max.toArray()].flat().map(n=>Math.round(n*1e5)/1e5)
  }
  const first=corners()
  node.scale.set(1,1,1)
  return [first,corners(),gizmo.children[0].type]
}
export async function allShapes(){
  const result={}
  for(const shape of ['box','sphere','capsule','cylinder','torus','crystal','plane','circle','cone']){
    const e=entity(shape,{mesh:part('mesh',{shape}),collider:part('collider')})
    const m=await bakeCollider(e,'3D')
    result[shape]=m.indices.length/3
  }
  return result
}
`,
  },
  loader: {
    '.hlsl': 'text',
    '.woff2': 'dataurl',
    '.wasm': 'binary',
    '.cs': 'text',
    '.png': 'dataurl',
    '.lua': 'text',
  },
  bundle: true,
  write: false,
  outdir: 'build/autoriaweb017',
  globalName: 'Physical',
  jsx: 'automatic',
})
const b = await browser()
try {
  const pg = await b.newPage({ viewport: { width: 400, height: 940 } })
  const check = watch(pg)
  pg.setDefaultTimeout(7000)
  await pg.route('https://somnium.test/', (r) =>
    r.fulfill({
      contentType: 'text/html',
      body: '<!doctype html><div class="studio" style="display:block;width:330px"><div id="fixture"></div></div>',
    }),
  )
  await pg.goto('https://somnium.test/')
  await pg.context().setOffline(true)
  for (const f of bundle.outputFiles) {
    if (f.path.endsWith('.css')) await pg.addStyleTag({ content: f.text })
    else if (f.path.endsWith('.js')) await pg.addScriptTag({ content: f.text })
  }
  const physics = pg.locator('.physics-fields')
  const field = (name) => physics.getByLabel(name, { exact: true })
  const button = (name) => physics.getByRole('button', { name, exact: true })
  const call = (name, ...args) => pg.evaluate(([name, args]) => Physical[name](...args), [name, args])
  const value = async (name, x) => {
    await field(name).fill(String(x))
    await field(name).blur()
  }
  const fold = async (name) => physics.locator('summary').filter({ hasText: name }).click()
  const noOverflow = async () => {
    for (const width of [330, 250, 400, 330]) {
      await pg.locator('.studio').evaluate((el, w) => (el.style.width = w + 'px'), width)
      assert.ok(await physics.evaluate((el) => el.scrollWidth <= el.clientWidth), 'Largura ' + width)
    }
  }
  const capture = async (name) => {
    if (!process.argv[2]) return
    mkdirSync(process.argv[2], { recursive: true })
    await physics.screenshot({ path: process.argv[2] + '/' + name + '.png', animations: 'disabled' })
  }
  for (const mode of ['2D', '3D']) {
    const flat = mode === '2D'
    await call('begin', mode, sampleGlb())
    await call('select', '')
    const control = (label) => pg.getByLabel(label, { exact: true })
    await control('Gravidade X').waitFor()
    assert.equal(await control('Gravidade Z').count(), flat ? 0 : 1)
    assert.equal(await control('Limitar translação').count(), flat ? 1 : 0)
    for (const [axis, n] of [['X', 1.125], ['Y', -9.81], ...(!flat ? [['Z', -2.5]] : [])]) {
      const item = control('Gravidade ' + axis)
      await item.fill(String(n))
      await item.blur()
      await call('back')
      assert.notEqual((await call('settings'))['XYZ'.indexOf(axis)], n)
      await call('forward')
      assert.equal((await call('settings'))['XYZ'.indexOf(axis)], n)
    }
    if (flat) {
      const speed = control('Máx. por passo (m)')
      assert.equal(await speed.inputValue(), '100')
      await speed.fill('17.375')
      await speed.blur()
      await control('Limitar translação').uncheck()
      assert.equal((await call('settings'))[3], undefined)
      await call('back')
      assert.equal((await call('settings'))[3], 17.375)
      await call('forward')
      await control('Limitar translação').check()
      assert.equal(await speed.inputValue(), '17.375')
    }
    await call('reopen')
    assert.deepEqual(await call('settings'), [1.125, -9.81, flat ? undefined : -2.5, flat ? 17.375 : undefined])
    const section = pg.locator('section').filter({ hasText: 'Física da cena' })
    for (const width of [250, 330]) {
      await pg.locator('.studio').evaluate((el, w) => (el.style.width = w + 'px'), width)
      assert.ok(await section.evaluate((el) => el.scrollWidth <= el.clientWidth), 'Física da cena em ' + width)
    }
    if (process.argv[2]) {
      mkdirSync(process.argv[2], { recursive: true })
      await section.screenshot({ path: process.argv[2] + '/Gravidade-' + mode + '.png', animations: 'disabled' })
    }
    await call('select', 'body')
    await physics.getByText(flat ? 'Rigidbody2D' : 'Rigidbody', { exact: true }).waitFor()
    await fold('Material físico')
    await field('Combinar atrito').selectOption('mean')
    await field('Combinar restituição').selectOption('mean')
    if (!flat) {
      await field('Separar atrito estático').check()
      assert.equal((await call('get')).staticFriction, 0.25)
      await value('Atrito estático', 0.8)
      await value('Atrito', 0.3)
      await field('Separar atrito estático').uncheck()
      assert.equal((await call('get')).staticFriction, undefined)
      await call('back')
      assert.equal((await call('get')).staticFriction, 0.8)
    } else assert.equal(await field('Separar atrito estático').count(), 0)
    await fold('Junta')
    await field('Tipo de junta').selectOption('hinge')
    assert.deepEqual(await call('native'), [flat ? '$HingeJoint2D' : '$HingeJoint'])
    await value('Pivô local X', 0.5)
    await button('Ajustar à posição atual').click()
    assert.deepEqual((await call('get')).joint.anchor.map(Math.round), [1, 3, 0])
    await call('collapse')
    await field('Conectar a').selectOption('base')
    await physics.getByRole('alert').waitFor()
    assert.equal((await call('get')).joint.target, '')
    await call('back')
    await field('Conectar a').selectOption('base')
    const anchor = (await call('get')).joint.anchor
    assert.ok(Math.abs(anchor[0] + 0.5) < 1e-5 && Math.abs(anchor[1] - 4) < 1e-5)
    await call('back')
    assert.equal((await call('get')).joint.target, '')
    await call('forward')
    assert.equal((await call('get')).joint.target, 'base')
    await field('Limitar giro').check()
    await value('Mínimo (°)', -18)
    await value('Máximo (°)', 30)
    await field('Motor').check()
    await value('Velocidade (°/s)', -120)
    await value('Torque máx. (N·m)', 300)
    if (flat) {
      await field('Prender o pivô').uncheck()
      assert.equal(await field('Pivô local X').count(), 0)
      await field('Prender o pivô').check()
    } else {
      await value('Eixo local Z', 0)
      await physics.getByRole('alert').waitFor()
      assert.equal((await call('get')).joint.axis, undefined)
      await value('Eixo local Y', 1)
      await value('Eixo local Z', 0)
      await field('Giro livre').check()
      await field('Mola angular').check()
      await value('Alvo (°)', 60)
      await value('Rigidez angular', 24)
      await value('Amortecimento', 4)
      await field('Compensar a inércia').check()
    }
    await field('Colidir com o alvo').check()
    const c = await call('get')
    assert.equal(c.joint.motorSpeed, -120)
    assert.equal(c.joint.motorTorque, 300)
    assert.equal(c.joint.minAngle, -18)
    assert.equal(c.joint.maxAngle, 30)
    assert.equal(c.joint.connected, true)
    assert.equal(c.frictionCombine, 'mean')
    assert.equal(c.bounceCombine, 'mean')
    if (!flat) {
      assert.deepEqual(c.joint.axis, [0, 1, 0])
      assert.equal(c.joint.springTarget, 60)
      assert.equal(c.joint.springStrength, 24)
      assert.equal(c.joint.springDamper, 4)
      assert.equal(c.joint.useAcceleration, true)
    }
    assert.deepEqual(await call('reopen'), [])
    assert.deepEqual(await call('get'), c)
    await noOverflow()
    await capture('junta-' + mode)
    await field('Tipo de junta').selectOption('spring')
    await value('Rigidez', 60)
    await value('Amortecimento', 2)
    for (const kind of ['rope', 'distance', 'fixed', 'hinge']) {
      await field('Tipo de junta').selectOption(kind)
      assert.equal((await call('get')).joint.kind, kind)
    }
    await field('Conectar a').selectOption('')
    const world = (await call('get')).joint.anchor
    assert.ok(Math.abs(world[0] - 1) < 1e-5 && Math.abs(world[1] - 3) < 1e-5)
    await field('Tipo de junta').selectOption('')
    assert.equal((await call('get')).joint, undefined)
    assert.deepEqual(await call('native'), [])
    await call('back')
    await field('Conectar a').selectOption('base')
    await call('select', 'base')
    await pg.getByRole('button', { name: /Desconecte a junta/ }).waitFor()
    assert.ok(await pg.getByRole('button', { name: /Desconecte a junta/ }).isDisabled())
    if (flat) assert.equal(await button('Gerar malha de colisão').count(), 0)
  }
  const shapes = await call('allShapes')
  assert.deepEqual(await call('rejected'), [true, true, true, true, true, true])
  assert.equal(shapes.box, 12)
  assert.equal(shapes.plane, 2)
  assert.ok(Object.values(shapes).every((x) => x > 0))
  await button('Gerar malha de colisão').click()
  await physics.getByText('MeshCollider', { exact: true }).waitFor()
  const box = (await call('get')).triangleMesh
  assert.equal(box.vertices.length, 8)
  assert.equal(box.indices.length, 36)
  assert.equal(await field('Forma do colisor').count(), 0)
  assert.equal(await field('Tamanho X').count(), 0)
  assert.equal(await field('Tipo de corpo').locator('option').count(), 0)
  await call('shape', 'model')
  await call('unlink')
  await button('Atualizar malha').click()
  await physics.getByRole('alert').waitFor()
  assert.deepEqual((await call('get')).triangleMesh, box)
  await call('back')
  assert.deepEqual((await call('get')).triangleMesh, box)
  await button('Atualizar malha').click()
  await pg.waitForFunction(() => Physical.get().triangleMesh.indices.length === 3)
  const glb = (await call('get')).triangleMesh
  assert.deepEqual(glb, {
    vertices: [
      [2, 3, 0],
      [3, 3, 0],
      [2, 4, 0],
    ],
    indices: [0, 1, 2],
  })
  await call('back')
  assert.deepEqual((await call('get')).triangleMesh, box)
  await call('forward')
  assert.deepEqual(await call('reopen'), [])
  assert.deepEqual((await call('get')).triangleMesh, glb)
  assert.deepEqual(await call('outline'), [[1, -3, 0, 1.5, -1, 0], [-1, 5, 0, 0, 6, 0], 'LineSegments'])
  await noOverflow()
  await capture('malha')
  await button('Remover malha').click()
  await field('Tipo de corpo').selectOption('dynamic')
  assert.equal((await call('get')).type, 'dynamic')
  assert.equal((await call('get')).triangleMesh, undefined)
  check()
  console.log(
    'OK · juntas 2D e 3D, alvo e mundo, motor, batentes, atrito, histórico, malhas GLB e primitivas, contorno e reabertura',
  )
} finally {
  await b.close()
}
