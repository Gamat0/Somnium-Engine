// SPDX-License-Identifier: MIT
// Rode "node art/tides/draw.mjs" para redesenhar os PNGs do modelo sem navegador.
import { Resvg } from '@resvg/resvg-js'
import { writeFileSync } from 'node:fs'

let seed = 7109
const rand = (n = 1) => ((seed = (1664525 * seed + 1013904223) >>> 0) / 4294967296) * n
const many = (n, draw) => Array.from({ length: n }, (_, i) => draw(i)).join('')
const pick = (a) => a[Math.floor(rand(a.length))]
const circle = (x, y, r, c) => `<circle cx="${x}" cy="${y}" r="${r}" fill="${c}"/>`
const box = (x, y, w, h, c, r = 0) =>
  `<rect x="${x}" y="${y}" width="${w}" height="${h}" fill="${c}" rx="${r}"/>`
const path = (d, c) => `<path d="${d}" fill="${c}"/>`
const line = (d, c, w) =>
  `<path d="${d}" fill="none" stroke="${c}" stroke-width="${w}" stroke-linecap="round" stroke-linejoin="round"/>`
const group = (x, y, scale, art, angle = 0, opacity = 1) =>
  `<g transform="translate(${x} ${y}) rotate(${angle}) scale(${scale})" opacity="${opacity}">${art}</g>`
const gradient = (id, ...stops) =>
  `<linearGradient id="${id}" x2="0" y2="1">${stops.map((c, i) => `<stop offset="${i / (stops.length - 1)}" stop-color="${c}"/>`).join('')}</linearGradient>`
const light = (x, y, r, opacity = 1) => group(x, y, 1, circle(0, 0, r, 'url(#glow)'), 0, opacity)
const star = (x, y, s, c = '#fffde1') =>
  group(x, y, s, path('M0 -17 Q1 -2 11 0 Q1 2 0 17 Q-1 2 -11 0 Q-1 -2 0 -17', c))
const glow =
  '<radialGradient id="glow"><stop stop-color="#fffbd4"/><stop offset="0.55" stop-color="#ffde7a" stop-opacity=".5"/><stop offset="1" stop-color="#fff89c" stop-opacity="0"/></radialGradient>'
function save(name, w, h, body, defs = '') {
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}"><defs>${glow}${defs}</defs>${body}</svg>`
  writeFileSync(new URL(name + '.png', import.meta.url), new Resvg(svg).render().asPng())
}

