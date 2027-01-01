// SPDX-License-Identifier: MIT
// Uso: node scripts/input-lab.mjs [pasta da distribuição Windows] [pasta de saída]
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs'
import { resolve, join } from 'node:path'
import { randomUUID as id } from 'node:crypto'
import { spawnSync } from 'node:child_process'
import assert from 'node:assert/strict'
const version = JSON.parse(readFileSync('package.json')).version
const root = resolve(process.argv[2] ?? 'dist/Windows-' + version)
const dest = resolve(process.argv[3] ?? 'reports/Somnium-Input')
const read = (name) => JSON.parse(readFileSync(join(root, 'Library', name)))
const p = read('flat.somnium')
const catalog = read('catalog.json'),
  scene = p.scenes[0]
p.id = id()
p.name = 'Laboratório de Entrada'
p.updated = Date.now()
p.width = 1280
p.height = 720
p.goal = ''
scene.name = 'Painel de entrada'
scene.background = '#0c1624'
const ink = '#eaf4ff',
  muted = '#9db3ca',
  cyan = '#47ded4',
  orange = '#ffb76c',
  board = '#142338'
function item(
  name,
  text,
  x,
  y,
  width,
  height,
  size,
  color = ink,
  back = '',
  align = 'center',
  type = 'label',
) {
  const obj = {
    ...structuredClone(catalog.entity),
    id: id(),
    name,
    ui: {
      ...catalog.defaults.ui,
      text,
      x,
      y,
      width,
      height,
      size,
      color,
      align,
      type,
      background: back || board,
      opacity: back ? 1 : 0,
    },
  }
  scene.entities.push(obj)
  return obj
}
const header = item('Painel', 'LABORATÓRIO DE ENTRADA', 31, 10, 50, 10, 29, ink, '', 'left')
item('Linha', '', 50, 17, 88, 0.24, 12, ink, '#254360')
item('Tipo', 'SOMNIUM     /     INPUT', 81, 10, 26, 7, 16, cyan, board)
item('Eixo', 'Deslocar', 20, 24, 28, 8, 26, ink, '', 'left')
item(
  'Comandos',
  'A   /   D     •     Setas     •     Analógico esquerdo',
  66,
  24,
  56,
  7,
  18,
  muted,
  '',
  'right',
)
for (const [key, y, color] of [
  ['GetAxis', 36, cyan],
  ['GetAxisRaw', 48, orange],
]) {
  item('Método ' + key, key, 15, y, 18, 8, 20, color, '', 'left')
  item('Barra ' + key, '50', 54, y, 55, 3, 12, color, '#22374d', 'center', 'bar')
  item('Centro ' + key, '', 54, y, 0.18, 5, 12, ink, '#e4ecff')
  item('Valor ' + key, '0%', 89, y, 10, 7, 24, color, board)
}
for (const [label, x] of [
  ['−1', 26.5],
  ['0', 54],
  ['+1', 81.5],
])
  item('Marca ' + label, label, x, 54, 5, 5, 14, muted)
