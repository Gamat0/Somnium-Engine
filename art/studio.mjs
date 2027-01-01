// Arte vetorial original da Somnium. A semente fixa permite refazer todas as imagens.
import fs from 'node:fs'
import { Resvg } from '@resvg/resvg-js'
import { makeIcons } from './signature.mjs'
import './prism.mjs'
let seed = 758
const rnd = () => (seed = (Math.imul(1664525, seed) + 1013904223) >>> 0) / 4294967296
const many = (n, fn) => Array.from({ length: n }, (_, i) => fn(i)).join('')
const path = (d, c, attrs = '') => '<path fill="' + c + '" d="' + d + '" ' + attrs + '/>'
const rect = (x, y, w, h, c, r = 0) =>
  '<rect x="' + x + '" y="' + y + '" width="' + w + '" height="' + h + '" rx="' + r + '" fill="' + c + '"/>'
const circle = (x, y, r, c) => '<circle cx="' + x + '" cy="' + y + '" r="' + r + '" fill="' + c + '"/>'
const group = (x, y, s, b) => '<g transform="translate(' + x + ' ' + y + ') scale(' + s + ')">' + b + '</g>'
const svg = (w, h, b) =>
  '<svg xmlns="http://www.w3.org/2000/svg" width="' +
  w +
  '" height="' +
  h +
  '" viewBox="0 0 ' +
  w +
  ' ' +
  h +
  '">' +
  b +
  '</svg>'
const grad = (name, colors, rad = false) => {
  const tag = rad ? 'radialGradient' : 'linearGradient'
  return (
    '<' +
    tag +
    ' id="' +
    name +
    '" ' +
    (rad ? '' : 'x1="0" y1="0" x2="0" y2="1"') +
    '>' +
    colors.map((c, i) => '<stop offset="' + i / (colors.length - 1) + '" stop-color="' + c + '"/>').join('') +
    '</' +
    tag +
    '>'
  )
}
const flare = (x, y, s, c) => group(x, y, s, path('M0 -10Q1 -1 8 0Q1 1 0 10Q-1 1 -8 0Q-1 -1 0 -10', c))
const star = (x, y, s) =>
  group(
    x,
    y,
    s,
    path('M0 -38 L10 -11 36 -4 16 12 21 34 0 22 -21 34 -16 12 -36 -4 -10 -11Z', '#ffba55') +
      path('M0 -38 L10 -11 36 -4 0 4 -21 34 -16 12 -36 -4 -10 -11Z', '#ffe493') +
      path('M0 -38L0 4 -10 -11Z M0 4L36 -4L16 12Z M0 4L0 22 -21 34Z', '#fff8d6'),
  )
const fir = (x, y, s, c) =>
  group(
    x,
    y,
    s,
    path(
      'M0 -110L-11 -70L-6 -71L-20 -42L-12 -45L-30 -12L-6 -18L-5 0L5 0L6 -18L30 -14L10 -44L22 -41L7 -70L12 -67Z',
      c,
    ),
  )
