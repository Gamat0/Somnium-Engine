// SPDX-License-Identifier: MIT
// O guia funciona direto na pasta extraída e usa os mesmos SVG entregues ao artista.
export function guide(previews) {
  return `<!doctype html>
<html lang="pt-BR">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Somnium Engine · Guia de marca</title>
<link rel="icon" href="Icones/favicon.svg">
<style>
*{box-sizing:border-box}
:root{font:16px/1.5 "Segoe UI",Arial,sans-serif;background:#f7f7f4;color:#0b1021;--line:#d1d5df;--blue:#244fc1}
body{margin:0}
header,main{width:min(92%,1420px);margin-inline:auto}
header{height:76px;display:flex;align-items:center;gap:14px;border-bottom:1px solid var(--line)}
header img{width:35px}header strong{font-size:18px;letter-spacing:-.6px}
header span{margin-left:auto;font-size:13px;color:#49516a}
main{padding:32px 0 46px}
h1,h2,h3,p{margin:0}h1{font-size:clamp(30px,3.5vw,52px);font-weight:650;line-height:1.12;letter-spacing:-.05em} h2{font-size:24px;font-weight:600;letter-spacing:-.04em}
p{color:#465066;max-width:64ch;font-size:15px}
.top{display:flex;align-items:end;justify-content:space-between;gap:20px;margin-bottom:24px}
.top p{max-width:46ch}
.hero{display:grid;grid-template-columns:minmax(0,1fr) clamp(270px,25vw,348px);border:1px solid #cfd3db;overflow:hidden;border-radius:12px;background:white}
figure{margin:0;position:relative;min-height:440px;display:grid;place-items:center;background:#0b1021;overflow:hidden}
figure img{width:80%;height:auto;display:block;position:absolute;max-height:76%;object-fit:contain;user-select:none}
figure img.vertical{width:62%}
figure img.symbol{width:36%;max-height:60%}
figcaption{position:absolute;bottom:16px;left:22px;font:12px Consolas,monospace;letter-spacing:.03em;opacity:.85}
aside{padding:22px 24px;display:flex;flex-direction:column;gap:21px;border-left:1px solid var(--line)}
fieldset{padding:0;margin:0;border:0;min-width:0}legend{font-weight:650;font-size:14px;margin-bottom:9px;padding:0}
button,a{font:inherit;color:inherit;text-decoration:none;cursor:pointer}
button{background:transparent;border:none}
button:focus-visible,a:focus-visible{outline:3px solid #2a76e9;outline-offset:3px}
#style{display:flex;border:1px solid var(--line);border-radius:6px;overflow:hidden;gap:1px;background:var(--line)}
#style button{background:#fff;font-size:13px;flex:1;padding:8px 4px}#style button[aria-pressed=true]{color:white;background:#11182d}
#style button:not([aria-pressed=true]):hover{background:#f0f3f9}
#colors{display:grid;gap:4px}
#colors button{display:flex;gap:10px;align-items:center;border:1px solid transparent;padding:7px 9px;border-radius:5px;text-align:left;font-size:14px}
#colors button[aria-pressed=true]{border-color:#426bdc;background:#f5f8ff;color:#193eaa}
#colors button[aria-pressed=true]:after{content:'✓';margin-left:auto}
#colors button:hover{background:#eff2fa}#colors i{width:22px;height:22px;border-radius:50%;border:1px solid #0002}
.actions{display:flex;gap:9px}
.actions a{flex:1;border-radius:6px;display:flex;justify-content:center;align-items:center;gap:7px;border:1px solid #bcc3d1;line-height:40px;font-size:14px;font-weight:600}
.actions a:first-child{background:#244fc1;border-color:#244fc1;color:white}
.actions a:hover{box-shadow:0 0 0 2px #87bfff}
small{color:#4a5667;font-size:12px;display:block;margin-top:8px}
section{margin-top:36px}section h2{margin-bottom:16px}
.palette{display:grid;grid-template-columns:repeat(5,1fr);gap:12px}
.palette button{text-align:left;padding:0;display:grid;grid-template-columns:1fr auto;align-items:baseline;gap:8px 3px;font-size:14px}
.palette b{display:block;height:74px;grid-column:1/-1;border-radius:6px;border:1px solid #0002}
.palette button:hover b{outline:1px solid #6087e6;outline-offset:2px}
.palette code{color:#556074;font-size:12px}
.rules{display:grid;grid-template-columns:repeat(3,1fr);gap:clamp(16px,3vw,48px);border-top:1px solid var(--line);padding-top:22px}
.rules h3{font-size:16px;margin:0 0 6px}.rules a{color:var(--blue);text-decoration:underline;text-underline-offset:3px}
#note{font-size:13px;color:#485672;font-weight:400;letter-spacing:normal;float:right;line-height:36px}
@media(max-width:1100px){.palette button{display:flex;flex-direction:column;gap:3px}.palette b{width:100%}.top{display:block}.top p{margin-top:10px;max-width:75ch}aside{padding:18px 16px}}
@media(max-width:820px){header{height:60px}.hero,.rules{grid-template-columns:1fr}.top{margin-bottom:16px}figure{min-height:0;aspect-ratio:1.92}aside{border-left:0;border-top:1px solid var(--line)}.palette{grid-template-columns:repeat(3,1fr)}#colors{grid-template-columns:1fr 1fr}figcaption{font-size:10px;bottom:9px;left:12px}main{padding-top:20px}}
@media(max-width:480px){.palette{grid-template-columns:1fr 1fr}header span{display:none}#colors button{padding:6px;gap:6px;font-size:12px}#colors i{width:16px;height:16px}#note{float:none;display:block;line-height:1.4}#style button{font-size:12px}.top p{font-size:14px}.palette b{height:60px}figcaption{font-size:9px}}
</style>
</head>
<body>
<header><img src="Simbolo/Somnium-Fundo-Claro.svg" alt=""><strong>Somnium Engine</strong><span>Identidade visual</span></header>
<main>
<div class="top"><h1>Guia de marca</h1><p>O S nasce de duas curvas de lua crescente. Uma estrela de quatro pontas ocupa a abertura superior.</p></div>
<div class="hero">
<figure><img id="art" src="Logo/Somnium-Engine.svg" alt="Somnium Engine"><figcaption id="caption"></figcaption></figure>
<aside>
<fieldset><legend>Composição</legend><div id="style"></div></fieldset>
<fieldset><legend>Versão</legend><div id="colors"></div></fieldset>
<div><div class="actions"><a id="svg" download>SVG ↓</a><a id="png" download>PNG ↓</a></div><small>Arquivos com fundo transparente</small></div>
</aside>
</div>
<section>
<h2>Paleta principal <span id="note" role="status">Clique para copiar uma cor</span></h2>
<div class="palette"></div>
</section>
<section class="rules">
<div><h3>Espaço livre</h3><p>Deixe em cada lado pelo menos um quarto da altura do S. Ao redimensionar, mantenha a proporção entre os elementos.</p></div>
<div><h3>Tamanhos pequenos</h3><p>Abaixo de 144 px de largura, prefira o símbolo. De 16 a 24 px, use a <a href="Simbolo/Somnium-Mini.svg" download>versão compacta</a>, com a estrela ampliada.</p></div>
<div><h3>Aplicativos</h3><p>Use o <a href="Icones/Somnium.ico" download>ícone do Windows</a> em dez tamanhos, o <a href="Icones/favicon.svg" download>ícone do navegador</a> ou o <a href="Icones/Somnium-1024.png" download>PNG de 1024 px</a> em um atalho.</p></div>
</section>
</main>
<script>
const data=${JSON.stringify(previews)}
const palette=[['Azul-noite','#0B1021'],['Turquesa','#5CFCF5'],['Azul','#58ACFF'],['Violeta','#747CFF'],['Branco','#FAFAF6']]
const $=s=>document.querySelector(s)
function add(parent,label,run){
 const button=document.createElement('button')
 button.textContent=label
 button.onclick=run;$(parent).append(button)
 return button
}
let form=0,tone=0
function show(){
 const p=data[form],v=p.choices[tone]
 const art=$('#art')
 art.src=v.base+'.svg';art.className=p.shape
 art.alt='Somnium Engine · '+p.label+' · '+v.name
 $('figure').style.background=v.bg
 $('#caption').textContent='PNG  '+p.width+' × '+v.height+' px'
 $('#caption').style.color=tone%2===0?'#d1dbef':'#41495a'
 $('#svg').href=v.base+'.svg'
 $('#png').href=v.base+'.png'
 for(const [node,active] of [['#style',form],['#colors',tone]])
   Array.from($(node).children).forEach((el,i)=>el.setAttribute('aria-pressed',String(active===i)))
}
data.forEach((p,i)=>add('#style',p.label,()=>{form=i;show()}))
data[0].choices.forEach((p,i)=>{
 const b=add('#colors',p.name,()=>{tone=i;show()})
 const swatch=document.createElement('i');swatch.style.background=p.bg;b.prepend(swatch)
})
palette.forEach(([name,color])=>{
 const b=add('.palette',name,async()=>{
   try{await navigator.clipboard.writeText(color);$('#note').textContent=color+' copiado'}
   catch{const r=document.createRange();r.selectNodeContents(b.lastChild);getSelection().removeAllRanges();getSelection().addRange(r);$('#note').textContent='Pressione Ctrl + C para copiar'}
 })
 const code=document.createElement('code')
 code.textContent=color
 const chip=document.createElement('b')
 chip.style.background=color;b.prepend(chip);b.append(code)
})
show()
</script>
</body></html>`
}
