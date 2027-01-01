// SPDX-License-Identifier: MIT
import type { Entity } from './model'

// Portas internas usam IDs locais do grafo. Apenas destinos de ação apontam
// para a cena, para outra entidade ou para um prefab.
export function logicActions(entity?: Pick<Entity, 'logic'>) {
  return entity?.logic?.nodes.filter((n) => n.kind === 'action') ?? []
}
export function relinkAction(node: ReturnType<typeof logicActions>[number], target: string) {
  // Uma referência externa perdida nunca passa a significar "eu mesmo".
  if (!target && node.target) node.detached = true
  if (target) delete node.detached
  node.target = target
}
