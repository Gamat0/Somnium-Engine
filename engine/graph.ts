// SPDX-License-Identifier: MIT
import { z } from 'zod'
const ref = z.string().regex(/^[\w-]{1,80}$/)
const op = z.enum([
  'base',
  'uv',
  'normal',
  'position',
  'time',
  'color',
  'number',
  'add',
  'subtract',
  'multiply',
  'divide',
  'min',
  'max',
  'abs',
  'step',
  'smooth',
  'mix',
  'dot',
  'power',
  'invert',
  'clamp',
  'fraction',
  'sine',
  'checker',
  'bands',
  'threshold',
  'x',
  'y',
  'z',
  'gray',
  'length',
])
const node = z.object({
  id: ref,
  op,
  x: z.number().min(-10000).max(10000),
  y: z.number().min(-10000).max(10000),
  a: ref.optional(),
  b: ref.optional(),
  value: z.number().min(-10000).max(10000).optional(),
  color: z
    .string()
    .regex(/^#[a-fA-F0-9]{6}$/)
    .optional(),
})
const schema = z.object({ output: ref, nodes: z.array(node).min(1).max(64) })
export type MaterialGraph = z.infer<typeof schema>
const inputs = (key: string) =>
  ['base', 'uv', 'normal', 'position', 'time', 'color', 'number'].includes(key)
    ? 0
    : ['add', 'subtract', 'multiply', 'divide', 'min', 'max', 'step', 'mix', 'dot'].includes(key)
      ? 2
      : 1
function ordered(graph: MaterialGraph) {
  const map = new Map(graph.nodes.map((n) => [n.id, n])),
    done = new Set<string>(),
    pending = new Set<string>()
  if (map.size !== graph.nodes.length) throw Error('Identificador de nó repetido.')
  const list: MaterialGraph['nodes'] = []
  function read(id?: string) {
    if (!id || !map.has(id)) throw Error('Conecte as entradas e a saída do grafo.')
    if (done.has(id)) return
    if (pending.has(id)) throw Error('Ciclo no grafo do material.')
    pending.add(id)
    const n = map.get(id)!
    if (inputs(n.op) > 0) read(n.a)
    if (inputs(n.op) > 1) read(n.b)
    pending.delete(id)
    done.add(id)
    list.push(n)
  }
  read(graph.output)
  for (const n of graph.nodes) read(n.id)
  return list
}
export const graphSchema = schema.superRefine((graph, ctx) => {
  try {
    ordered(graph)
  } catch (error) {
    ctx.addIssue({ code: 'custom', message: error instanceof Error ? error.message : 'Grafo inválido.' })
  }
})
const num = (n: number) => (Number.isFinite(n) ? n.toFixed(7) : '0.0')
function rgb(color: string) {
  const c = [1, 3, 5].map((i) => parseInt(color.slice(i, i + 2), 16) / 255)
  return 'vec3(' + c.map((v) => num(v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4)).join(',') + ')'
}
// O Player Web executa as mesmas operações lineares do gerador HLSL nativo.
// Só os nomes locais criados aqui e os literais numéricos são emitidos no programa.
export function webGraph(input: MaterialGraph) {
  const graph = graphSchema.parse(input)
  const vars = new Map<string, string>()
  const lines: string[] = []
  for (const n of ordered(graph)) {
    const name = 'sg' + vars.size,
      a = vars.get(n.a || '') || 'vec3(0.0)',
      b = vars.get(n.b || '') || 'vec3(0.0)',
      f = num(n.value ?? 1)
    const expressions: Record<typeof n.op, string> = {
      base: 'diffuseColor.rgb',
      uv: 'vec3(sgUV,0.0)',
      normal: 'normalize(sgNormal)*0.5+0.5',
      position: 'sgPosition',
      time: 'vec3(sgTime*' + f + ')',
      color: rgb(n.color || '#ffffff'),
      number: 'vec3(' + f + ')',
      add: a + '+' + b,
      subtract: a + '-' + b,
      multiply: a + '*' + b,
      divide: a + '/max(abs(' + b + '),0.0001)*sign(' + b + ')',
      min: 'min(' + a + ',' + b + ')',
      max: 'max(' + a + ',' + b + ')',
      abs: 'abs(' + a + ')',
      step: 'step(' + a + ',' + b + ')',
      smooth: 'smoothstep(0.0,1.0,' + a + ')',
      mix: 'mix(' + a + ',' + b + ',clamp(' + f + ',0.0,1.0))',
      dot: 'vec3(dot(' + a + ',' + b + '))',
      power: 'pow(max(abs(' + a + '),0.0001),vec3(clamp(' + f + ',-16.0,16.0)))',
      invert: '1.0-' + a,
      clamp: 'clamp(' + a + ',0.0,1.0)',
      fraction: 'fract(' + a + ')',
      sine: 'sin(' + a + '*' + f + ')*0.5+0.5',
      checker: 'vec3(fract((floor(' + a + '.x*' + f + ')+floor(' + a + '.y*' + f + '))*0.5)*2.0)',
      bands: 'vec3(step(0.5,fract(' + a + '.x*' + f + ')))',
      threshold: 'step(' + f + ',' + a + ')',
      x: a + '.xxx',
      y: a + '.yyy',
      z: a + '.zzz',
      gray: 'vec3(dot(' + a + ',vec3(0.2126,0.7152,0.0722)))',
      length: 'vec3(length(' + a + '))',
    }
    lines.push('vec3 ' + name + ' = ' + expressions[n.op] + ';')
    vars.set(n.id, name)
  }
  return lines.join('\n') + '\ndiffuseColor.rgb=clamp(' + vars.get(graph.output) + ',0.0,65504.0);\n'
}
