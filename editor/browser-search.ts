// SPDX-License-Identifier: MIT
import type { Component, Entity } from '../engine/model'
import { componentNames, shapeNames } from './catalog'

const normalize = (text: string) =>
  text
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .trim()
const fields = {
  t: 'type',
  tipo: 'type',
  c: 'components',
  componente: 'components',
  tag: 'tags',
  estado: 'states',
  is: 'states',
} as const
type Group = (typeof fields)[keyof typeof fields]
export type SearchItem = {
  name: string
  type: string[]
  components?: string[]
  tags?: string[]
  states?: string[]
}

// Termos simples são parciais. Filtros qualificados usam valores exatos,
// inclusive nomes entre aspas, para separar por exemplo "ativo" e "inativo".
export function parseFilter(text: string) {
  const words = normalize(text).match(/(?:[^\s"]+|"[^"]*"?)+/g) ?? []
  return words
    .map((token) => {
      const key = token.split(':')[0]
      const field: Group | undefined =
        token.includes(':') && Object.hasOwn(fields, key) ? fields[key as keyof typeof fields] : undefined
      return { field, value: (field ? token.slice(key.length + 1) : token).replaceAll('"', '') }
    })
    .filter((term) => term.value)
}
export function matchesTerms(terms: ReturnType<typeof parseFilter>, item: SearchItem) {
  let combined = ''
  return terms.every(({ field, value }) => {
    if (field) return item[field]?.some((v) => normalize(v) === value)
    combined ||= normalize(
      [item.name, ...item.type, ...(item.tags ?? []), ...(item.components ?? [])].join(' '),
    )
    return combined.includes(value)
  })
}
export function componentTerms(o: Entity, scripts: Map<string, string>) {
  const values: string[] = []
  for (const key of Object.keys(componentNames) as Component[])
    if (o[key]) values.push(key, componentNames[key][0])
  if (o.components?.length) {
    values.push('C#', 'script C#')
    for (const c of o.components) {
      const name = scripts.get(c.script)
      if (name) values.push(name, name.replace(/\.cs$/i, ''))
    }
  }
  return values
}
export function objectTypes(o: Entity) {
  const shape = o.mesh?.shape
  return [
    ...(shape ? [shape, shapeNames[shape][0], 'malha'] : []),
    ...(o.prefab ? ['prefab'] : []),
    ...(o.components?.length ? ['C#'] : []),
    ...(o.camera ? ['Câmera'] : []),
    ...(o.light ? ['Luz'] : []),
    ...(o.ui ? ['Interface'] : []),
    ...(!o.mesh && !o.camera && !o.light && !o.ui ? ['vazio'] : []),
  ]
}
export function token(field: string, label: string) {
  return field + ':' + (/\s/.test(label) ? '"' + label + '"' : label)
}