function sky() {
  const base = 790
  let out =
    '<defs>' +
    grad('sky', ['#191638', '#494387', '#b878ac', '#ffac85', '#ffe19e']) +
    grad('mist', ['#fbab96', '#7e61a0', '#2d2859']) +
    grad('sun', ['#fff2cb', '#ffc486']) +
    grad('halo', ['#ffb57cdb', '#ffa57e66', '#ff987200'], true) +
    grad('lake', ['#ed9896', '#925ea3', '#403c77']) +
    grad('veil', ['#13132b', '#13132b00']) +
    '</defs>'
  out += rect(0, 0, 1600, 900, 'url(#sky)')
  out += many(375, () => {
    const x = rnd() * 1600,
      y = rnd() * 500
    return rnd() < 0.08 ? flare(x, y, rnd() * 0.7, '#fff3d4') : circle(x, y, rnd() * 1.65, '#ffefdabb')
  })
  out += circle(base, 464, 490, 'url(#halo)') + circle(base, 448, 146, 'url(#sun)')
  out += many(22, () => {
    const x = rnd() * 1800 - 120,
      y = rnd() * 350 + 150
    return group(
      x,
      y,
      rnd() * 1.35 + 0.2,
      path(
        'M-195 6Q-150 -2 -70 -5Q-50 -24 -12 -21Q17 -45 49 -26Q72 -15 102 -16Q116 -10 138 -6L208 0Z',
        '#ffe0b525',
      ),
    )
  })
  out += path(
    'M0 414L112 373 266 479 478 390 640 472 700 465 799 535 970 513 1020 535 1236 392 1362 458 1530 403 1600 472V900H0Z',
    '#da82a1',
  )
  const mountains = [
    [0, 498, 207],
    [318, 313, 362],
    [570, 488, 254],
    [1160, 452, 175],
    [1438, 302, 371],
    [1610, 491, 210],
  ]
  for (const [x, y, s] of mountains) {
    out += group(
      x,
      y,
      s / 300,
      path('M-340 304L-124 96 -103 97 -31 15 0 0 21 28 41 34 108 96 125 94 380 304Z', '#9462a3') +
        path(
          x < 950
            ? 'M0 0L-14 47 23 99 22 142 161 275 134 185 238 236 125 94 108 96 41 34 21 28Z'
            : 'M0 0L-31 15 -103 97 -124 96 -260 233 -103 170 -82 184 -12 116 -36 94 -18 44Z',
          '#bc78aa',
        ) +
        path('M-103 97L-31 15 0 0 21 28 41 34 111 98 37 59 17 66 -5 34 -32 87 -43 66Z', '#ffc6aa'),
    )
  }
  out += rect(0, 560, 1600, 340, 'url(#lake)')
  for (let i = 0; i < 110; i++) {
    const y = 570 + rnd() * 280
    out += rect(
      base + (rnd() - 0.5) * (y - 450) - rnd() * 90,
      y,
      5 + rnd() * 122,
      1 + rnd() * 4,
      '#ffe1b775',
      3,
    )
  }
  for (let j = 0; j < 3; j++) {
    const color = ['#795a9b', '#503c80', '#322b5b'][j]
    const line = (x) =>
      585 + 73 * j - Math.max(0, Math.abs(x - base) - 94 - j * 70) * (0.24 + j * 0.09) + Math.sin(x / 79) * 24
    for (let dir of [-1, 1]) {
      let d = 'M' + base + ' ' + (600 + 76 * j)
      for (let i = 0; i <= 72; i++) {
        const x = base + dir * (i * 17 + 70 + j * 90),
          y = line(x)
        if (i > 3) out += fir(x, y + 10, (0.25 + 0.45 * rnd()) * (j + 1) * 0.62, color)
        d += ' L' + x + ' ' + (y + rnd() * 10)
      }
      out += path(d + 'V' + (618 + 76 * j) + 'H' + (base + dir * (115 + j * 82)) + 'Z', color)
    }
  }
  for (let i = 0; i < 19; i++) {
    const x = base - 225 + rnd() * 487,
      y = rnd() * 190 + 202
    out += group(x, y, 0.4 + rnd(), path('M-15 -4Q-6 -4 0 3Q6 -4 15 -3Q7 0 0 8Q-6 1 -15 -4', '#443060'))
  }
  out += path(
    'M0 550L68 586 159 563 190 690 330 702 376 744 498 744 575 811 745 869 905 900 H0Z M1600 522L1479 552 1387 652 1378 679 1293 694 1241 757 1194 784 1164 847 1030 900H1600Z',
    '#211f48',
  )
  for (let i = 0; i < 42; i++) {
    const x = rnd() * 570
    out +=
      fir(x, x * 0.54 + 585, (1.5 + rnd() * 3) * (1 - x / 670), '#211f48') +
      fir(1600 - x / 1.35, x * 0.64 + 554, (1.25 + rnd() * 3) * (1 - x / 670), '#211f48')
  }
  return svg(1600, 900, out)
}
function room() {
  let out =
    '<defs>' +
    grad('floor', ['#292642', '#3e3856', '#25253c']) +
    grad('gold', ['#ffe679', '#f59840']) +
    grad('fire', ['#ffa53b9a', '#ff752500'], true) +
    grad('vignette', ['#16142b00', '#16142b00', '#121126ce'], true) +
    '</defs>'
  out += rect(0, 0, 1600, 900, '#101022') + rect(62, 130, 1476, 700, 'url(#floor)')
  for (let i = 0; i < 19; i++)
    for (let j = 0; j < 9; j++) {
      const x = 80 * i + 66,
        y = 150 + j * 80
      out += rect(x, y, 78, 78, ['#746a9114', '#09062021', '#746a9126'][Math.floor(rnd() * 3)], 4)
      if (rnd() < 0.22) out += group(x, y, 1, path('M44 0L39 15 53 23 47 54 50 24 36 15Z', '#191938a0'))
    }
  for (const x of [242, 452, 692, 909, 1152, 1360])
    out += group(
      x,
      0,
      1,
      rect(-29, 133, 58, 703, '#2f2b4b', 7) +
        rect(-26, 140, 51, 687, '#5a4e71', 3) +
        rect(-21, 140, 42, 687, '#302b49', 3),
    )
  out += group(
    800,
    526,
    1,
    circle(0, 0, 186, '#82728d') +
      circle(0, 0, 183, '#312d51') +
      circle(0, 0, 175, '#736182') +
      circle(0, 0, 172, '#3c3351') +
      many(
        24,
        (i) =>
          '<g transform="rotate(' +
          i * 15 +
          ')">' +
          path('M0 -167L4 -156L0 -150L-4 -156Z', '#ad8d82') +
          '</g>',
      ) +
      path('M0 -138L26 -26 138 0 26 26 0 138 -26 26 -138 0 -26 -26Z', '#685271'),
  )
  for (let i = 0; i < 17; i++) {
    const x = 12 + i * 93
    out +=
      rect(x, 32, 90, 127, '#201e38', 4) +
      rect(x, 34, 90, 93, '#4c4866', 3) +
      rect(x + 3, 37, 83, 4, '#716581', 2) +
      rect(x, 132, 90, 22, '#34304c', 3)
    out +=
      rect(x, 814, 90, 94, '#222039', 6) +
      rect(x + 1, 817, 88, 45, '#514967', 4) +
      rect(x + 3, 818, 82, 5, '#7c6a80', 3)
  }
  for (let i = 0; i < 10; i++)
    for (const x of [0, 1516])
      out += rect(x, 60 + 76 * i, 84, 73, '#423e60', 5) + rect(x + 3, 60 + 76 * i, 76, 5, '#585477', 4)
  for (const x of [127, 800, 1473])
    for (const y of [168, 778]) {
      out +=
        rect(x - 16, y - 11, 32, 42, '#252036', 6) +
        rect(x - 4, y - 28, 8, 46, '#965137') +
        rect(x - 12, y - 18, 24, 10, '#f5a448', 3) +
        circle(x, y - 30, 158, 'url(#fire)') +
        group(
          x,
          y - 25,
          1,
          path('M-10 7 Q-16 1 -5 -14 L0 -32 Q29 5 9 10Z', '#ffb33e') +
            path('M-5 7 Q-10 1 2 -18 Q10 0 6 8Z', '#fffee2'),
        )
    }
  return svg(1600, 900, out + rect(0, 0, 1600, 900, 'url(#vignette)'))
}
function door(locked) {
  const light = locked ? '#ff6579' : '#5ff5d4'
  return svg(
    180,
    200,
    rect(10, 20, 160, 180, '#181629', 43) +
      rect(22, 25, 136, 161, '#514866', 36) +
      rect(32, 33, 116, 155, '#181629', 34) +
      rect(40, 39, 100, 143, locked ? '#90374e' : '#27646a', 32) +
      many(5, (i) => rect(46 + i * 19, 69, 13, 104, locked ? '#ae4553' : '#327472', 4)) +
      rect(39, 80, 102, 12, '#2d263e', 2) +
      rect(39, 144, 102, 12, '#2d263e', 3) +
      rect(3, 174, 174, 22, '#706382', 3) +
      rect(6, 174, 168, 3, light) +
      circle(90, 104, 27, '#292239') +
      (locked
        ? rect(81, 86, 18, 22, light, 8) +
          rect(85, 91, 10, 14, '#292239', 6) +
          rect(76, 100, 28, 18, light, 3)
        : flare(90, 104, 2, light)) +
      circle(90, 24, 16, '#28203c') +
      circle(90, 24, 9, light),
  )
}
const traveler = svg(
  110,
  130,
  path('M26 60 Q3 113 2 107 Q45 124 98 104L76 57Z', '#de5449') +
    rect(32, 97, 20, 28, '#231d3b', 6) +
    rect(62, 97, 20, 28, '#231d3b', 6) +
    rect(27, 36, 55, 78, '#ff965b', 14) +
    path('M16 30 Q27 1 59 7 Q88 6 98 49 Q113 81 90 85 Q57 96 17 84 Q0 79 16 30Z', '#f9b45f') +
    path('M18 31Q24 3 60 7Q82 11 89 32Q44 11 18 43Z', '#ffe390') +
    rect(22, 37, 70, 40, '#332847', 21) +
    rect(40, 47, 8, 18, '#fff8bc', 4) +
    rect(67, 47, 8, 18, '#fff8bc', 4) +
    path('M26 81Q62 95 90 80Q83 99 59 100Q34 96 26 81Z', '#ffe197') +
    circle(55, 95, 6, '#fc7041'),
)
const island = svg(
  360,
  96,
  rect(20, 10, 320, 69, '#221e3f', 12) +
    many(9, (i) => rect(7 + i * 38, 10, 40, 37 + rnd() * 43, '#352956', 11)) +
    many(10, (i) => rect(5 + i * 35, 6, 34, 28 + rnd() * 22, '#654278', 6)) +
    rect(0, 0, 360, 22, '#d07276', 9) +
    rect(0, 0, 360, 9, '#ffd494', 5) +
    many(23, (i) => rect(i * 15, 8, 17, 4 + rnd() * 24, '#cd7271', 5)),
)
const sprites = {
  sky: sky(),
  room: room(),
  open: door(false),
  locked: door(true),
  traveler,
  star: svg(84, 84, star(42, 42, 1)),
  island,
}
fs.mkdirSync('build/art', { recursive: true })
function png(s) {
  return new Resvg(s).render().asPng()
}
for (const [key, s] of Object.entries(sprites)) fs.writeFileSync('build/art/' + key + '.png', png(s))
await import('./identity.mjs')
makeIcons()
await import('./orbit.mjs')

