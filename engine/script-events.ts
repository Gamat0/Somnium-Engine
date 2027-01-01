// SPDX-License-Identifier: MIT
import type { Entity, Scene } from './model'
import type { EventMethod, ScriptType } from './managed'

export function eventMethods(
  entity: Entity,
  metadata: (id: string) => ScriptType | undefined,
  nativeMethods?: Record<string, EventMethod[]>,
  scene?: Scene,
) {
  const groups: { component: string; label: string; methods: EventMethod[] }[] = []
  const scripts = (entity.components ?? []).map((part) => ({ part, type: metadata(part.script) }))
  nativeMethods ??= scripts.find(({ type }) => type?.nativeMethods)?.type?.nativeMethods
  const native = (name: string, available: unknown = true) => {
    const component = '$' + name
    const methods = nativeMethods?.[component]
    if (available && methods?.length) groups.push({ component, label: name, methods })
  }
  native('GameObject')
  native('Transform')
  native('Renderer', !!entity.mesh)
  native('Light', !!entity.light)
  if (entity.collider?.joint?.kind === 'hinge' && scene)
    native(scene.mode === '2D' ? 'HingeJoint2D' : 'HingeJoint')
  native('AudioSource', !!entity.sound)
  native('Animator', !!entity.animator || !!entity.stateMachine?.enabled)
  native('Camera', !!entity.camera)
  native('UIElement', !!entity.ui)
  native('Volume', !!scene?.volumes?.some((volume) => volume.owner === entity.id))
  for (const { part, type } of scripts) {
    if (!type?.methods?.length) continue
    const same = scripts.filter((s) => s.type?.name === type.name)
    const suffix = same.length > 1 ? ' (' + (same.findIndex((s) => s.part === part) + 1) + ')' : ''
    groups.push({ component: part.id, label: type.name + suffix, methods: type.methods })
  }
  return groups
}
