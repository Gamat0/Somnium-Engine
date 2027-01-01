// SPDX-License-Identifier: MIT
import { z } from 'zod'

const name = /^[A-Za-z0-9_.-]{1,80}$/
const reserved = new Set(['time', 'score', 'health'])
const validName = (s: string) => name.test(s) && !reserved.has(s)
const number = (s: string) =>
  /^[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?$/.test(s.trim()) && Number.isFinite(Number(s))
const operand = (s: string) => number(s) || /^\{[A-Za-z0-9_.-]+\}$/.test(s)
const objectActions = new Set([
  'destroy',
  'enable',
  'disable',
  'toggle',
  'sound',
  'move',
  'velocity',
  'color',
  'animate',
])

function validAction(action: string, target: string, value: string, detached: boolean) {
  if (detached && (target || !objectActions.has(action))) return false
  if (action === 'scene' || action === 'spawn') return !!target && target !== '$player'
  if (!objectActions.has(action) && target) return false
  const s = value.trim()
  if (s.startsWith('@') && s.length > 1) return true
  switch (action) {
    case 'add':
    case 'damage':
      return operand(s) && (action !== 'damage' || Number(s) !== 0)
    case 'velocity':
    case 'move': {
      const parts = s.split(/[ ,]+/).filter(Boolean)
      return parts.length >= 1 && parts.length <= 3 && parts.every(operand)
    }
    case 'set': {
      const pair = s.split('=')
      return pair.length === 2 && validName(pair[0].trim()) && operand(pair[1].trim())
    }
    case 'color':
      return /^#[\da-f]{6}$/i.test(value)
    default:
      return true
  }
}

// Não há interpretação de código. As opções de evento e ação vêm dos mesmos
// catálogos das regras. Um fluxo termina em uma porta vazia e nunca forma ciclo.
export function logicSchema<
  const E extends readonly [string, ...string[]],
  const A extends readonly [string, ...string[]],
>(events: E, actions: A) {
  const id = z.string().regex(/^[0-9a-zA-Z_-]{1,80}$/)
  const link = id.or(z.literal(''))
  const text = z.string().max(256)
  const scalar = z.number().min(-1e6).max(1e6)
  const input = z
    .object({
      source: z.enum([
        'constant',
        'variable',
        'score',
        'health',
        'time',
        'x',
        'y',
        'z',
        'speed',
        'vx',
        'vy',
        'vz',
        'grounded',
      ]),
      value: scalar,
      variable: z.string().max(80),
    })
    .refine((v) => v.source !== 'variable' || validName(v.variable))
  const shared = { id, x: scalar, y: scalar, next: link }
  const node = z.discriminatedUnion('kind', [
    z.object({ ...shared, kind: z.literal('event'), when: z.enum(events), test: text, once: z.boolean() }),
    z.object({
      ...shared,
      kind: z.literal('action'),
      action: z.enum(actions),
      target: link.or(z.literal('$player')),
      value: text,
      detached: z.literal(true).optional(),
    }),
    z.object({
      ...shared,
      kind: z.literal('branch'),
      left: input,
      op: z.enum(['gt', 'gte', 'lt', 'lte', 'eq', 'neq']),
      right: input,
      otherwise: link,
    }),
    z.object({
      ...shared,
      kind: z.literal('variable'),
      name: z.string().refine(validName),
      operation: z.enum(['set', 'add', 'subtract', 'multiply', 'divide', 'min', 'max']),
      right: input,
    }),
    z.object({ ...shared, kind: z.literal('wait'), seconds: z.number().min(0.01).max(3600) }),
  ])
  return z
    .object({
      version: z.literal(1),
      enabled: z.boolean(),
      nodes: z.array(node).min(1).max(128),
    })
    .superRefine((graph, ctx) => {
      if (graph.nodes.length > 128) return
      const fail = (message: string) => ctx.addIssue({ code: 'custom', message })
      const all = new Map(graph.nodes.map((n) => [n.id, n]))
      if (all.size !== graph.nodes.length) fail('Identificador de bloco repetido.')
      const entries = graph.nodes.filter((n) => n.kind === 'event').length
      if (entries > 24 || (graph.enabled && !entries)) fail('Um grafo ativo precisa de 1 a 24 eventos.')
      for (const n of graph.nodes) {
        if (n.kind === 'event') {
          if (
            (n.when === 'key' && !n.test.trim()) ||
            (n.when === 'timer' && (!number(n.test) || Number(n.test) <= 0)) ||
            (n.when === 'score' && !number(n.test))
          )
            fail('Evento inválido.')
        }
        if (n.kind === 'action' && !validAction(n.action, n.target, n.value, !!n.detached))
          fail('Valor ou referência de ação inválidos.')
        if (
          n.kind === 'variable' &&
          n.operation === 'divide' &&
          n.right.source === 'constant' &&
          n.right.value === 0
        )
          fail('Divisão por zero.')
      }
      const visited = new Set<string>(),
        path = new Set<string>()
      function walk(key: string): boolean {
        if (!key || visited.has(key)) return true
        const n = all.get(key)
        if (!n || path.has(key) || n.kind === 'event') return false
        path.add(key)
        if (!walk(n.next) || (n.kind === 'branch' && !walk(n.otherwise))) return false
        path.delete(key)
        visited.add(key)
        return true
      }
      for (const n of graph.nodes) {
        if (!walk(n.kind === 'event' ? n.next : n.id)) {
          fail('Ligação inválida, sem destino ou circular.')
          break
        }
      }
    })
}
