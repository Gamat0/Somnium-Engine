// SPDX-License-Identifier: MIT
import { applyTemplateLook, templateLooks } from '../editor/template-looks'
import type { Project } from '../engine/model'

// O fragmento escolhe um nome fechado do catálogo. Não aceita dados de cena.
export function SOMNIUM_EXAMPLE_LOOK(project: Project) {
  const look = templateLooks.find(({ key }) => location.hash === '#estilo=' + key)
  if (!look?.profile) return
  applyTemplateLook(project, look.key)
  document.title += ' · ' + look.name
}