// Rochas de basalto com musgo, folhas pendentes e flores de sal.
function cliff(w) {
  const stone =
    box(5, 32, w - 10, 594, 'url(#rock)', 18) +
    many(Math.floor(w / 31), (i) => {
      const x = i * 31 + 6
      return (
        path(
          `M${x} 44 h29 v${120 + rand(400)} l-18 33 l-11 -27 Z`,
          pick(['#103859', '#316376', '#2c526b', '#1f4d66']),
        ) + path(`M${x} 69 h7 v${47 + rand(150)} l-7 10 Z`, '#58b1ab49')
      )
    }) +
    box(5, 85, w - 10, 510, 'url(#shade)') +
    many(Math.floor(w / 30), () => {
      const x = 20 + rand(w - 40)
      return many(4 + Math.floor(rand(7)), (i) =>
        group(
          x,
          54 + i * 13,
          0.8,
          path('M0 0 q18 -4 14 18 Q0 18 0 0', pick(['#48af73', '#2c8973', '#89ca63'])),
          i % 2 ? 0 : 75,
        ),
      )
    }) +
    box(1, 32, w - 2, 46, '#137567', 20) +
    many(Math.floor(w / 12), (i) => circle(16 + i * 11, 63 + rand(12), 12 + rand(4), '#137567')) +
    box(0, 29, w, 29, '#7ecf5e', 10) +
    box(1, 30, w - 2, 10, '#ecf67c', 6) +
    many(Math.floor(w / 8), () =>
      circle(10 + rand(w - 20), 50 + rand(10), 4 + rand(5), pick(['#7ecf5e', '#bada52', '#a7e263'])),
    ) +
    many(Math.floor(w / 12), () => {
      const x = 12 + rand(w - 30)
      return path(`M${x} 36 l-6 -${rand(17)} l9 7 l9 -11 l-4 17 Z`, '#bada52')
    }) +
    many(Math.floor(w / 43), () => {
      const x = 12 + rand(w - 25),
        y = 12 + rand(14)
      return (
        line(`M${x} 37 v-18`, '#167863', 3) +
        circle(x, y, 7, pick(['#fa6075', '#ff8265', '#fff2ce'])) +
        circle(x, y, 3, '#fff373')
      )
    })
  save(
    'rocha' + w,
    w,
    600,
    stone,
    gradient('rock', '#1b5667', '#11284e') + gradient('shade', '#15194e00', '#132c51', '#111f43'),
  )
}
cliff(280)
cliff(460)
save(
  'perola',
  140,
  140,
  light(70, 70, 69) +
    circle(70, 70, 42, '#94495a') +
    circle(70, 70, 37, '#ff9335') +
    circle(70, 68, 30, '#fff377') +
    circle(70, 68, 24, 'url(#pearl)') +
    circle(61, 56, 9, 'white') +
    star(106, 34, 1.35) +
    star(24, 93, 0.84),
  gradient('pearl', '#fffff2', '#ffbfce', '#f26c6e'),
)
save(
  'bandeira',
  128,
  200,
  box(40, 20, 9, 180, '#473654', 4) +
    box(42, 19, 3, 167, '#ffd572') +
    circle(44, 18, 10, '#f2b237') +
    path('M44 30 Q66 19 84 31 T121 30 L101 53 L120 75 Q107 87 84 74 T44 74Z', '#df3e56') +
    star(71, 48, 1.08) +
    box(22, 183, 46, 16, '#3e4662', 4),
)
save('brilho', 220, 220, light(110, 110, 110) + star(110, 110, 3.5))
save(
  'placa',
  144,
  144,
  box(54, 44, 17, 100, '#643c4b') +
    path('M11 19 H102 L136 48 L101 82 H12Z', '#773f3f') +
    path('M11 11 H102 L136 43 L101 74 H12Z', '#c6754a') +
    line('M43 43 H100 M82 27 L100 43 L82 60', '#fff1af', 10),
)
save(
  'farol',
  300,
  450,
  path('M81 431 L104 121 H196 L223 431Z', '#fff0ce') +
    path('M101 171 H199 L204 232 H96 Z M91 296 H210 L216 363 H85Z', '#ec494c') +
    path('M150 120 H196 L223 431 H171Z', '#742e4c40') +
    box(114, 345, 72, 93, '#bf7a61', 36) +
    box(122, 354, 56, 94, '#293953', 28) +
    box(72, 425, 158, 25, '#49394d', 6) +
    box(63, 440, 176, 10, '#282c4a') +
    box(92, 64, 116, 62, '#542e4b') +
    box(102, 69, 96, 54, '#ffcd61') +
    box(72, 128, 156, 18, '#2e3f54', 6) +
    path('M78 64 L143 19 H157 L222 64Z', '#de3e52') +
    box(147, 2, 6, 26, '#3e3850') +
    circle(150, 9, 7, '#ffd072') +
    many(
      2,
      (i) =>
        circle(150, 204 + 63 * i, 20, '#be795d') +
        circle(150, 204 + 63 * i, 14, '#284761') +
        circle(146, 199 + 63 * i, 5, '#b6eff1'),
    ),
)

// Cora, uma gatinha de capa vermelha e echarpe ao vento.
function cora(i) {
  const ink = '#262744',
    bob = [0, -3, -4, -3, 0, 2, 2, 1][i]
  const scarf = path(
    `M63 104 Q43 ${106 + bob * 4} 9 ${86 + bob * 4} L14 105 L4 112 Q17 123 62 120 Z`,
    '#d8324e',
  )
  const hood =
    'M35 87 Q29 70 38 53 L31 13 Q28 4 43 10 L72 25 Q91 20 110 26 L140 10 Q149 5 148 20 L142 55 Q159 86 131 101 Q95 113 59 104 Q40 101 35 87Z'
  const eyes = many(2, (n) => {
    const x = 82 + n * 39
    return i === 6
      ? line(`M${x - 5} 72 h10`, ink, 4)
      : box(x - 6, 60, 12, 21, ink, 6) + circle(x + 1, 65, 3, '#fff5e1')
  })
  return group(
    160 * i,
    0,
    1,
    box(51, 133, 28, 25, ink, 10) +
      box(94, 133, 28, 25, ink, 10) +
      group(
        0,
        bob,
        1,
        scarf +
          path('M60 91 H106 L130 138 Q100 150 36 140Z', ink) +
          path('M65 100 H107 L121 135 Q90 142 43 136Z', '#eb3c49') +
          path('M93 103 L108 103 L121 135 L101 137Z', '#fb8652') +
          box(94, 110, 5, 27, '#ffd961') +
          circle(97, 120, 5, '#fff28c') +
          path(hood, '#f86537') +
          line(hood, ink, 5) +
          path('M43 44 L39 17 L64 33 Z M120 34 L141 17 L138 49Z', '#a84247') +
          path('M50 72 Q61 32 94 58 L104 59 Q130 38 140 66 Q152 99 107 102 Q48 105 50 72Z', '#fff3d3') +
          eyes +
          circle(66, 84, 6, '#ffaf89') +
          circle(134, 84, 5, '#ffaf89') +
          path('M96 78 H107 Q101 89 96 78Z', ink) +
          line('M92 87 Q97 92 101 85 Q108 93 113 87', ink, 3) +
          line('M51 104 Q83 115 118 103', '#ffbe32', 11) +
          circle(59, 109, 11, '#ffda52') +
          star(59, 109, 0.49),
      ),
  )
}
save('cora', 1280, 160, many(8, cora))

