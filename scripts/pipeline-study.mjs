// SPDX-License-Identifier: MIT
// Monta o Laboratório de luz com três cenas da Somnium que compartilham recursos.
import { readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import assert from 'node:assert/strict'
const source = process.argv[2]
if (!source) throw Error('Indique a pasta com Pipelines.somnium, Volume-URP.somnium e Volume-HDRP.somnium.')
const studies = ['Pipelines', 'Volume-URP', 'Volume-HDRP'].map((name) =>
  JSON.parse(readFileSync(join(source, name + '.somnium'), 'utf8')),
)
const project = structuredClone(studies[0])
project.name = 'Laboratório de luz'
project.goal =
  '1    Materiais     •     2    Volume URP     •     3    Volume HDRP     •     Espaço    Alternar'
project.scenes = studies.map((study, i) => {
  const ids = new Map()
  for (const key of ['assets', 'materials']) {
    assert.equal(study[key].length, project[key].length)
    for (const ref of study[key]) {
      const target = project[key].find((a) => a.name === ref.name)
      assert.ok(target, ref.name)
      if (key === 'assets') assert.equal(ref.data, target.data, ref.name)
      ids.set(ref.id, target.id)
    }
  }
  // As três cenas vieram de pacotes separados. Somente recursos idênticos são compartilhados.
  const replace = (obj) => JSON.parse(JSON.stringify(obj, (_, v) => ids.get(v) ?? v))
  for (const mat of study.materials)
    assert.deepEqual(
      replace(mat),
      project.materials.find((x) => x.name === mat.name),
    )
  const s = replace(study.scenes.find((s) => s.id === study.start))
  const camera = s.entities.find((o) => o.id === s.camera)
  assert.equal(s.entities.filter((o) => o.mesh).length, 6)
  assert.equal(s.volumes?.length ?? 0, i === 0 ? 0 : 2)
  s.editorView = {
    position: camera.position,
    rotation: camera.rotation,
    camera: { ...camera.camera, fov: 41 },
  }
  s.name = ['Materiais', 'Volume URP', 'Volume HDRP'][i]
  return s
})
project.start = project.scenes[0].id
writeFileSync('art/pipelines.json', JSON.stringify(project, null, 2) + '\n')
console.log('Três cenas, seis materiais e sete mapas convertidos.')