// A imagem ocupa o plano equatorial da cena Órbita de âmbar. Os intervalos
// transparentes deixam o segundo passe consultar a profundidade do planeta.
function dustBands() {
  const arcs = [
    [252, 3, '#b18d7f'],
    [264, 8, '#967467'],
    [271, 2, '#d2a67d'],
    [286, 17, '#e1b488'],
    [293, 4, '#fff3c7'],
    [299, 3, '#dfc395'],
    [318, 28, '#ffdaa8'],
    [309, 3, '#f9bf83'],
    [323, 4, '#ebc391'],
    [331, 4, '#fff5de'],
    [340, 5, '#e3af7a'],
    [352, 2.5, '#ceb4ab'],
    [365, 13, '#d59b84'],
    [368, 3, '#fed096'],
    [391, 4, '#74a5bb'],
    [407, 2.8, '#8dbcda'],
    [437, 2.5, '#779fbc'],
    [460, 2, '#4c6f99'],
  ]
  return svg(
    1024,
    1024,
    '<defs><linearGradient id="sun"><stop stop-color="#fff3d7" stop-opacity=".15"/><stop offset=".56" stop-color="#522c61" stop-opacity="0"/><stop offset="1" stop-color="#33163c" stop-opacity=".5"/></linearGradient></defs>' +
      arcs
        .map(([radius, width, color]) => {
          const band =
            '<circle cx="512" cy="512" r="' + radius + '" fill="none" stroke-width="' + width + '" '
          return band + 'stroke="' + color + '"/>' + band + 'stroke="url(#sun)"/>'
        })
        .join(''),
  )
}
fs.writeFileSync('build/art/orbit-dust.png', png(dustBands()))

const { writeBorealTextures } = await import('./boreal/textures.mjs')
writeBorealTextures('build/art')
