// SPDX-License-Identifier: MIT
import { z } from 'zod'

// Dados de autoria. O jogo usa o animator comum gravado em cada destino.
// Manter IDs pendentes permite religar uma faixa após a exclusão do objeto.
export function directorSchema<Clip extends z.ZodType>(clip: Clip) {
  const id = z.string().regex(/^[0-9a-zA-Z_-]{1,80}$/)
  const name = z.string().trim().min(1).max(256)
  const time = z.number().min(0).max(3600)
  const duration = z.number().min(0.01).max(3600)
  const scalar = z.number().min(-1e6).max(1e6)
  const pose = z.tuple([scalar, scalar, scalar])
  const binding = {
    target: id,
    label: name,
    enabled: z.boolean(),
    original: clip.nullable(),
    hash: z.string().regex(/^[a-fA-F0-9]{64}$/),
  }
  const block = z.object({
    id,
    name,
    start: time,
    duration,
    repeats: z.int().min(1).max(128),
    reverse: z.boolean(),
    clip,
  })
  const shot = z.object({
    id,
    name,
    source: id.or(z.literal('')),
    time,
    ease: z.enum(['step', 'linear', 'smooth']),
    blend: time,
    position: pose,
    rotation: pose,
  })
  return z.object({
    version: z.literal(1),
    duration,
    loop: z.boolean(),
    tracks: z.array(z.object({ ...binding, id, blocks: z.array(block).max(512) })).max(256),
    camera: z
      .object({ ...binding, previous: id.or(z.literal('')), shots: z.array(shot).max(800) })
      .nullable(),
  })
}