function palm(x, y, s) {
  const leaf =
    path('M0 0 C20 -61 94 -79 138 -34 Q84 -47 64 -19 L58 -35 L54 -19 Q29 -20 0 0', '#197166') +
    path('M0 0 C20 -61 94 -79 138 -34 Q69 -71 0 0', '#6ec665')
  return group(
    x,
    y,
    s,
    line('M-45 244 Q-72 84 0 0', '#704353', 28) +
      line('M-35 244 Q-58 84 0 0', '#b7774f', 10) +
      many(5, (i) => group(0, 0, 1, leaf, -45 + 29 * i)) +
      group(0, 0, '-1 1', leaf, 25) +
      group(0, 0, '-1 1', leaf, -27) +
      circle(0, 0, 16, '#844343'),
  )
}
save('palmeira', 332, 384, palm(166, 144, 0.99))

seed = 7109
function cloud(x, y, s) {
  const bank = path(
    'M-210 0 Q-177 -16 -116 -13 Q-114 -37 -89 -32 Q-73 -76 -25 -55 C-19 -113 83 -127 81 -64 Q108 -75 119 -34 Q153 -32 166 -15 Q211 -16 233 -6 L203 -3 H96 L78 2 Z',
    '#fff4d5',
  )
  return group(
    x,
    y,
    s,
    bank +
      path(
        'M-200 1 Q-120 -17 -82 -11 Q-60 -47 -31 -33 C-8 -74 35 -76 68 -55 Q77 -30 102 -29 Q142 -33 154 -9 L211 -4 L97 -1 L79 3 Z',
        '#ffcfb0',
      ) +
      path('M-153 0 L-61 -5 Q-36 -28 -18 -19 Q19 -48 56 -16 Q66 -29 109 -9 L180 -4 L78 5 Z', '#f5b7a0') +
      box(-234, 11, 127, 4, '#ffefd4', 2) +
      box(-36, 15, 105, 3, '#fff2c8', 2) +
      box(110, 5, 78, 3, '#ffe6bf', 2),
  )
}

// O horizonte e seu reflexo acompanham a câmera.
const horizon = 465
const sky =
  box(0, 0, 1800, horizon, 'url(#sky)') +
  light(1160, 230, 407, 0.61) +
  circle(1160, 230, 128, '#fffbd42c') +
  circle(1160, 230, 105, '#fffbd453') +
  circle(1160, 230, 89, '#ffffdb') +
  many(35, () => box(rand(1800), rand(433), 18 + rand(163), 1 + rand(3), '#fffce253', 3)) +
  cloud(65, 230, 1.85) +
  cloud(516, 284, 0.65) +
  cloud(790, 162, 0.69) +
  cloud(1531, 214, 1.5) +
  cloud(962, 320, 0.8) +
  cloud(1711, 379, 0.8) +
  cloud(232, 394, 0.7) +
  many(17, (i) => {
    const x = i * 122 + rand(58) - 120,
      h = 15 + rand(48)
    return path(`M${x} 468 q20 -${h} 90 -${h} t70 ${h}`, '#cc9b98')
  }) +
  box(0, horizon, 1800, 535, 'url(#water)') +
  box(0, horizon, 1800, 4, '#fff7d1') +
  many(600, () => {
    const b = rand(),
      x = rand(1800)
    return box(
      x,
      horizon + 6 + 515 * b,
      (5 + rand(62)) * (0.65 + b),
      1 + rand(4) * b,
      pick(['#fffde74e', '#e0ffd779', '#006f9233', '#5afeed42']),
      2,
    )
  }) +
  many(105, () => {
    const d = rand(),
      spread = (0.5 - rand()) * (230 + 290 * d)
    return box(
      1160 + spread - rand(70),
      horizon + 5 + d * 435,
      20 + rand(97),
      2 + rand(6),
      pick(['#fffce2a4', '#ffffbd78', '#fffde3', '#ffe7958c']),
      5,
    )
  }) +
  many(36, () => star(89 + rand(1610), horizon + rand(462), 0.18 + rand(0.58)))
