// SPDX-License-Identifier: MIT
import { z } from 'zod'

// Cada objeto tem o próprio grafo. Os identificadores dos nós e das arestas
// são locais, inclusive depois de copiar um objeto ou instanciar um prefab.
export function stateMachineSchema<Clip extends z.ZodType>(clip: Clip) {
  const id = z.string().regex(/^[0-9a-zA-Z_-]{1,80}$/)
  const name = z.string().trim().min(1).max(256)
  const scalar = z.number().min(-1e6).max(1e6)
  const condition = z.object({
    source: z.enum(['speed', 'vx', 'vy', 'vz', 'grounded', 'time', 'cycles', 'score', 'health', 'variable']),
    variable: z.string().trim().max(256),
    op: z.enum(['gt', 'gte', 'lt', 'lte', 'eq', 'neq']),
    value: scalar,
  })
  const edge = z.object({
    id,
    from: id.or(z.literal('*')),
    to: id,
    exit: z.number().min(0).max(3600),
    blend: z.number().min(0).max(60),
    conditions: z.array(condition).max(8),
  })
  return z
    .object({
      version: z.literal(1),
      enabled: z.boolean(),
      suspendedByDirector: z.literal(true).optional(),
      initial: id,
      states: z
        .array(z.object({ id, name, x: scalar, y: scalar, clip }))
        .min(1)
        .max(64),
      transitions: z.array(edge).max(256),
    })
    .superRefine((graph, ctx) => {
      const states = new Set(graph.states.map((n) => n.id))
      const edges = new Set(graph.transitions.map((e) => e.id))
      if (graph.enabled && graph.suspendedByDirector)
        ctx.addIssue({ code: 'custom', message: 'Controlador ativo e suspenso ao mesmo tempo.' })
      if (!states.has(graph.initial) || states.size !== graph.states.length)
        ctx.addIssue({
          code: 'custom',
          message: 'Estado inicial ausente ou identificador de estado repetido.',
        })
      if (edges.size !== graph.transitions.length)
        ctx.addIssue({ code: 'custom', message: 'Identificador de transição repetido.' })
      for (const t of graph.transitions) {
        if ((t.from !== '*' && !states.has(t.from)) || !states.has(t.to) || t.from === t.to)
          ctx.addIssue({ code: 'custom', message: 'Origem ou destino de transição inválido.' })
        if (t.conditions.some((c) => c.source === 'variable' && !c.variable))
          ctx.addIssue({ code: 'custom', message: 'Uma condição precisa do nome da variável da partida.' })
      }
    })
}
