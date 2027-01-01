// SPDX-License-Identifier: MIT
// Uma origem vetorial para a interface, a exportação e os ícones do Windows.
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs'
import { Resvg } from '@resvg/resvg-js'

const read = (key) =>
  readFileSync('art/' + key + '.svg', 'utf8')
    .replace(/<svg[^>]*>|<\/svg>/g, '')
    .trim()
const mark = read('mark')
const micro = read('mark-small')
const name = read('wordmark')
const engine = read('engine')
export const ink = '#0B1021'
const paper = '#FAFAF6'
function paint(content, theme) {
  if (theme === 'color') return content
  if (theme === 'light') {
    return content
      .replaceAll(paper, ink)
      .replaceAll('#5CFCF5', '#00899B')
      .replaceAll('#5DEDF9', '#0076B6')
      .replaceAll('#65ADFF', '#305CD4')
      .replaceAll('#747CFF', '#4A39C4')
      .replaceAll('#58ACFF', '#305CD4')
  }
  if (theme !== 'white' && theme !== 'ink') throw Error('Variante de marca inválida.')
  return content
    .replace(/<defs>[\s\S]*?<\/defs>/g, '')
    .replace(/fill="[^"]+"/g, 'fill="' + (theme === 'white' ? '#FFFFFF' : ink) + '"')
}
function canvas(w, h, content, alt) {
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${w} ${h}" role="img" aria-label="${alt}">\n${content}\n</svg>\n`
}
const place = (body, x, y, scale = 1) => `<g transform="translate(${x} ${y}) scale(${scale})">\n${body}\n</g>`
export function artwork(style = 'horizontal', theme = 'color') {
  const elements = (body) => paint(body, theme)
  if (style === 'symbol') return canvas(400, 400, elements(mark), 'Somnium')
  if (style === 'name') return canvas(1080, 164, elements(name), 'Somnium')
  if (style === 'horizontal')
    return canvas(
      1530,
      400,
      elements([mark, place(name, 436, 68), place(engine, 656, 268)].join('\n')),
      'Somnium Engine',
    )
  if (style === 'vertical')
    return canvas(
      1120,
      844,
      elements([place(mark, 320, 8, 1.2), place(name, 20, 550), place(engine, 240, 760)].join('\n')),
      'Somnium Engine',
    )
  throw Error('Composição de marca inválida.')
}
export function cover(light = false) {
  const body = artwork('horizontal', light ? 'light' : 'color').replace(/<svg[^>]*>|<\/svg>/g, '')
  return canvas(
    1800,
    900,
    `<rect width="1800" height="900" fill="${light ? paper : ink}"/>\n` + place(body, 135, 250),
    'Somnium Engine',
  )
}
export function icon(compact = false) {
  // A abertura da estrela e as pontas do S precisam de mais espaço na barra de tarefas.
  const backing = compact
    ? `<rect width="400" height="400" rx="88" fill="${ink}"/>`
    : `<rect x="2" y="2" width="396" height="396" rx="88" fill="${ink}" stroke="#334063" stroke-width="4"/>`
  return canvas(
    400,
    400,
    backing + '\n' + (compact ? place(micro, 12, 12, 0.94) : place(mark, 36, 36, 0.82)),
    'Somnium',
  )
}
export const render = (svg, width) =>
  new Resvg(svg, { fitTo: { mode: 'width', value: width } }).render().asPng()
export const sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
export function windowsIcon() {
  const head = Buffer.alloc(6 + sizes.length * 16)
  head.writeUInt16LE(1, 2)
  head.writeUInt16LE(sizes.length, 4)
  let offset = head.length
  const images = sizes.map((size, i) => {
    const data = render(icon(size <= 24), size)
    const pos = 6 + i * 16
    head[pos] = head[pos + 1] = size % 256
    head.writeUInt16LE(1, pos + 4)
    head.writeUInt16LE(32, pos + 6)
    head.writeUInt32LE(data.length, pos + 8)
    head.writeUInt32LE(offset, pos + 12)
    offset += data.length
    return data
  })
  return Buffer.concat([head, ...images])
}
export function makeIcons() {
  mkdirSync('build/art', { recursive: true })
  writeFileSync('build/art/favicon.svg', icon(true))
  writeFileSync('native/icon.ico', windowsIcon())
}
