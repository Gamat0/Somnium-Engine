// SPDX-License-Identifier: MIT
import { build } from 'esbuild'
import { Resvg } from '@resvg/resvg-js'
import fs from 'node:fs'
import '../art/studio.mjs'
import '../art/identity.mjs'
import skybox from './skybox-example.mjs'

const out = 'build/d3d12/Library/'
fs.mkdirSync(out, { recursive: true })
await build({
  stdin: {
    contents: `export {makeProject, templates} from './editor/templates'
      export {templateLooks} from './editor/template-looks'
      export {forestStudy} from './editor/forest'
      export {hangarStudy} from './editor/hangar'
      export {duetStudy} from './editor/duet'
      export {impactStudy, pipelineStudy, torqueStudy} from './editor/labs'
      export {pendulumStudy} from './editor/pendulum-study'
      export {defaults, shapes, entity} from './engine/model'`,
    resolveDir: process.cwd(),
    loader: 'ts',
  },
  outfile: 'build/templates-windows.mjs',
  bundle: true,
  platform: 'node',
  format: 'esm',
  loader: { '.png': 'dataurl', '.cs': 'text' },
})
const model = await import('../build/templates-windows.mjs')
fs.writeFileSync(out + 'skybox.somnium', JSON.stringify(skybox))
fs.writeFileSync(out + 'impact.somnium', JSON.stringify(model.impactStudy()))
fs.writeFileSync(out + 'torque.somnium', JSON.stringify(model.torqueStudy()))
fs.writeFileSync(out + 'pendulum.somnium', JSON.stringify(model.pendulumStudy()))
fs.writeFileSync(
  out + 'pipelines.somnium',
  JSON.stringify(model.pipelineStudy(JSON.parse(fs.readFileSync('art/pipelines.json', 'utf8')))),
)
fs.writeFileSync(out + 'forest.somnium', JSON.stringify(model.forestStudy()))
fs.writeFileSync(
  out + 'hangar.somnium',
  JSON.stringify(model.hangarStudy(fs.readFileSync('art/guide/Guia.glb', 'base64'))),
)
fs.copyFileSync('art/observatory.json', out + 'observatory.somnium')
fs.writeFileSync(
  out + 'duet.somnium',
  JSON.stringify(model.duetStudy(fs.readFileSync('art/guide/Guia.glb', 'base64'))),
)
for (const { key, name } of model.templates)
  fs.writeFileSync(out + key + '.somnium', JSON.stringify(model.makeProject(key, name)))
fs.writeFileSync(
  out + 'catalog.json',
  JSON.stringify({
    templates: model.templates,
    looks: model.templateLooks,
    shapes: model.shapes,
    defaults: model.defaults(),
    entity: model.entity('Objeto'),
  }),
)
fs.copyFileSync('build/art/identity.png', out + 'horizon.png')
fs.copyFileSync('art/components/Girar.cs', out + 'Girar.txt')
fs.copyFileSync('art/components/Atelie.cs', out + 'Atelie.txt')
for (const name of ['mark-small', 'wordmark', 'engine', 'scene-2d', 'scene-3d']) {
  const svg = fs.readFileSync('art/' + name + '.svg')
  const width = name.startsWith('scene') ? 640 : 360
  fs.writeFileSync(
    out + name + '.png',
    new Resvg(svg, { fitTo: { mode: 'width', value: width } }).render().asPng(),
  )
}
console.log('Modelos .somnium e biblioteca do editor Windows prontos.')
