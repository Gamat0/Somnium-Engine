// SPDX-License-Identifier: MIT
// Exercita o Inspetor e o histórico reais, com metadados C# determinísticos e sem carregar a VM.
import assert from 'node:assert/strict'
import { build } from 'esbuild'
import { browser, watch } from './browser.mjs'

const entry = `
import {createRoot} from 'react-dom/client'
import {ScriptComponents} from './editor/csharp-fields'
import {ClickEventAction} from './editor/click-event'
import {componentMenus} from './editor/inspector-actions'
import {useMenus} from './editor/menu'
import {History} from './editor/history'
import {project, entity} from './engine/model'
import {hierarchyDrag} from './editor/hierarchy-ops'
import './editor/base.css'
import './editor/studio.css'
import './editor/navigation.css'
import './editor/inspector.css'
import './editor/csharp.css'

const method = (name, ...parameters) => ({name, parameters})
const nativeMethods = {
  $GameObject: [method('SetActive', 'bool'), method('set_name','string')],
  $Light: [method('set_intensity', 'float')],
}
const types = {
  source: {name:'Limiar', fields:[], nativeMethods, methods:[method('Referencia','GameObject')], events:[
    {name:'aoMudar', parameters:['float'], aliases:['antes'], header:'Sinais', tooltip:'Ao mudar de intensidade'},
    {name:'aoPassar', parameters:['int','bool'], aliases:[]},
    {name:'aoSair', parameters:[], aliases:[]},
  ]},
  sink: {name:'Receptor', fields:[], methods:[
    method('Valor', 'float'), method('Contar','int'), method('Ligar','bool'), method('Nome','string'),
    method('Destino','GameObject'), method('Ambos','int','bool'), method('Incompativel','double'), method('Zerar')
  ]},
}
const part = (script,id) => ({id,script,values:{},enabled:true})
const p = project('Vínculos', '3D')
p.scripts = Object.keys(types).map(id=>({id,name:types[id].name+'.cs',code:''}))
const initial = {target:'lamp',component:'$Light',method:'set_intensity',state:'RuntimeOnly',mode:'dynamic'}
p.scenes[0].entities = [
  entity('Emissor',{id:'owner',components:[{...part('source','source1'),events:{
    antes:[initial], removido:[initial],
    aoSair:[{...initial,target:'lost',mode:'float',argument:.5}]
  }}]}),
  entity('Luz',{id:'lamp',light:{}}),
  entity('Porta',{id:'door',components:[part('sink','a')]}),
  entity('Porta',{id:'door2',components:[part('sink','b')]}),
  entity('Sensor',{id:'pair',components:[part('sink','x'),part('sink','y')]}),
  entity('Cópia',{id:'copy',components:[part('source','source2')]}),
]
const h = new History(p)
h.select('owner')
const root = createRoot(document.getElementById('root'))
const cs = {metadata:(id) => types[id], status:'Compilado', open(){}}
const mutate = (fn,key) => {h.edit(s=>fn(s.entities.find(e=>e.id===h.selected.id)),key); draw()}
function App(){
  const menus = useMenus()
  const actions = componentMenus(h.p,h.scene,h.selected,mutate,menus.popup)
  return <div className="studio" style={{display:'flex',alignItems:'start'}}>
    <div className="inspector property-inspector" style={{width:350,flex:'none'}}>
      <ScriptComponents key={h.selected.id} p={h.p} s={h.scene} e={h.selected} cs={cs} mutate={mutate} menu={actions}/>
    </div>
    <button onClick={()=>{h.undo();draw()}}>Desfazer</button>
    <button onClick={()=>{h.redo();draw()}}>Refazer</button>
    <button draggable onDragStart={(ev)=>ev.dataTransfer.setData(hierarchyDrag,'door')}>Porta</button>
    <button onClick={()=>{h.select('owner');draw()}}>Origem</button>
    <button onClick={()=>{h.select('copy');draw()}}>Cópia</button>
    {menus.element}
  </div>
}
function draw(){ root.render(<App/>) }
window.bindings=()=>h.selected.components[0].events
// Os limites são do projeto e do objeto. O clique pode reutilizar um arquivo
// mesmo quando o projeto atingiu o limite.
window.shortcutCases = () => {
  const files = Array.from({length:512}, (_,i)=>({id:'s'+i,name:'S'+i+'.cs',code:''}))
  files[0] = {id:'s0',name:'eventodeclique.cs',code:'// Código personalizado'}
  function probe(name, scripts, count=0) {
    const e = entity(name,{ui:{type:'button'},components:Array.from({length:count},(_,i)=>part('s0','c'+i))})
    const p = {scripts}
    const edit = fn => {
      fn({entities:[e]},p)
      window.created = {scripts:p.scripts, components:e.components}
    }
    return <div id={name}><ClickEventAction p={p} e={e} edit={edit}/></div>
  }
  root.render(<>
    {probe('reserved',files.slice(0,1))}
    {probe('full',files)}
    {probe('maxparts',files.slice(0,1),64)}
    {probe('reuse',window.created ? [...files.slice(0,511),window.created.scripts[1]] : [])}
  </>)
}
draw()
`

