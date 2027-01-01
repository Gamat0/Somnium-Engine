// SPDX-License-Identifier: MIT
// Após node scripts/build.mjs, execute node tests/events-web.mjs [Eventos.somnium].
// Testa o editor inteiro, o compilador e a VM offline, com um perfil temporário.
import assert from 'node:assert/strict'
import fs from 'node:fs'
import { browser, file, freeMouse, watch } from './browser.mjs'

async function example() {
  const { makeProject } = await import('../build/apps/editor/templates.mjs')
  const project = makeProject('flat', 'Eventos no Inspetor')
  const ui = (name, id, type, text, y) => ({
    name,
    id,
    tag: '',
    parent: '',
    prefab: '',
    locked: false,
    active: true,
    position: [0, 0, 0],
    rotation: [0, 0, 0],
    scale: [1, 1, 1],
    ui: {
      type,
      text,
      x: 50,
      y,
      width: 40,
      height: 12,
      color: '#ffffff',
      background: '#112244',
      opacity: 1,
      size: 24,
      asset: '',
      align: 'center',
    },
  })
  const source = ui('Emitir pulso', 'emitter', 'button', 'Pulso', 60)
  const label = ui('Título', 'title', 'label', 'Pronto', 34)
  const self = { target: source.id, component: 'pulse', state: 'RuntimeOnly' }
  source.components = [
    {
      id: self.component,
      script: 'Pulso',
      enabled: true,
      values: {},
      events: {
        aoPulsar: [
          { ...self, method: 'Emitir', mode: 'void' },
          {
            target: label.id,
            component: '$UIElement',
            method: 'set_text',
            state: 'RuntimeOnly',
            mode: 'string',
            argument: 'Pulso de luz',
          },
        ],
        aoAlternar: [{ ...self, method: 'DefinirLuz', mode: 'dynamic' }],
      },
    },
  ]
  project.scripts.push({
    id: 'Pulso',
    name: 'Pulso.cs',
    code: `using UnityEngine;
using UnityEngine.Events;
public class Pulso : MonoBehaviour
{
    public UnityEvent aoPulsar = new();
    public UnityEvent<bool> aoAlternar = new();
    void OnClick() { aoPulsar.Invoke(); }
    public void Emitir() { aoAlternar.Invoke(true); }
    public void DefinirLuz(bool value) {
        if(value) GetComponent<UIElement>().text = "Sinal recebido";
    }
}`,
  })
  project.scenes[0].entities.push(
    source,
    label,
    ui('Primeiro botão', 'buttonA', 'button', 'Aplicar', 75),
    ui('Segundo botão', 'buttonB', 'button', 'Repetir', 90),
  )
  return project
}

const source = process.argv[2]
const project = source ? JSON.parse(fs.readFileSync(source, 'utf8').replace(/^\uFEFF/, '')) : await example()
const objects = project.scenes.find((s) => s.id === project.start).entities
const find = (event) => objects.find((o) => o.components?.some((c) => c.events?.[event]))
const owner = find('aoPulsar'),
  toggle = find('aoAlternar')
const calls = (p) =>
  p.scenes
    .find((s) => s.id === p.start)
    .entities.find((e) => e.id === owner.id)
    .components.find((c) => c.events?.aoPulsar).events.aoPulsar
const before = calls(project)
const toggles = (p) =>
  p.scenes
    .find((s) => s.id === p.start)
    .entities.find((e) => e.id === toggle.id)
    .components.find((c) => c.events?.aoAlternar).events.aoAlternar
// O ensaio entre editores recebe a cópia salva no teste de Windows. A última
// chamada ativa de Start já atualiza o título antes de o jogador clicar.
const startup =
  source &&
  toggles(project).findLast(
    (row) =>
      row.target === before[1].target &&
      row.component === '$UIElement' &&
      row.method === 'set_text' &&
      row.state !== 'Off',
  )
