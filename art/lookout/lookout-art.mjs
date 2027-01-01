// SPDX-License-Identifier: MIT
// Matrizes vetoriais originais. Rode node art/lookout/lookout-art.mjs para recriar os PNG.
import { Resvg } from '@resvg/resvg-js'
import { writeFileSync } from 'node:fs'

function draw(name, content, width = 256, height = width) {
  const svg =
    '<svg xmlns="http://www.w3.org/2000/svg" width="' +
    width +
    '" height="' +
    height +
    '" viewBox="0 0 ' +
    width +
    ' ' +
    height +
    '">' +
    content +
    '</svg>'
  writeFileSync(new URL(name + '.png', import.meta.url), new Resvg(svg).render().asPng())
}
const array = (count, f) => Array.from({ length: count }, (_, i) => f(i)).join('')
const radial = (n, f) => array(n, (i) => '<g transform="rotate(' + (360 * i) / n + ')">' + f(i) + '</g>')
const ring = (r, color, width = 1) =>
  '<circle r="' + r + '" fill="none" stroke="' + color + '" stroke-width="' + width + '"/>'
const disk = (r, color) => '<circle r="' + r + '" fill="' + color + '"/>'
const rosette =
  radial(8, () => '<path d="M-5 0L0 -25L5 0" fill="#157687"/><path d="M0 -6L0 -25L5 0" fill="#253f66"/>') +
  disk(5, '#d8a05b')
draw(
  'mosaico',
  '<rect width="256" height="256" fill="#b8aa91"/>' +
    array(
      4,
      (i) =>
        '<g transform="translate(' +
        ((i % 2) * 128 + 64) +
        ' ' +
        (Math.floor(i / 2) * 128 + 64) +
        ')">' +
        '<rect x="-63" y="-63" width="126" height="126" rx="3" fill="' +
        ['#f6e9d0', '#ebdfc9', '#eee1c9', '#ffefd6'][i] +
        '" stroke="#fff3d8"/>' +
        '<rect x="-59" y="-59" width="118" height="118" fill="none" stroke="#d5bb9b"/>' +
        radial(4, () => '<path d="M50 62h12V50Z" fill="#ad704a"/>') +
        '</g>',
    ) +
    '<g transform="translate(128 128)">' +
    disk(27, '#fff0d7') +
    ring(27, '#af7040', 2) +
    rosette +
    '</g>',
)
draw(
  'friso',
  '<rect width="256" height="64" fill="#1b465e"/><path d="M0 6H256 M0 58H256" stroke="#f6b957" stroke-width="6"/>' +
    array(
      4,
      (i) =>
        '<g transform="translate(' +
        (i * 64 + 32) +
        ' 32)"><path d="M-32 0L0 -23L32 0L0 23Z" fill="#349193" stroke="#ecdbc5" stroke-width="3"/><g transform="scale(.7)">' +
        rosette +
        '</g></g>',
    ),
  256,
  64,
)
draw(
  'cupula',
  '<rect width="256" height="256" fill="#14889e"/>' +
    array(
      8,
      (i) =>
        '<rect x="' +
        i * 32 +
        '" width="32" height="256" fill="' +
        ['#207d99', '#278fa3', '#25889f', '#308fa7'][i % 4] +
        '"/>',
    ) +
    array(16, (i) => '<path d="M0 ' + i * 16 + 'H256" stroke="#195e7f"/>') +
    '<path d="M2 0V256 M254 0V256" stroke="#174661" stroke-width="5"/><path d="M4 0V256 M252 0V256" stroke="#ffe19c" stroke-width="3"/>',
)
draw(
  'mostrador',
  '<defs><radialGradient id="azul"><stop stop-color="#2b99a0"/><stop offset="1" stop-color="#0b2545"/></radialGradient></defs><g transform="translate(192 192)">' +
    disk(191, 'url(#azul)') +
    ring(187, '#f9cb77', 4) +
    ring(175, '#8cdada', 2) +
    ring(128, '#ffce76', 3) +
    ring(121, '#51b7ba', 2) +
    radial(
      64,
      (i) =>
        '<path d="M0 -' +
        (i % 4 ? 156 : 140) +
        'V-169" stroke="' +
        (i % 4 ? '#b8e3ec' : '#ffc261') +
        '" stroke-width="' +
        (i % 4 ? 2 : 6) +
        '"/>',
    ) +
    radial(
      16,
      (i) =>
        '<path d="M0 0L-14 -45L0 -' +
        (i % 2 ? 86 : 115) +
        'L14 -45Z" fill="#125775" stroke="#4ca1b2" stroke-width="2"/>',
    ) +
    radial(4, () => '<circle cy="-137" r="17" fill="#081730" stroke="#dab477" stroke-width="3"/>') +
    ring(45, '#e6b75b', 3) +
    disk(38, '#0c3149') +
    '</g>',
  384,
)
draw(
  'estrela',
  '<g transform="translate(64 64)">' +
    radial(8, (i) => '<path d="M-14 0L0 -' + (i % 2 ? 39 : 64) + 'L14 0Z" fill="#ffae28"/>') +
    radial(4, () => '<path d="M-9 0L0 -54L9 0Z" fill="#fff7c5"/>') +
    disk(14, '#fffffc') +
    '</g>',
  128,
)
draw(
  'aura',
  '<defs><radialGradient id="luz"><stop stop-color="white"/><stop offset=".24" stop-color="white" stop-opacity=".6"/><stop offset=".6" stop-color="white" stop-opacity=".15"/><stop offset="1" stop-color="white" stop-opacity="0"/></radialGradient></defs><rect width="128" height="128" fill="url(#luz)"/>',
  128,
)
let seed = 123
const rand = () => (seed = (seed * 16807) % 2147483647) / 2147483647
draw(
  'mar',
  '<rect width="256" height="256" fill="#27a6b7"/>' +
    array(190, (i) => {
      const x = Math.floor(rand() * 256),
        y = Math.floor(rand() * 256),
        width = Math.floor(rand() * 41 + 3)
      return [x, x - 256]
        .map(
          (u) =>
            '<path d="M' +
            u +
            ' ' +
            y +
            ' q3 -2 ' +
            width +
            ' 0 q-6 2 -' +
            width +
            ' 0" fill="' +
            (i % 7 ? '#198bac' : '#afffe9') +
            '" opacity=".68"/>',
        )
        .join('')
    }),
)
// As janelas usam o próprio material para evitar dezenas de pequenas malhas no horizonte.
draw(
  'fachada',
  '<rect width="128" height="128" fill="#fff0d3"/><path d="M0 9H128 M0 70H128" stroke="#cd8557" stroke-width="7"/>' +
    array(
      2,
      (i) =>
        '<g transform="translate(' +
        (17 + i * 61) +
        ' 25)"><path d="M0 31V12a15 12 0 0 1 30 0v19Z" fill="#0a3a58" stroke="#36889a" stroke-width="4"/><path d="M-6 33H36" stroke="#07556c" stroke-width="6"/></g>',
    ) +
    '<path d="M46 128V95a18 16 0 0 1 36 0V128Z" fill="#055168"/>',
  128,
)