save(
  'aurora',
  1800,
  1000,
  sky,
  gradient('sky', '#3690be', '#71cfd7', '#fee7af', '#ffb787') +
    gradient('water', '#8af0e2', '#36cfc6', '#139ab8', '#1762a2', '#132e74'),
)

const gull = path('M-32 -5 Q-17 -10 -2 1 Q8 -16 33 -15 Q12 -10 0 10 Q-18 -3 -32 -5', '#384464')
save(
  'gaivotas',
  368,
  146,
  group(51, 66, 1.17, gull, -8) +
    group(121, 111, 0.68, gull, 10) +
    group(220, 36, 0.99, gull, -4) +
    group(319, 84, 0.67, gull, 8),
)

function stack(x, y, s) {
  return group(
    x,
    y,
    s,
    path(
      'M-147 2 L-131 -50 L-91 -77 L-75 -171 L-50 -185 L-23 -291 L7 -312 L34 -303 L62 -199 L80 -149 L103 -128 L117 -36 L156 1Z',
      'url(#cliffs)',
    ) +
      path(
        'M6 -309 L55 -243 L63 -185 L99 -137 L120 -33 L153 -1 H78 L61 -52 L39 -64 L32 -166 L4 -205Z',
        '#ffccaa7c',
      ) +
      path('M-99 -32 L-77 -145 L-55 -153 L-23 -221 L-52 -75 L-63 -62 L-65 -32Z', '#453e8637') +
      path(
        'M-85 -167 Q-49 -209 -29 -167 L-31 -148 L-52 -164 L-70 -150 Z M-29 -295 Q-21 -323 5 -322 Q40 -325 46 -289 L11 -299 L-7 -285Z',
        '#677897',
      ) +
      many(6, () => box(-163 + rand(160), 1 + rand(17), 57 + rand(129), 1 + rand(6), '#e5ffe9b7', 4)),
  )
}
const cove =
  stack(10, 408, 1.1) +
  stack(175, 431, 0.57) +
  stack(527, 393, 0.32) +
  stack(688, 379, 0.22) +
  stack(1349, 372, 0.28) +
  stack(1692, 408, 0.72) +
  stack(1872, 389, 0.42) +
  stack(2184, 435, 1.11) +
  group(
    425,
    405,
    0.67,
    path('M-62 -7 H68 L52 10 H-49Z M-2 0 V-124 H3 V0', '#674866') +
      path('M-9 -112 V-17 H-64Z', '#fff4d7') +
      path('M8 -98 L61 -19 H8Z', '#f76b61') +
      box(-92, 15, 176, 4, '#ffffdd', 2),
  )
save('enseada', 2300, 500, cove, gradient('cliffs', '#937999', '#81839e', '#71b2b0'))

// Duas cristas desenhadas com fases diferentes escondem a base das rochas.
function wave(k) {
  let top = ''
  for (let i = 0; i < 15; i++) top += ` q56 ${-23 - k} 112 0 t112 0`
  return (
    path('M0 32' + top + 'V182H0Z', 'url(#wave)') +
    line('M0 32' + top, k ? '#88ffe1' : '#fffde3', 6) +
    many(225, () => box(rand(3200), 46 + rand(118), 12 + rand(56), 1 + rand(3), '#88ffe157', 4))
  )
}
save('onda', 3200, 180, wave(3), gradient('wave', '#3fcacf', '#1a98b8', '#156493'))
save('espuma', 3200, 180, wave(0), gradient('wave', '#257da3', '#195084', '#14396a', '#14396a'))