const edited = 'Pulso confirmado'
const dir = source ? 'build/test-web/' : 'build/test-web/minimal/'
fs.mkdirSync(dir, { recursive: true })
const app = await browser()
const page = await app.newPage({ viewport: { width: 1540, height: 980 }, acceptDownloads: true })
const check = watch(page)
page.setDefaultTimeout(15000)
const click = (name) => page.getByRole('button', { name, exact: true }).first().click()
const menu = (name) => page.getByRole('menuitem', { name, exact: true })
const panel = page.locator('.inspector')
const button = (name) => panel.getByRole('button', { name, exact: true })
const argument = panel.getByLabel('Argumento 2 de Ao Pulsar', { exact: true })
const open = async () => {
  await page.locator('.studio').waitFor()
  await click(owner.name)
  await argument.waitFor({ timeout: 60000 })
}
try {
  await page.context().setOffline(true)
  await freeMouse(page)
  await page.goto(file('dist/index.html'), { timeout: 60000 })
  await page.locator('.hub input[type=file]').setInputFiles({
    name: 'Eventos.somnium',
    mimeType: 'application/json',
    buffer: Buffer.from(JSON.stringify(project)),
  })
  await open()
  assert.equal(await argument.inputValue(), before[1].argument)
  assert.match(await button('Função 1 de Ao Pulsar').innerText(), /Pulso\.Emitir/)
  assert.equal(await panel.locator('.cs-event-warning').count(), 0)
  await click(toggle.name)
  const dynamic = button('Função 1 de Ao Alternar')
  assert.match(await dynamic.innerText(), /DefinirLuz/)
  await dynamic.click()
  await menu(source ? 'LuzPorSinal' : 'Pulso').click()
  assert.ok(await menu('Dinâmico (bool)').isVisible())
  assert.ok(await menu('DefinirLuz (bool)').isVisible())
  await page.screenshot({ path: dir + 'event-menu.png', animations: 'disabled' })
  await menu('DefinirLuz').click()
  if (!source) {
    const add = button('Adicionar evento de clique (C#)')
    await click('Título')
    assert.equal(await add.count(), 0)
    await click('Primeiro botão')
    await add.click()
    const file = button('EventoDeClique.cs')
    await file.waitFor()
    assert.equal(await add.count(), 0)
    await page.keyboard.press('Control+z')
    await add.waitFor()
    assert.equal(await file.count(), 0)
    await page.keyboard.press('Control+y')
    await button('Adicionar chamada a Ao Clicar').waitFor({ timeout: 60000 })
    await button('Adicionar chamada a Ao Clicar').click()
    await panel.getByLabel('Objeto 1 de Ao Clicar', { exact: true }).selectOption('title')
    await button('Função 1 de Ao Clicar').click()
    await menu('UIElement').click()
    await menu('text (string)').click()
    await panel.getByLabel('Argumento 1 de Ao Clicar', { exact: true }).fill('Clique confirmado')
    await click('Segundo botão')
    await add.click()
    await file.waitFor()
    assert.equal(await add.count(), 0)
    assert.equal(await panel.getByLabel('Objeto 1 de Ao Clicar', { exact: true }).count(), 0)
  }
  await click(owner.name)
  const fn = button('Função 2 de Ao Pulsar')
  await fn.click()
  await menu('Sem função').click()
  assert.equal(await argument.count(), 0)
  await fn.click()
  await menu('UIElement').click()
  await menu('text (string)').click()
  await argument.fill(edited)
  await argument.blur()
  await page.keyboard.press('Control+s')
  await page.locator('.statusbar').filter({ hasText: /Salvo/ }).waitFor()
  await click('Exportar')
  await page.getByText('Projeto editável', { exact: true }).click()
  const download = page.waitForEvent('download')
  await click('Exportar projeto')
  const archived = dir + 'Eventos-editado.somnium'
  await (await download).saveAs(archived)
  await click('Concluir')
  const snapshot = JSON.parse(fs.readFileSync(archived, 'utf8'))
  assert.deepEqual(calls(snapshot), [before[0], { ...before[1], argument: edited }])
  assert.deepEqual(toggles(snapshot), toggles(project))
  if (!source) {
    const scripts = snapshot.scripts.filter((f) => f.name.startsWith('EventoDeClique'))
    assert.equal(scripts.length, 1)
    assert.equal(scripts[0].name, 'EventoDeClique.cs')
    assert.equal(
      scripts[0].code,
      'using Somnium;\nusing Somnium.Events;\n\npublic class EventoDeClique : SomniumBehaviour\n{\n    public UnityEvent aoClicar = new();\n\n    void OnClick() => aoClicar.Invoke();\n}\n',
    )
    const buttons = snapshot.scenes[0].entities.filter((e) => ['buttonA', 'buttonB'].includes(e.id))
    assert.deepEqual(
      buttons.map((e) => e.components.map((c) => c.script)),
      [[scripts[0].id], [scripts[0].id]],
    )
    assert.notEqual(buttons[0].components[0].id, buttons[1].components[0].id)
    assert.equal(buttons[0].components[0].events.aoClicar[0].argument, 'Clique confirmado')
  }
  await click('Voltar ao Hub')
  await page.locator('.hub .record').waitFor()
  await page.reload({ timeout: 60000 })
  await page.locator('.hub .record').filter({ hasText: project.name }).getByRole('button').first().click()
  await open()
  assert.equal(await argument.inputValue(), edited)
  await click('Jogar (F5)')
  const game = page.locator('.sn-game .sn-ui')
  await game
    .getByText(startup?.argument ?? objects.find((e) => e.id === before[1].target).ui.text, { exact: true })
    .waitFor({ timeout: 60000 })
  if (!source) {
    await game.getByRole('button', { name: 'Aplicar' }).click()
    await game.getByText('Clique confirmado', { exact: true }).waitFor()
  }
  await game.getByRole('button', { name: /Pulso/ }).click()
  await game.getByText(edited, { exact: true }).waitFor()
  if (source) {
    await game.getByText(/Pulsos\s+1.*Na reserva\s+12/).waitFor({ timeout: 45000 })
  } else await game.getByText('Sinal recebido', { exact: true }).waitFor()
  await page.screenshot({ path: dir + 'event-game.png', animations: 'disabled' })
  await click('Parar (F5)')
  await page.locator('.world-view canvas').first().waitFor()
  assert.equal(await argument.inputValue(), edited)
  check()
  console.log('Inspetor de eventos · C# real, menu dinâmico e estático, salvar, exportar, reabrir e jogar OK')
} catch (error) {
  await page.screenshot({ path: dir + 'event-error.png', animations: 'disabled' }).catch(() => {})
  console.error((await page.locator('body').innerText()).slice(-1350))
  throw error
} finally {
  await app.close()
}