const result = await build({
  stdin: { contents: entry, resolveDir: process.cwd(), loader: 'tsx' },
  outdir: 'build/test-web',
  write: false,
  target: 'es2022',
  bundle: true,
  jsx: 'automatic',
  loader: { '.woff2': 'dataurl', '.lua': 'text', '.cs': 'text', '.hlsl': 'text' },
  define: { 'process.env.NODE_ENV': '"production"' },
})
const content = (ext) => result.outputFiles.find((file) => file.path.endsWith(ext)).text
const app = await browser()
try {
  const page = await app.newPage({ viewport: { width: 1120, height: 800 } })
  const check = watch(page)
  await page.route('http://localhost/**', (route) =>
    route.fulfill({ contentType: 'text/html', body: '<div id="root"></div>' }),
  )
  await page.goto('http://localhost/events')
  await page.addStyleTag({ content: content('.css') })
  await page.addScriptTag({ content: content('.js') })
  const panel = page.locator('.inspector')
  const button = (name) => page.getByRole('button', { name, exact: true })
  const click = (name) => button(name).click()
  const menu = (name) => page.getByRole('menuitem', { name, exact: true })
  const field = (name) => panel.getByLabel(name, { exact: true })
  const data = () => page.evaluate(() => window.bindings())
  const row = async (i = 1) => (await data()).aoMudar[i - 1]
  const choose = async (suffix, group, method) => {
    await click('Função ' + suffix)
    await menu(group).click()
    await menu(method).click()
  }
  await panel.locator('.cs-event').first().waitFor()
  assert.match(await panel.innerText(), /Evento removido indisponível/)
  assert.match(await panel.innerText(), /Objeto ausente · lost/)
  assert.match(await button('Função 1 de Ao Mudar').innerText(), /Light.intensity/)
  const previous = await data()
  await click('Ao Mudar (float)')
  assert.equal(await field('Objeto 1 de Ao Mudar').count(), 0)
  await click('Ao Mudar (float)')
  await click('Adicionar chamada a Ao Mudar')
  assert.ok(!(await data()).antes)
  assert.deepEqual(await row(), previous.antes[0])
  await click('Desfazer')
  assert.deepEqual(await data(), previous)
  await click('Refazer')
  const second = '2 de Ao Mudar'
  await button('Porta').dragTo(field('Objeto ' + second))
  assert.equal((await row(2)).target, 'door')
  await click('Função ' + second)
  await menu('Receptor').click()
  assert.ok(await menu('Dinâmico (float)').isVisible())
  assert.ok(await menu('Parâmetros estáticos').isVisible())
  assert.equal(await menu('Ambos').count(), 0)
  assert.doesNotMatch(await page.locator('.command-menu').last().innerText(), /Incompativel/)
  await menu('Valor').click()
  assert.deepEqual(await row(2), {
    target: 'door',
    component: 'a',
    method: 'Valor',
    mode: 'dynamic',
    state: 'RuntimeOnly',
  })
  await field('Objeto ' + second).selectOption('door2')
  assert.equal((await row(2)).component, 'b')
  await field('Estado ' + second).selectOption('EditorAndRuntime')
  const argument = field('Argumento ' + second)
  for (const [method, mode, value] of [
    ['Valor', 'float', 0.375],
    ['Valor', 'float', 0.000003],
    ['Contar', 'int', 2147483647],
    ['Nome', 'string', 'Vento'],
    ['Ligar', 'bool', true],
    ['Destino', 'GameObject', 'owner'],
  ]) {
    await choose(second, 'Receptor', method + ' (' + mode + ')')
    if (mode === 'bool') await argument.check()
    else if (mode === 'GameObject') await argument.selectOption(value)
    else {
      await argument.fill(String(value))
      await argument.blur()
    }
    assert.equal((await row(2)).argument, value)
    if (mode === 'float') assert.equal(Number(await argument.inputValue()), value)
    assert.equal((await row(2)).state, 'EditorAndRuntime')
  }
  await click('Adicionar chamada a Ao Passar')
  await field('Objeto 1 de Ao Passar').selectOption('pair')
  await choose('1 de Ao Passar', 'Receptor (2)', 'Ambos')
  assert.equal((await data()).aoPassar[0].component, 'y')
  assert.equal((await data()).aoPassar[0].mode, 'dynamic')
  await field('Objeto 1 de Ao Sair').selectOption('lamp')
  await choose('1 de Ao Sair', 'GameObject', 'SetActive (bool)')
  assert.equal((await data()).aoSair[0].component, '$GameObject')
  assert.doesNotMatch(await panel.innerText(), /Objeto ausente/)
  const beforeBatch = await data()
  const listAction = async (label) => {
    await click('Opções de Ao Mudar')
    await menu(label).click()
  }
  await listAction('Copiar chamadas')
  await listAction('Colar no fim')
  assert.deepEqual((await data()).aoMudar, [...beforeBatch.aoMudar, ...beforeBatch.aoMudar])
  await click('Desfazer')
  await listAction('Desligar todas')
  assert.ok((await data()).aoMudar.every((x) => x.state === 'Off'))
  await listAction('Ativar desligadas na partida')
  assert.ok((await data()).aoMudar.every((x) => x.state === 'RuntimeOnly'))
  await click('Desfazer')
  await click('Desfazer')
  await click('Duplicar chamada 1 de Ao Mudar')
  assert.equal((await data()).aoMudar.length, 3)
  assert.deepEqual(await row(1), await row(2))
  await click('Desfazer')
  assert.deepEqual(await data(), beforeBatch)
  await panel.screenshot({ path: 'build/test-web/event-inspector.png', animations: 'disabled' })
  for (const width of [230, 300, 440]) {
    await panel.evaluate((el, w) => {
      el.style.width = w + 'px'
    }, width)
    assert.equal((await panel.boundingBox()).width, width)
    assert.ok(
      await panel.locator('.cs-event').evaluateAll((els) => els.every((e) => e.scrollWidth <= e.clientWidth)),
    )
  }
  const firstList = panel.locator('.cs-event').first()
  await firstList.locator('.cs-listener-grip').first().dragTo(firstList.locator('.cs-listener').last())
  assert.equal((await row()).argument, 'owner')
  await click('Desfazer')
  assert.equal((await row()).target, 'lamp')
  await click('Subir chamada ' + second)
  assert.equal((await row()).argument, 'owner')
  await field('Estado 1 de Ao Mudar').selectOption('Off')
  await click('Descer chamada 1 de Ao Mudar')
  assert.equal((await row(2)).state, 'Off')
  await click('Remover chamada ' + second)
  assert.equal((await data()).aoMudar.length, 1)
  await click('Desfazer')
  assert.equal((await row(2)).argument, 'owner')
  await field('Objeto ' + second).selectOption('owner')
  await choose(second, 'Limiar', 'Referencia (GameObject)')
  await argument.selectOption('owner')
  await field('Objeto 1 de Ao Sair').selectOption('owner')
  const action = async (name) => {
    await click('Opções de Limiar (C#)')
    await menu(name).click()
  }
  const original = await data()
  await action('Copiar valores')
  await click('Cópia')
  await action('Colar valores')
  assert.deepEqual(await row(), original.aoMudar[0])
  assert.deepEqual(await row(2), {
    ...original.aoMudar[1],
    target: 'copy',
    component: 'source2',
    argument: 'copy',
  })
  assert.equal((await data()).aoSair[0].target, 'copy')
  await argument.selectOption('door')
  const edited = await data()
  await action('Redefinir')
  assert.deepEqual(await data(), { removido: original.removido })
  await click('Desfazer')
  assert.deepEqual(await data(), edited)
  await click('Restaurar valores do script')
  assert.deepEqual(await data(), { removido: original.removido })
  await action('Colar valores')
  assert.equal((await row(2)).argument, 'copy')
  await click('Origem')
  assert.deepEqual(await data(), original)
  await field('Objeto ' + second).selectOption('door2')
  await choose(second, 'Receptor', 'Zerar ()')
  assert.equal((await row(2)).mode, 'void')
  assert.equal(await argument.count(), 0)
  await click('Limpar chamadas de Ao Mudar')
  assert.equal((await data()).aoMudar, undefined)
  assert.deepEqual((await data()).removido, previous.removido)
  await click('Desfazer')
  assert.equal((await data()).aoMudar.length, 2)
  await page.evaluate(() => window.shortcutCases())
  assert.ok(await page.locator('#full button').isDisabled())
  assert.ok(await page.locator('#maxparts button').isDisabled())
  await page.locator('#reserved button').click()
  const created = await page.evaluate(() => window.created)
  assert.equal(created.scripts[0].code, '// Código personalizado')
  assert.equal(created.scripts[1].name, 'EventoDeClique2.cs')
  assert.match(created.scripts[1].code, /public class EventoDeClique2 : SomniumBehaviour/)
  await page.evaluate(() => window.shortcutCases())
  await page.locator('#reuse button[title^="Usar"]').click()
  const reused = await page.evaluate(() => window.created)
  assert.equal(reused.scripts.length, 512)
  assert.equal(reused.components[0].script, created.scripts[1].id)
  check()
  console.log('Inspetor web · eventos, argumentos, aliases, referências, histórico e painéis estreitos OK')
} finally {
  await app.close()
}
