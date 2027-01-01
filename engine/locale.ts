// O projeto guarda chaves de texto, não HTML. O primeiro idioma é a reserva.
import type { Project } from './model'
export type Table = Project['translations']
export const initialTable = () => ({
  locales: ['pt-BR'],
  rows: [] as Array<{ key: string; values: string[] }>,
})
export function localeCode(raw: string) {
  try {
    return Intl.getCanonicalLocales(raw.trim())[0] ?? ''
  } catch {
    return ''
  }
}
export function languageName(code: string) {
  try {
    return new Intl.DisplayNames([code], { type: 'language' }).of(code) ?? code
  } catch {
    return code
  }
}
export function checkTable(table: Table) {
  const ids = new Set<string>()
  for (const lang of table.locales) {
    const key = localeCode(lang)
    if (!key || ids.has(key)) throw Error('Idioma inválido ou repetido — ' + lang)
    ids.add(key)
  }
  const keys = new Set<string>()
  for (const r of table.rows) {
    if (keys.has(r.key)) throw Error('Chave de idioma repetida — @' + r.key)
    if (r.values.length !== table.locales.length) throw Error('Faltam colunas em @' + r.key)
    keys.add(r.key)
  }
}
const lookup = new WeakMap<Table, Map<string, string[]>>()
export function translate(p: Project, text: string, language = p.translations.locales[0]) {
  if (!text.startsWith('@')) return text
  if (text.startsWith('@@')) return text.slice(1)
  const table = p.translations
  let rows = lookup.get(table)
  if (!rows) {
    rows = new Map(table.rows.map((r) => [r.key, r.values]))
    lookup.set(table, rows)
  }
  const result = rows.get(text.slice(1))
  return result?.[table.locales.indexOf(language)] || result?.[0] || text
}

const ui = {
  quality: ['Resolução 3D', '3D resolution', 'Resolución 3D'],
  auto: ['Automática', 'Automatic', 'Automática'],
  performance: ['Desempenho', 'Performance', 'Rendimiento'],
  full: ['Alta resolução', 'High resolution', 'Alta resolución'],
  paused: ['Jogo pausado', 'Game paused', 'Juego en pausa'],
  resume: ['Continuar', 'Resume', 'Continuar'],
  restart: ['Jogar novamente', 'Play again', 'Jugar de nuevo'],
  language: ['Idioma', 'Language', 'Idioma'],
  volume: ['Volume', 'Volume', 'Volumen'],
  win: ['Você venceu!', 'You won!', '¡Ganaste!'],
  lose: ['Fim de jogo', 'Game over', 'Fin del juego'],
  up: ['Mover para cima', 'Move up', 'Subir'],
  down: ['Mover para baixo', 'Move down', 'Bajar'],
  left: ['Esquerda', 'Left', 'Izquierda'],
  right: ['Direita', 'Right', 'Derecha'],
  jump: ['Pular', 'Jump', 'Saltar'],
  fire: ['Disparar', 'Fire', 'Disparar'],
  use: ['Interagir', 'Interact', 'Interactuar'],
  pause: ['Pausar', 'Pause', 'Pausa'],
}
export function interfaceText(p: Project, language: string, key: keyof typeof ui) {
  const id = '@somnium-' + key
  const translated = translate(p, id, language)
  if (translated !== id) return translated
  const base = language.split('-')[0].toLowerCase()
  return ui[key][base === 'pt' ? 0 : base === 'es' ? 2 : 1]
}
