// SPDX-License-Identifier: MIT
// As mesmas peças formam o piso modular, o revestimento e a sinalização da estação.
import { mkdirSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import { Resvg } from '@resvg/resvg-js'

const repeat = (n, f) => Array.from({ length: n }, (_, i) => f(i)).join('')
const rect = (x, y, w, h, fill, r = 0) =>
  '<rect x="' +
  x +
  '" y="' +
  y +
  '" width="' +
  w +
  '" height="' +
  h +
  '" fill="' +
  fill +
  '" rx="' +
  r +
  '"/>'
const path = (d, fill, stroke = 'none', width = 0) =>
  '<path d="' + d + '" fill="' + fill + '" stroke="' + stroke + '" stroke-width="' + width + '"/>'
const disk = (x, y, r, c) => '<circle cx="' + x + '" cy="' + y + '" r="' + r + '" fill="' + c + '"/>'
const stops = (colors) => colors.map(([n, c]) => '<stop offset="' + n + '" stop-color="' + c + '"/>').join('')
const gradient = (name, colors, radial = false, attrs = '') => {
  const tag = radial ? 'radialGradient' : 'linearGradient'
  return '<' + tag + ' id="' + name + '" ' + attrs + '>' + stops(colors) + '</' + tag + '>'
}
const turn = (degrees, content) => '<g transform="rotate(' + degrees + ' 256 256)">' + content + '</g>'
const bolt = (x, y) =>
  disk(x, y, 7, '#141f2c') + disk(x, y + 1, 4, '#89999f') + rect(x - 2, y, 4, 2, '#303b46')
const vent = (x, y, n, w) =>
  repeat(n, (i) => rect(x, y + i * 10 + 2, w, 5, '#86939e', 2) + rect(x, y + i * 10, w, 5, '#131b28', 2))

function deck() {
  const edge = 'M28 4H195L211 15H301L317 4H484L508 28V484L484 508H317L301 497H211L195 508H28L4 484V28Z'
  const corner =
    bolt(29, 29) +
    path('M15 75L75 15H147L135 30H78L30 78V135L15 147Z', '#52606c') +
    path('M19 75L75 19H137', 'none', '#8696a1', 2) +
    rect(16, 169, 7, 99, '#34434e') +
    rect(16, 163, 7, 15, '#a6b3bc')
  const grip =
    rect(200, 20, 112, 28, '#36434f', 6) +
    rect(210, 25, 92, 17, '#0b1827', 4) +
    repeat(8, (i) => rect(216 + 10 * i, 28, 5, 11, '#526371'))
  return (
    '<defs>' +
    gradient(
      'steel',
      [
        [0, '#5b6874'],
        [0.48, '#4f5e6b'],
        [1, '#3e4d5c'],
      ],
      false,
      'x2="0.22" y2="1"',
    ) +
    '</defs>' +
    rect(0, 0, 512, 512, '#101926') +
    path(edge, 'url(#steel)', '#8fa1ae', 2) +
    path(
      'M82 44H172L194 60H318L341 44H430L468 82V430L430 468H341L318 452H194L172 468H82L44 430V82Z',
      '#2e40501f',
      '#374754',
      3,
    ) +
    repeat(4, (i) => turn(i * 90, corner)) +
    grip +
    turn(180, grip) +
    repeat(24, (i) => rect(52 + i * 17, 247, 1.7, 18, '#202e381f'))
  )
}

function metal() {
  const brace =
    'M5 5H182L213 35H299L330 5H507V107L463 151V361L507 405V507H330L299 477H213L182 507H5V406L49 361V151L5 107Z'
  const side =
    bolt(24, 24) +
    bolt(488, 24) +
    rect(192, 9, 128, 14, '#344557', 2) +
    rect(62, 49, 388, 66, '#283846', 4) +
    rect(63, 52, 386, 61, '#627586', 5) +
    vent(76, 58, 5, 146) +
    vent(290, 58, 5, 146) +
    rect(230, 58, 52, 49, '#374856') +
    repeat(5, (i) => rect(236 + i * 9, 65, 4, 35, '#95a3ab'))
  return (
    '<defs>' +
    gradient('aluminium', [
      [0, '#9daeba'],
      [0.11, '#758997'],
      [0.6, '#495c70'],
      [0.92, '#687b8a'],
      [1, '#46566b'],
    ]) +
    '</defs>' +
    rect(0, 0, 512, 512, '#182735') +
    path(brace, 'url(#aluminium)', '#afbbc5', 3) +
    rect(66, 134, 380, 244, '#354453', 10) +
    rect(70, 138, 372, 236, '#6d8192', 6) +
    path('M91 170H177L212 205H299L334 170H421V342H334L299 307H212L177 342H91Z', '#62788a', '#495b6a', 3) +
    rect(212, 242, 88, 28, '#384555', 5) +
    rect(218, 247, 76, 15, '#17232e', 3) +
    side +
    turn(180, side)
  )
}

function hazard() {
  return (
    rect(0, 0, 512, 128, '#141c24') +
    repeat(9, (i) => path('M' + (64 * i - 66) + ' 128l83 -128h33l-83 128Z', '#f59b39')) +
    rect(0, 0, 512, 6, '#ffe2a0') +
    rect(0, 122, 512, 6, '#734327')
  )
}

// As marcas de leitura permanecem fixas quando o C# troca a cor do anel.
function screen() {
  const crosshair =
    path('M22 84V22H84M16 56V16H56', 'none', '#8ec4d7', 4) +
    repeat(14, (i) => rect(28, 120 + i * 10, i % 4 === 0 ? 32 : 14, 3, i % 4 === 0 ? '#74a5b8' : '#315270'))
  const scales = repeat(60, (i) =>
    turn(i * 6, rect(254, 39, 4, i % 5 === 0 ? 16 : 8, i % 5 === 0 ? '#a7f2ff' : '#5792a9')),
  )
  return (
    '<defs>' +
    gradient(
      'glass',
      [
        [0, '#17445b'],
        [0.64, '#0e2a41'],
        [1, '#041321'],
      ],
      true,
    ) +
    '</defs>' +
    rect(0, 0, 512, 512, 'url(#glass)') +
    repeat(4, (i) => turn(i * 90, crosshair)) +
    scales +
    '<circle cx="256" cy="256" r="153" fill="#061625" stroke="#34617a" stroke-width="3"/>' +
    repeat(13, (i) => rect(167 + i * 14, 487, 9, 4, i > 7 ? '#456479' : '#b3f0fa')) +
    repeat(110, (i) => rect(0, i * 5, 512, 1, '#0b12203d'))
  )
}

function shutter() {
  const flank =
    path('M0 8H158L223 80V191L158 264H0Z', '#253a51', '#52657a', 4) +
    path('M0 20H139L195 81V191L139 252H0Z', '#566a78', '#17283a', 5) +
    path('M36 73L82 136L36 199H65L111 136L65 73ZM91 73L137 136L91 199H120L166 136L120 73Z', '#ecb451') +
    bolt(15, 40) +
    bolt(15, 228) +
    bolt(120, 40) +
    bolt(120, 228)
  return (
    '<defs>' +
    gradient(
      'frame',
      [
        [0, '#627889'],
        [0.18, '#253545'],
        [0.73, '#172431'],
        [1, '#5c7081'],
      ],
      false,
      'x1="0" y1="0" x2="0" y2="1"',
    ) +
    '</defs>' +
    rect(0, 0, 1024, 272, 'url(#frame)') +
    rect(219, 29, 586, 211, '#0a1d31', 17) +
    rect(242, 50, 540, 169, '#081528', 12) +
    rect(289, 48, 446, 4, '#41627a') +
    rect(289, 219, 446, 4, '#41627a') +
    flank +
    '<g transform="translate(1024,0) scale(-1,1)">' +
    flank +
    '</g>'
  )
}

// Faixas de nuvens e órbitas em camadas. A luz incide do quadrante superior esquerdo.
function planet() {
  let seed = 381
  const rnd = () => (seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0) / 4294967296
  const clouds = ['#bcfaff', '#1c9ac0', '#dbfff1', '#449db9', '#291d63', '#6457b2', '#8fc6f7']
  const bands = repeat(112, (i) => {
    const y = 85 + i * 4.2,
      h = 1 + rnd() ** 3 * 18,
      bend = 34 + rnd() * 15
    const d =
      'M252 ' +
      y +
      ' Q450 ' +
      (y + bend) +
      ' 628 ' +
      (y + 11) +
      ' T807 ' +
      (y - 15) +
      'l0 ' +
      h +
      ' Q699 ' +
      (y + h + 10) +
      ' 621 ' +
      (y + h + 7) +
      ' T252 ' +
      (y + h) +
      'Z'
    return path(d, clouds[i % clouds.length] + (i % 3 === 0 ? '69' : '36'))
  })
  const rotate = (content) => '<g transform="rotate(-16 512 320)">' + content + '</g>'
  const arcs = (front) =>
    rotate(
      repeat(108, (i) => {
        if ((i > 19 && i < 23) || (i > 70 && i < 78) || (i > 88 && i < 93)) return ''
        const r = 269 + 1.84 * i
        const d =
          'M' +
          (512 - r) +
          ' 320A' +
          r +
          ' ' +
          r * 0.162 +
          ' 0 0 ' +
          (front ? 0 : 1) +
          ' ' +
          (512 + r) +
          ' 320'
        const c = ['#a5d8d8', '#b4cff5', '#fff1c9', '#e5b994', '#81dafa'][i % 5]
        return path(d, 'none', c + (i > 77 ? '4f' : i < 20 ? '72' : i % 3 ? 'b6' : 'e6'), 0.8 + rnd() * 1.7)
      }),
    )
  return (
    '<defs><clipPath id="limb">' +
    disk(512, 320, 224, 'white') +
    '</clipPath>' +
    gradient(
      'glow',
      [
        [0, '#5eacf5a1'],
        [0.69, '#85dbffcc'],
        [0.76, '#4cb4f978'],
        [0.86, '#5867c41c'],
        [1, '#4c6df100'],
      ],
      true,
    ) +
    gradient(
      'ice',
      [
        [0, '#dcfcff'],
        [0.2, '#87dce9'],
        [0.5, '#327bcc'],
        [0.6, '#4b56b1'],
        [0.85, '#102650'],
        [1, '#020826'],
      ],
      false,
      'x1="0" y1="0" x2=".02" y2="1"',
    ) +
    gradient(
      'night',
      [
        [0, '#ebffffa5'],
        [0.35, '#a0e8f900'],
        [0.6, '#34467a36'],
        [0.83, '#081435d6'],
        [1, '#040e26fc'],
      ],
      true,
      'cx=".23" cy=".17" r=".67"',
    ) +
    gradient(
      'edge',
      [
        [0, '#63cfff00'],
        [0.84, '#63cfff00'],
        [0.98, '#53dffa9d'],
        [1, '#e3fcfeff'],
      ],
      true,
    ) +
    '</defs>' +
    disk(512, 320, 318, 'url(#glow)') +
    arcs(false) +
    '<g clip-path="url(#limb)">' +
    rotate(disk(512, 320, 224, 'url(#ice)') + bands) +
    '</g>' +
    disk(512, 320, 224, 'url(#night)') +
    disk(512, 320, 224, 'url(#edge)') +
    arcs(true) +
    disk(807, 434, 22, '#7494b9') +
    disk(807, 434, 22, 'url(#night)')
  )
}

export function writeBorealTextures(dir) {
  mkdirSync(dir, { recursive: true })
  function draw(name, w, h, body) {
    const svg =
      '<svg xmlns="http://www.w3.org/2000/svg" width="' +
      w +
      '" height="' +
      h +
      '" viewBox="0 0 ' +
      w +
      ' ' +
      h +
      '">' +
      body +
      '</svg>'
    writeFileSync(
      join(dir, 'boreal-' + name + '.png'),
      new Resvg(svg, { font: { loadSystemFonts: false } }).render().asPng(),
    )
  }
  draw('deck', 512, 512, deck())
  draw('metal', 512, 512, metal())
  draw('mark', 512, 128, hazard())
  draw('screen', 512, 512, screen())
  draw('hatch', 1024, 272, shutter())
  draw('planet', 1024, 640, planet())
  draw(
    'glow',
    256,
    256,
    '<defs>' +
      gradient(
        'bloom',
        [
          [0, '#ffffffff'],
          [0.15, '#ffffff99'],
          [0.44, '#ffffff3b'],
          [1, '#ffffff00'],
        ],
        true,
      ) +
      '</defs>' +
      disk(128, 128, 128, 'url(#bloom)'),
  )
}
