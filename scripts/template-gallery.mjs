// SPDX-License-Identifier: MIT
// A galeria fica ao lado dos arquivos do pacote Exemplos. Funciona em file://.
import assert from 'node:assert/strict'
import { buildSync } from 'esbuild'
const notes = {
  tides: [
    'Plataforma',
    'A e D ou setas para andar. Espaço para saltar.',
    'Em Cora, ajuste a tolerância na borda para mudar a janela de salto.',
  ],
  lookout: [
    'Enigma',
    'WASD para andar. Botão direito ou IJKL para olhar. E para interagir e H para pedir uma dica.',
    'Mude a velocidade da ponte no componente MiranteSolar do Astrolábio.',
  ],
  archipelago: [
    'Exploração',
    'WASD para andar. Espaço para pular.',
    'Localize os três cristais e experimente velocidades diferentes no componente Giro.',
  ],
  stars: [
    'Plataforma',
    'A e D para andar. Espaço para saltar.',
    'Aproxime duas plataformas e teste o percurso com um salto mais curto.',
  ],
  doors: [
    'Interação',
    'WASD para andar. E para usar uma porta.',
    'Em Porta livre, abra Eventos e acompanhe a regra que inicia a animação.',
  ],
  orbit: [
    'Arcade',
    'Enter para iniciar. A e D para pilotar. Espaço ou F para disparar.',
    'Veja como o script Ondas organiza a chegada das sondas.',
  ],
  boreal: [
    'Aventura',
    'WASD para andar. Botão direito ou IJKL para mirar. E para usar um painel.',
    'Encontre os dois registros opcionais e modifique as mensagens.',
  ],
  prism: [
    'Primeiros passos',
    'WASD ou setas para andar. Espaço para saltar.',
    'Selecione 01_Bloco_Verde e pressione F. Mova o bloco e refaça o caminho.',
  ],
}
export function gallery(examples, win, version) {
  const { templates, looks } = JSON.parse(win['Library/catalog.json'])
  const models = templates
    .filter((t) => Object.hasOwn(notes, t.key))
    .map(({ key, mode, name, description }) => {
      const shots = looks.map(({ key: look, profile }) => {
        const image = key + (profile ? '-' + look : '') + '.png'
        const png = win['Library/' + image]
        assert.ok(png?.length > 1000, image)
        examples['Capas/' + image] = png
        return 'Capas/' + image
      })
      assert.ok(examples['Jogos/' + name + '.html'] && examples['Projetos/' + name + '.somnium'])
      return {
        key,
        mode,
        name,
        description,
        shots,
        notes: notes[key],
        project: examples['Projetos/' + name + '.somnium'].toString('base64'),
        ide: examples['IDE/' + name + '.zip']?.toString('base64'),
      }
    })
  assert.equal(models.length, 8)
  assert.equal(looks.length, 4)
  assert.equal(models.filter((t) => t.ide).length, 7)
  // No protocolo file: o navegador pode abrir um arquivo local em vez de baixá-lo.
  // A cópia portátil usa o mesmo código de aplicação do estilo que o Hub.
  const worker = buildSync({
    stdin: {
      contents: "export {applyTemplateLook} from './editor/template-looks'",
      resolveDir: process.cwd(),
    },
    bundle: true,
    write: false,
    minify: true,
    globalName: 'SomniumGallery',
    platform: 'browser',
  }).outputFiles[0].text
  assert.ok(!worker.toLowerCase().includes('</script'))
  const data = JSON.stringify({
    models,
    styles: looks.map((l) => l.name),
    presets: looks.map((l) => l.key),
  }).replaceAll('<', '\\u003c')
  // Em file:// vários navegadores ignoram download para um caminho vizinho.
  // Convertemos em Blob sob demanda, sem exigir servidor ou acesso à rede.
  const studyFiles = []
  const studyDownload = (path, label) => {
    const id = 'study-file-' + studyFiles.length
    const name = path.slice(path.lastIndexOf('/') + 1)
    studyFiles.push([id, name, Buffer.from(examples[path]).toString('base64')])
    return '<a id="' + id + '" download="' + name + '" href="' + path + '">' + label + '</a>'
  }
  const studies = [
    ['pendulum', 'Oficina de luz e movimento', 'Dobradiças e sombras', 'Use Espaço para desligar o motor. Compare o pêndulo com a mola. L muda a borda das sombras e S alterna a intensidade.'],
    ['cais', 'Luzes do Cais', 'Iluminação 2D', 'Use 1 para ajustar o luar, 2 para as lanternas e 3 para a luz do mastro. Observe o facho sobre a vela.'],
    ['skybox', 'Farol da Enseada', 'Luz e Skybox', 'Use 1 a 4 para mudar o horário. Espaço pausa o ciclo e as setas movem o sol.'],
    ['pipelines', 'Laboratório de luz', 'Materiais e câmeras', 'Alterne entre os perfis com 1, 2 e 3. Use 4 para explorar os passes de tela.'],
    ['impact', 'Laboratório de impactos', 'Física', 'Lance três cápsulas com Espaço e compare a trajetória de cada uma. R reinicia.'],
    ['torque', 'Bancada de torque', 'Física angular', 'Aplique um impulso com Espaço. Use V para inverter o giro, B para frear e I para trocar a interpolação.'],
    ['duet', 'Faróis do Céu', 'Cooperação', 'Dividam o teclado com WASD e as setas para acender os dois faróis.'],
    ['forest', 'Bosque das Lanternas', 'Cenas aditivas', 'Explore três cenas interligadas. Use L para controlar as lanternas.'],
    ['hangar', 'Hangar do Lume', 'Animação e FBX', 'Gire o robô com A e D, suba com W e acene com Espaço.'],
    ['observatory', 'Observatório e Vagalumes', 'Importação de cenas', 'Abra a cena 3D ou voe entre as oito luzes do cenário 2D.'],
  ].map(([key, name, theme, controls]) => {
    const cover = 'Capas/' + key + '.png'
    examples[cover] ??= win['Library/' + key + '.png']
    const project = 'Projetos/' + name + '.somnium'
    const code = 'IDE/' + name + '.zip'
    assert.ok(examples[cover]?.length && examples[project]?.length)
    const scenes = key === 'observatory' ? [['Observatório', 'Jogar 3D'], ['Vagalumes', 'Jogar 2D']] : [[name, 'Jogar']]
    const play = scenes.map(([title, label]) => {
      const path = 'Estudos/' + title + '.html'
      assert.ok(examples[path]?.length)
      return '<a target="_blank" rel="noopener" href="' + path + '">' + label + '</a>'
    }).join('')
    return '<article data-study="' + key + '"><img alt="" loading="lazy" src="' + cover + '">' +
      '<div><small>' + theme + '</small><h3>' + name + '</h3><p>' + controls + '</p>' +
      '<nav aria-label="' + name + '">' + play + studyDownload(project, 'Projeto') +
      (examples[code] ? studyDownload(code, 'Fontes C#') : '') + '</nav></div></article>'
  }).join('')
  examples['Capas/somnium.png'] = win['Library/mark-small.png']
  examples['index.html'] = Buffer.from(`<!doctype html>
<html lang="pt-BR"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="color-scheme" content="dark"><title>Modelos jogáveis · Somnium ${version}</title>
<link rel="icon" href="Capas/somnium.png">
<style>
*{box-sizing:border-box}body{margin:0;background:#101216;color:#f4f5f9;font:15px/1.52 system-ui,"Segoe UI",sans-serif}
header,main,footer{max-width:1320px;margin:auto;padding-inline:clamp(16px,4vw,56px)}
header,footer,.brand,.buttons,.bar,.actions{display:flex;align-items:center;gap:12px}
header,footer{justify-content:space-between}header{height:76px}header img{width:34px;height:34px}
.brand{font-size:19px;letter-spacing:-.6px;font-weight:650}.dim,footer,header small{color:#abb1bc;font-size:13px}
main{padding-block:20px}.hero{display:grid;grid-template-columns:minmax(0,1.85fr) minmax(302px,1fr);align-items:start;gap:clamp(24px,3.4vw,52px)}
#frame{position:relative;aspect-ratio:16/9;isolation:isolate;overflow:hidden;border-radius:12px;background:#090a0c;box-shadow:0 12px 32px #0003}
#frame img{position:absolute;width:100%;inset:0;pointer-events:none}#before{clip-path:inset(0 calc(100% - var(--cut)) 0 0)}
#divide{pointer-events:none;position:absolute;inset:0 auto 0 var(--cut);width:2px;background:#fff;box-shadow:0 0 3px #0007}
#divide:after{content:'‹ ›';position:absolute;left:1px;top:50%;transform:translate(-50%,-50%);background:white;color:#101216;width:34px;height:34px;line-height:31px;border-radius:50%;text-align:center;letter-spacing:1px;font-size:20px;font-weight:700}
#split{position:absolute;inset:0;width:100%;height:100%;margin:0;cursor:ew-resize;opacity:0}
#frame:focus-within,:focus-visible{outline:3px solid #a7dfff;outline-offset:4px}
#compare{position:absolute;inset:0}#compare span{position:absolute;top:12px;left:12px;padding:3px 10px;background:#080d15dc;border-radius:6px;font-size:12px}
#compare span+span{left:auto;right:12px}
#type{color:#8ddad8;text-transform:uppercase;letter-spacing:1.8px;font-size:12px;font-weight:650}
h1{margin:9px 0 14px;font-size:clamp(30px,3.4vw,52px);line-height:1.04;letter-spacing:-1.8px;text-wrap:balance}p{color:#c6cbd4;margin:10px 0}
#description{font-size:17px}button,a{font:inherit;color:inherit}a{text-decoration:none}button{background:none;cursor:pointer;border:0}
.actions,.buttons,.bar{flex-wrap:wrap;gap:8px}.actions{margin-block:23px}.actions a,.buttons button,.bar>button{padding:9px 14px;font-size:14px;background:#262a33;border-radius:7px;font-weight:550}
a.primary{background:#b1e6dd;color:#102123;font-weight:700}a:hover,button:hover{filter:brightness(1.17)}
a[hidden]{display:none}article b{font-size:13px}article p+ b{display:block;margin-top:21px}
.bar{justify-content:space-between;margin-top:15px}.buttons button{padding:7px 11px;border:1px solid transparent}
.buttons [aria-pressed=true],.bar>button[aria-pressed=true]{background:#20383c;color:#a4e7e2;border-color:#589c9a}
.buttons button:before{content:'';display:inline-block;width:10px;height:10px;border-radius:50%;margin-right:7px;background:var(--color)}
.bar>button{font-size:13px;background:transparent;color:#b8ccd4}.bar>button:disabled{opacity:.5;cursor:default}
h2{font-size:20px;letter-spacing:-.4px;margin:32px 0 15px}#catalog{display:grid;grid-template-columns:repeat(4,1fr);gap:18px}
#catalog button{min-width:0;padding:0 0 11px;text-align:left;background:#1a1e25;overflow:hidden;border-radius:9px;border:1px solid #30363e}
#catalog button[aria-pressed=true]{border-color:#8edcd5;box-shadow:0 0 0 1px #8edcd5}
#catalog img{display:block;width:100%;aspect-ratio:16/9;object-fit:cover;margin-bottom:10px}
#catalog strong,#catalog small{margin-inline:13px;display:block}#catalog small{color:#aeb8c6;margin-top:2px}
#studies{display:grid;gap:18px;grid-template-columns:repeat(4,minmax(0,1fr))}
#studies article{display:flex;flex-direction:column;background:#1a1e25;border:1px solid #30363e;border-radius:9px;overflow:hidden}
#studies img{display:block;width:100%;aspect-ratio:16/9;object-fit:cover}
#studies article>div{display:flex;flex:1;flex-direction:column;padding:13px 15px 15px}
#studies small{color:#a4e7e2;font-size:12px;font-weight:600}#studies h3{font-size:17px;line-height:1.2;margin:5px 0 0}
#studies p{font-size:14px;margin:9px 0 16px}#studies nav{display:flex;gap:6px;flex-wrap:wrap;margin-top:auto}
#studies a{border-radius:5px;background:#303641;padding:6px 10px;font-size:13px;font-weight:600}
#studies a[target]{background:#b1e6dd;color:#102123}
#signals{display:flex;flex-wrap:wrap;gap:16px;align-items:center;margin-top:18px;padding:20px;border-radius:10px;border:1px solid #35454a;background:#19252a}
#signals .actions,#signals h3{margin:0}#signals p{margin:4px 0 0;font-size:14px}
#signals>div:first-of-type{flex:1 1 310px}#signals .actions a:not(.primary){background:#34404b}
#signals svg{flex:none}
@media(max-width:1080px){#studies{grid-template-columns:repeat(2,minmax(0,1fr))}}
@media(max-width:550px){#studies{grid-template-columns:minmax(0,1fr)}#signals .actions a{padding:8px 11px}}
footer{margin-block:20px 40px;flex-wrap:wrap}footer a{text-decoration:underline}footer span{margin-right:auto}
@media(max-width:860px){.hero{grid-template-columns:1fr}#catalog{grid-template-columns:repeat(2,1fr);gap:12px}header{height:58px}.bar{gap:3px}.actions{margin:14px 0}.buttons{gap:4px}.buttons button{font-size:13px;padding:7px 8px}h1{letter-spacing:-1px}.dim{margin-bottom:0}.brand{gap:4px}.actions a{padding-inline:11px}}
@media(max-width:390px){.buttons button:before{display:none}#catalog strong,#catalog small{margin-inline:8px}.actions a{font-size:13px;padding-inline:9px}}
</style></head><body>
<header><div class="brand"><img src="Capas/somnium.png" alt="">Somnium</div><small>Modelos jogáveis &nbsp; / &nbsp; ${version}</small></header>
<main>
<div class="hero" id="inicio">
<section aria-label="Prévia dos estilos">
<div id="frame"><img id="after" width="832" alt=""><div id="compare" hidden><img id="before" alt=""><span>Original</span><span id="look"></span><i id="divide"></i><input type="range" id="split" min="0" max="100" value="50" aria-label="Parte da imagem com estilo original"></div></div>
<div class="bar"><div class="buttons" id="styles" role="group" aria-label="Estilo da prévia"></div><button type="button" id="toggle" aria-pressed="false">Comparar</button></div>
<p class="dim" id="help"></p>
</section>
<article aria-live="polite">
<div id="type"></div><h1 id="title"></h1><p id="description"></p>
<div class="actions"><a class="primary" id="play" target="_blank" rel="noopener">Jogar</a><a id="project" download>Projeto .somnium</a><a id="code" download>Fontes C#</a></div>
<b>Controles</b><p id="keys"></p><b>Experimento no editor</b><p id="try"></p>
</article></div>
<h2>Escolha um modelo</h2><div id="catalog" role="group" aria-label="Jogos"></div>
<h2 id="aprender">Estudos guiados</h2><div id="studies" aria-labelledby="aprender">${studies}</div>
<section id="signals" aria-labelledby="events-heading">
<svg width="80" height="38" viewBox="0 0 80 38" aria-hidden="true" fill="none">
<path d="M12 19H68" stroke="#8b9da8" stroke-width="2"/>
<g stroke-width="2"><circle cx="12" cy="19" r="10" fill="#503724" stroke="#ffb55f"/><circle cx="40" cy="19" r="10" fill="#194747" stroke="#5ee5d6"/><circle cx="68" cy="19" r="10" fill="#43345f" stroke="#c8a4ff"/></g>
<circle cx="12" cy="19" r="4" fill="#ffb55f"/><circle cx="40" cy="19" r="4" fill="#5ee5d6"/><circle cx="68" cy="19" r="4" fill="#c8a4ff"/></svg>
<div><h3 id="events-heading">Eventos no Inspetor</h3><p>Alterne as três luzes e envie um pulso. No editor, selecione Botão Âmbar para ver as chamadas de aoAlternar.</p></div>
<nav class="actions" aria-label="Eventos no Inspetor"><a class="primary" target="_blank" rel="noopener" href="Estudos/Eventos no Inspetor.html">Jogar</a>
${studyDownload('Projetos/Eventos no Inspetor.somnium', 'Projeto')}${studyDownload('IDE/Eventos no Inspetor.zip', 'Fontes C#')}</nav>
</section>
</main><footer><span>Abra o projeto no Hub com Ctrl + O. Extraia as fontes para editar no .NET 10.</span><a href="LEIA-ME.txt">Guia dos estudos</a><a href="Licencas.txt">Licenças</a></footer>
<script>
${worker}
const {models,styles,presets}=${data}
const by=id=>document.getElementById(id)
let index=Math.max(0,models.findIndex(m=>m.key===location.hash.slice(1))),style=0,comparing=false
function unpack(value){
  const raw=atob(value), out=new Uint8Array(raw.length)
  for(let i=0;i<raw.length;i++)out[i]=raw.charCodeAt(i)
  return out
}
function prepare(id,name,content){
  const link=by(id)
  if(link.href.startsWith('blob:'))URL.revokeObjectURL(link.href)
  if(content){
    link.href=URL.createObjectURL(new Blob([content],{type:'application/octet-stream'}))
    link.download=name
  }else link.removeAttribute('href')
  link.hidden=!content
}
for (const [id, name, bytes] of ${JSON.stringify(studyFiles)}) {
  by(id).addEventListener('click', () => prepare(id, name, unpack(bytes)), {once:true})
}
let prepared=-1
function render(){
  const t=models[index]
  by('after').src=t.shots[style]
  by('after').alt=t.name+' · '+styles[style]
  by('before').src=t.shots[0]
  by('look').textContent=styles[style]
  by('compare').hidden=!comparing
  by('toggle').disabled=!style
  by('toggle').setAttribute('aria-pressed',String(comparing))
  by('toggle').textContent=comparing?'Fechar comparação':'Comparar'
  by('help').textContent=comparing?'Arraste a divisão ou use as setas. O jogo e a cópia editável usam o estilo selecionado.':style?'Jogue ou salve uma cópia com '+styles[style]+'. Para voltar às cores do modelo, escolha Original.':'Escolha um estilo para comparar com a arte original. As prévias foram renderizadas em Direct3D 12.'
  by('type').textContent=t.mode+'  /  '+t.notes[0]
  by('title').textContent=t.name
  by('description').textContent=t.description
  by('keys').textContent=t.notes[1]
  by('try').textContent=t.notes[2]
  by('play').textContent=style?'Jogar com '+styles[style]:'Jogar'
  by('play').href='Jogos/'+encodeURIComponent(t.name)+'.html'+(style?'#estilo='+presets[style]:'')
  if(prepared!==index*4+style){
    const raw=unpack(t.project)
    const name=t.name+(style?' - '+styles[style]:'')
    const payload=style?JSON.stringify(SomniumGallery.applyTemplateLook(JSON.parse(new TextDecoder().decode(raw)),presets[style]),null,2):raw
    prepare('project',name+'.somnium',payload)
    prepare('code',t.name+'.zip',t.ide?unpack(t.ide):null)
    prepared=index*4+style
  }
  by('project').textContent=style?'Salvar com '+styles[style]:'Projeto .somnium'
  Array.from(by('styles').children).forEach((b,i)=>b.setAttribute('aria-pressed',String(style===i)))
  Array.from(by('catalog').children).forEach((b,i)=>b.setAttribute('aria-pressed',String(index===i)))
}
function slide(){
  by('frame').style.setProperty('--cut',by('split').value+'%')
  by('split').setAttribute('aria-valuetext',by('split').value+'% original')
}
by('split').oninput=slide
by('toggle').onclick=()=>{comparing=!comparing;render();if(comparing)by('split').focus({preventScroll:true})}
styles.forEach((name,i)=>{
  const b=document.createElement('button')
  b.textContent=name
  b.style.setProperty('--color',['#b1e6dd','#fdb979','#91b9ff','#aaaeb8'][i])
  b.onclick=()=>{style=i;if(i===0)comparing=false;render()}
  by('styles').append(b)
})
models.forEach((m,i)=>{
  const b=document.createElement('button'),img=document.createElement('img'),a=document.createElement('strong'),s=document.createElement('small')
  img.src=m.shots[0];img.alt=''
  a.textContent=m.name;s.textContent=m.mode+' · '+m.notes[0]
  b.append(img,a,s);by('catalog').append(b)
  b.onclick=()=>{
    index=i;render()
    if(by('frame').getBoundingClientRect().top<0)by('inicio').scrollIntoView({block:'start'})
  }
})
slide();render()
</script></body></html>`)
}
