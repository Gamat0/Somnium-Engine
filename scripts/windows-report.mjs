// SPDX-License-Identifier: MIT
// Gera uma página local de evidências após o teste completo do editor e dos Players.
import { existsSync, readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import { createHash } from 'node:crypto'
import assert from 'node:assert/strict'
import { evidence } from './windows-gallery.mjs'
const [, , root, software, toolFolder] = process.argv
const load = (dir) => JSON.parse(readFileSync(join(dir, 'result.json')))
const report = load(root)
const hubFile = join(root, 'Hub', 'hub.json')
const hub = existsSync(hubFile) ? JSON.parse(readFileSync(hubFile)) : null
if (hub) {
  assert.equal(hub.passed, hub.checks.length)
  assert.ok(hub.passed >= 12)
  assert.equal(new Set([hub.hub, ...hub.editors]).size, 3)
}
const warp = software ? load(software) : null
const esc = (s) => String(s).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;')
const hash = (name, folder = root) =>
  createHash('sha256')
    .update(readFileSync(join(folder, name)))
    .digest('hex')
    .toUpperCase()
assert.equal(report.api, 'Direct3D 12')
assert.equal(report.kernel, 'C++ x64')
assert.equal(report.games.length, 8)
assert.equal(new Set(report.games.map((g) => g.key)).size, 8)
const extra = evidence(root, software, toolFolder)
const playable = [
  ['Prisma.html', 'Jogar Prisma'],
  ['Web-Hangar.html', 'Acenar com o Lume'],
]
  .filter(([file]) => existsSync(join(root, file)))
  .map(([file, label]) => '<a href="' + file + '">' + label + '</a>')
  .join('')
assert.ok(report.timerAndKeyboard && report.resizePauseRestart)
if (warp) {
  assert.ok(
    warp.adapter.startsWith('WARP') &&
      warp.timerAndKeyboard &&
      warp.resizePauseRestart &&
      warp.kernel === report.kernel,
  )
  assert.equal(warp.api, report.api)
  assert.equal(warp.games.length, report.games.length)
}
let sections = ''
for (const game of report.games) {
  const key = game.key
  assert.match(key, /^(boreal|stars|archipelago|orbit|doors|prism|lookout|tides)$/)
  const build = load(join(root, 'Player', key))
  assert.ok(build.kernel === report.kernel && build.api === report.api && build.adapter === report.adapter)
  const exported = build.games[0]
  assert.equal(exported.framesRendered, game.framesRendered)
  assert.equal(game.status, 'won')
  assert.equal(exported.status, 'won')
  const softwareGame = warp?.games.find((g) => g.key === key)
  if (warp) assert.equal(softwareGame?.status, 'won')
  let figures = ''
  for (const [file, title, field] of [
    ['inicio', 'Início', 'beginSHA256'],
    ['jogo', 'Em jogo', 'playSHA256'],
    ['vitoria', 'Vitória', 'winSHA256'],
  ]) {
    const uri = key + '-' + file + '.png'
    assert.equal(hash(uri), game[field])
    if (softwareGame) assert.equal(hash(uri, software), softwareGame[field])
    assert.equal(hash('Player/' + key + '/' + uri), game[field])
    assert.equal(game[field], exported[field])
    figures +=
      '<figure><a href="' +
      uri +
      '"><img loading="lazy" src="' +
      uri +
      '" alt="' +
      title +
      '"></a><figcaption>' +
      title +
      ' · <a href="Player/' +
      key +
      '/' +
      uri +
      '">Ver no executável</a></figcaption></figure>'
  }
  sections +=
    '<section><header><h2>' +
    esc(game.name) +
    '</h2><b>Vitória</b></header><p>' +
    esc(game.scenes) +
    ' &nbsp; / &nbsp; ' +
    game.framesRendered +
    ' quadros do percurso &nbsp; / &nbsp; Até ' +
    game.trianglesMax.toLocaleString('pt-BR') +
    ' triângulos por quadro</p><div>' +
    figures +
    '</div></section>'
}
writeFileSync(
  join(root, 'index.html'),
  `<!doctype html><html lang="pt-BR"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Somnium ${extra.version} · Verificação do editor</title>
<style>
*{box-sizing:border-box}html{scroll-padding-top:24px;color-scheme:dark}
body{margin:0;background:#141619;color:#e9edf3;font:15px/1.55 "Segoe UI",system-ui,sans-serif}
main{max-width:1430px;padding:0 5% 62px;margin:auto}
a{color:#89dff1;text-decoration:none}a:hover,a:focus-visible{color:white;text-decoration:underline}
small{font-weight:650;letter-spacing:.14em;color:#7eeaf2}
h1,h2,h3,p,figure{margin:0}h1{font-size:clamp(32px,4vw,64px);letter-spacing:-.045em;line-height:1.06;margin:14px 0 20px}
h2{font-size:clamp(22px,2.1vw,31px);letter-spacing:-.025em;margin-bottom:7px}
p,figcaption,span,li{color:#b9c4d1}p{max-width:860px}b{color:#83efc5;font-weight:600}
nav{display:flex;align-items:center;flex-wrap:wrap;gap:11px 25px;margin:20px 0}
nav.top{justify-content:space-between;padding:18px 0;margin:0;border-bottom:1px solid #383e47}
.top a:first-child{margin-right:auto;font-size:20px;font-weight:700;color:#fff}
section{padding:26px 0 34px;border-top:1px solid #373c45}
header{display:flex;align-items:baseline;justify-content:space-between;gap:10px}
section div,.numbers{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:18px;margin-top:20px}
img{display:block;width:100%;height:auto;aspect-ratio:16/9;background:#0e1014;object-fit:contain}
figure img{border-radius:5px;border:1px solid #393f49;transition:border-color .1s}
figure a:hover img{border-color:#8adcec}
figcaption{margin-top:5px;font-size:14px}
.hero{display:grid;grid-template-columns: .86fr 1.24fr;align-items:center;gap:4.5%;padding:46px 0 38px}
.hero img{aspect-ratio:auto;border-radius:5px;box-shadow:0 18px 30px #06080775}
.hero nav a:first-child{background:#86e1ed;color:#111923;padding:7px 15px;border-radius:4px;font-weight:600}
.numbers{margin:0 0 32px;grid-template-columns:repeat(auto-fit,minmax(155px,1fr))}
.numbers div{display:flex;flex-direction:column;border-left:2px solid #577d88;padding:0 17px;gap:2px}
.numbers strong{font-weight:600;font-size:28px}
.gallery{gap:25px 16px}
#comparar{--cut:50%;padding:clamp(12px,2vw,23px);border-radius:10px;background:#1b212b;border:1px solid #333d4a;max-width:986px;margin:28px auto 38px}
#comparar label:first-child{font-size:18px;font-weight:600;letter-spacing:-.02em;margin-right:20px}
#comparar select{max-width:100%;margin:6px 0 16px;color:#e7f3ff;background:#11171f;border:1px solid #536678;border-radius:5px;font:inherit;padding:8px}
#comparar figure{position:relative;overflow:hidden;border-radius:6px}
#comparar img{border:0;border-radius:0}
#comparar img+img{position:absolute;inset:0;clip-path:inset(0 0 0 var(--cut))}
#comparar strong{position:absolute;top:9px;left:9px;background:#0c1521dd;padding:4px 10px;border-radius:4px;font-size:13px}
#comparar strong+strong{left:auto;right:9px}
#comparar figure::after{content:"";position:absolute;left:var(--cut);inset-block:0;border-left:2px solid #92f2cf;box-shadow:0 0 4px #0007}
#comparar input{display:block;width:100%;margin:5px 0 12px;accent-color:#83efc5;cursor:ew-resize}
#comparar label[for="divisao"]{display:block;margin:10px 0 3px;color:#b9c4d1;font-size:14px}
.gallery img{aspect-ratio:1.69}
details{padding:10px 0;border-bottom:1px solid #363b43}summary{cursor:pointer;line-height:1.7}
summary:hover{color:#8adcec}summary b{float:right;margin-left:12px}
details p{margin:10px 0}details nav{margin:10px 0 0;gap:6px 17px;font-size:14px}
details ol{columns:2;gap:36px}li{break-inside:avoid;margin-bottom:7px}
code{overflow-wrap:anywhere;color:#bccde0}
footer{border-top:1px solid #383e47;color:#9aafc6;padding-top:23px}
@media(max-width:900px){.hero{grid-template-columns:1fr;gap:22px}.gallery{grid-template-columns:repeat(2,minmax(0,1fr))}}
@media(max-width:690px){body{font-size:14px}main{padding:0 4% 30px}.top a:first-child{width:100%}
nav.top{gap:10px 17px;justify-content:flex-start}section div,.gallery{grid-template-columns:1fr}
.numbers{grid-template-columns:1fr 1fr}.numbers strong{font-size:23px}.numbers div{padding-left:10px}
.numbers span{font-size:12px}details ol{columns:1}summary b{float:none;font-size:13px}.hero{padding:28px 0}}
</style></head><body><main>
<nav class="top"><a href="#inicio">Somnium <small>${extra.version}</small></a><a href="#jogos">Jogos</a>${extra.studies ? '<a href="#estudos">Multiplayer e laboratórios</a>' : ''}<a href="#ferramentas">Editor</a><a href="#provas">Verificações</a><a href="#projetos">Arquivos</a></nav>
<div class="hero" id="inicio"><article><small>DIRECT3D 12 &nbsp; / &nbsp; WINDOWS X64</small>
<h1>Oito jogos<br>do Hub ao Player</h1>
<p>Os oito percursos chegaram à vitória no editor e em cada Jogar.exe na ${esc(report.adapter)}. Todos os pares de capturas tiveram o mesmo SHA-256.</p>
<nav>${playable || '<a href="#jogos">Ver partidas</a>'}<a href="${hub ? '#hub' : 'hub.png'}">Ver o Hub</a></nav>
</article><a href="editor-prisma.png"><img src="editor-prisma.png" alt="Cena Prisma no editor da Somnium"></a></div>
<div class="numbers"><div><strong>8 / 8</strong><span>Percursos completos</span></div><div><strong>24 / 24</strong><span>Imagens idênticas</span></div>
<div><strong>${extra.passed}</strong><span>Verificações no editor</span></div>
${extra.tools ? '<div><strong>' + extra.tools + '</strong><span>Grupos de testes</span></div>' : ''}
</div>
${
  hub
    ? `<section id="hub"><small>WINDOWS &nbsp; / &nbsp; HUB</small>
<h2>Do Hub ao editor</h2>
<p>O Hub abriu um arquivo portátil e um projeto em pasta em processos independentes. Selecionar o primeiro projeto novamente restaurou a janela minimizada. Ao fechar o Hub, o segundo projeto continuou aberto. O assistente criou um estudo em outra janela. O teste também moveu dois projetos para a lixeira e conferiu os arquivos restaurados byte a byte.</p>
<div>${[
        ['hub-biblioteca', 'Grade de projetos e favoritos'],
        ['hub-lista', 'Lista e ordenação'],
        ['hub-criar', 'Novo projeto'],
        ['hub-modelos', 'Modelos e exemplos'],
        ['hub-aprender', 'Estudos guiados'],
        ['hub-lixeira', 'Lixeira e restauração'],
        ['hub-editores', 'Instalações locais'],
        ['hub-preferencias', 'Preferências do Hub'],
        ['hub-compacto', 'Assistente compacto e nome em uso'],
        ['primeiro-editor', 'Um projeto aberto'],
        ['dois-editores', 'Duas janelas de edição'],
        ['editor-fechado', 'Após fechar o primeiro editor'],
      ]
        .map(
          ([name, title]) =>
            `<figure><a href="Hub/${name}.png"><img loading="lazy" src="Hub/${name}.png" alt="${title}"></a><figcaption>${title}</figcaption></figure>`,
        )
        .join('')}</div>
<nav><a href="Hub/hub.json">${hub.passed} verificações do Hub</a><a href="Hub/hub-bem-vindo.png">Primeiro acesso</a><a href="editor-modelos.png">Meus modelos</a></nav></section>`
    : ''
}
<section id="jogos"><small>01 &nbsp; / &nbsp; PARTIDAS</small><h2>Do início à vitória</h2>
<p>O teste envia entradas a 60 passos de simulação por segundo e captura quadros selecionados em 1280 × 720. A contagem abaixo indica os quadros desenhados durante cada teste. Rota das Estrelas também passou por redimensionamento, pausa, reinício e movimentação pelo teclado com o relógio ativo.</p>
<p>${warp ? 'Repetimos os oito percursos em software com ' + esc(warp.adapter) + '.' : ''}</p>
<nav><a href="result.json">Resultados em JSON</a><a href="editor-stars.png">Cena 2D</a><a href="editor-archipelago.png">Cena 3D</a></nav></section>
${sections}${extra.studies}${extra.gallery}${extra.results}
<section id="projetos"><h2>Projetos e exportações</h2>
<p>Abra os arquivos .somnium no editor. Os arquivos HTML são jogos independentes para o navegador. Extraia o ZIP completo para abrir o executável do Windows.</p>
<nav>${extra.examples}</nav></section>
<footer>Somnium Engine ${extra.version} &nbsp; / &nbsp; ${esc(report.kernel)} &nbsp; · &nbsp; C# em ${esc(report.managedRuntime)} &nbsp; · &nbsp; HLSL &nbsp; · &nbsp; Licença MIT</footer>
</main></body></html>`,
)
console.log('Relatório validado em ' + root)