for (const [name, x, label] of [
  ['Pulso', 19, 'BOTÃO   /   Q'],
  ['Roda', 50, 'RODA DO MOUSE'],
  ['Freio', 81, 'GATILHO ESQUERDO'],
]) {
  item('Fundo ' + name, '', x, 71, 26, 20, 12, ink, board)
  item('Título ' + name, label, x, 67, 25, 5, 15, muted)
  item(name, name === 'Freio' ? '0%' : '0', x, 74, 25, 8, 28, ink)
}
item(
  'Ajuda',
  'Pressione Q ou o botão Y do controle para contar. Use R para zerar.',
  44,
  91,
  76,
  6,
  17,
  muted,
  '',
  'left',
)
item('Toques', 'Toques   0', 85, 91, 18, 6, 17, cyan, '', 'right')
const a = {
  name: 'Deslocar',
  type: 'buttons',
  positiveButton: 'd',
  negativeButton: 'a',
  altNegativeButton: 'left',
  altPositiveButton: 'right',
  gravity: 2,
  sensitivity: 1.5,
  dead: 0.001,
  snap: true,
  invert: false,
  axis: 0,
  joyNum: 0,
  descriptiveName: 'Direita',
  descriptiveNegativeName: 'Esquerda',
}
const pad = {
  ...a,
  type: 'joystick',
  positiveButton: '',
  negativeButton: '',
  altPositiveButton: '',
  altNegativeButton: '',
  snap: false,
  dead: 0.16,
  sensitivity: 1,
  gravity: 0,
}
p.inputAxes = [
  a,
  pad,
  { ...pad, name: 'Freio', axis: 4, dead: 0.05, descriptiveName: 'Pressionar', descriptiveNegativeName: '' },
]
p.inputActions = [{ name: 'Pulso', bindings: 'KeyQ,pad:y' }]
const code = `using Somnium;

public class PainelDeEntrada : SomniumBehaviour
{
    int pulsos;
    float roda;
    UIElement indicador, bruto, valor, valorBruto, contador, mouse, freio, toques;

    UIElement Campo(string nome) => GameObject.Find(nome).GetComponent<UIElement>();

    void Start()
    {
        indicador = Campo("Barra GetAxis");
        bruto = Campo("Barra GetAxisRaw");
        valor = Campo("Valor GetAxis");
        valorBruto = Campo("Valor GetAxisRaw");
        contador = Campo("Pulso");
        mouse = Campo("Roda");
        freio = Campo("Freio");
        toques = Campo("Toques");
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            Input.ResetInputAxes();
            pulsos = 0;
            roda = 0;
        }
        if (Input.GetButtonDown("Pulso")) pulsos++;
        roda += Input.mouseScrollDelta.y;
        float suave = Input.GetAxis("Deslocar");
        float direto = Input.GetAxisRaw("Deslocar");
        indicador.text = Mathf.RoundToInt(50 + 50 * suave).ToString();
        bruto.text = Mathf.RoundToInt(50 + 50 * direto).ToString();
        valor.text = Mathf.RoundToInt(100 * suave) + "%";
        valorBruto.text = Mathf.RoundToInt(100 * direto) + "%";
        contador.text = pulsos.ToString();
        mouse.text = Mathf.RoundToInt(roda).ToString();
        freio.text = Mathf.RoundToInt(100 * Input.GetAxis("Freio")) + "%";
        toques.text = "Toques   " + Input.touchCount;
    }
}
`
p.scripts = [{ id: id(), name: 'PainelDeEntrada.cs', code }]
header.components = [{ id: id(), script: p.scripts[0].id, enabled: true, values: {} }]
const tick = (steps, held = [], taps = [], extra = {}) => ({ op: 'tick', steps, held, taps, ...extra })
const requests = [
  { op: 'validate', project: p },
  { op: 'start', project: p },
  tick(10, ['KeyD', 'KeyQ'], ['KeyD', 'KeyQ'], { scroll: [0, 2] }),
  tick(1, ['KeyR'], ['KeyR']),
  tick(1, [], [], { gamepads: [{ name: 'Controle', axes: [-0.75, 0, 0, 0, 0.5], buttons: [] }] }),
  { op: 'stop' },
]
const cwd = join(root, 'Runtime')
const res = spawnSync(
  join(cwd, 'node.exe'),
  ['--permission', '--allow-addons', '--allow-fs-read=.', 'simulation.mjs'],
  {
    cwd,
    windowsHide: true,
    input: requests.map((x) => JSON.stringify(x)).join('\n') + '\n',
    encoding: 'utf8',
    maxBuffer: 16 * 1024 * 1024,
  },
)
assert.equal(res.status, 0, res.stderr)
const answers = res.stdout
  .trim()
  .split('\n')
  .map((line) => JSON.parse(line))
for (const frame of answers) {
  assert(!frame.error, frame.error)
  assert(!frame.events?.some((e) => e.error), JSON.stringify(frame.events))
}
const project = answers[0].project ?? answers[0]
assert.equal(project.inputAxes.length, 3)
const ids = Object.fromEntries(scene.entities.map((e) => [e.name, e.id]))
for (const [index, values] of [
  [2, ['25%', '100%', '1', '2']],
  [3, ['0%', '0%', '0', '0']],
  [4, ['-75%', '-75%', '0', '0']],
]) {
  const packet = answers[index]
  for (const [i, label] of ['Valor GetAxis', 'Valor GetAxisRaw', 'Pulso', 'Roda'].entries()) {
    const value = packet.hud?.find((row) => row.id === ids[label])?.text
    if (index === 4 && i > 1) continue
    assert.equal(value, values[i], label + ' ' + JSON.stringify(packet.hud).slice(0, 300))
  }
}
mkdirSync(dest, { recursive: true })
writeFileSync(join(dest, p.name + '.somnium'), JSON.stringify(project))
console.log('Projeto verificado: 25% suavizado, 100% bruto, toque único, roda, reset e analógico a -75%.')
