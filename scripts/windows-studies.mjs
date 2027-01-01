// SPDX-License-Identifier: MIT
// Testa o produto publicado em processos separados e confere novamente os artefatos em disco.
import { execFileSync } from 'node:child_process'
import assert from 'node:assert/strict'
import { readFileSync, existsSync } from 'node:fs'
import { join, resolve, dirname } from 'node:path'
import { createHash } from 'node:crypto'

const json = (dir, file) => JSON.parse(readFileSync(join(dir, file), 'utf8'))
const verifyImage = (dir, file, hash) => {
  const bytes = readFileSync(join(dir, file + '.png'))
  assert.equal(bytes.readUInt32BE(0), 0x89504e47)
  assert.equal(bytes.readUInt32BE(16), 1280)
  assert.equal(bytes.readUInt32BE(20), 720)
  assert.equal(createHash('sha256').update(bytes).digest('hex').toUpperCase(), hash, file)
}

export function checkNetwork(dir, count, player, warp) {
  const host = json(dir, 'rede.json')
  const slots = new Set()
  for (let i = 0; i < count; i++) {
    const folder = i === 0 ? dir : join(dir, i === 1 ? 'Convidado' : 'Convidado' + i)
    const p = json(folder, 'rede.json')
    assert.equal(p.backend, 'Direct3D 12')
    assert.equal(p.adapter, host.adapter)
    if (warp) assert.match(p.adapter, /^WARP/)
    assert.equal(p.guest, i !== 0)
    assert.equal(p.player, player)
    assert.equal(p.seats, count)
    assert.equal(p.roster.length, count)
    assert.ok(p.slot >= 0 && p.slot < count)
    slots.add(p.slot)
    assert.equal(p.score, 4)
    assert.equal(p.status, 'won')
    assert.equal(p.states.length, 8)
    assert.equal(p.states[0].score, 0)
    assert.equal(p.states.at(-1).status, 'won')
    assert.ok(p.states.every((s) => s.positions.length === count))
    assert.ok(p.states.every((s, k) => k === 0 || s.frame > p.states[k - 1].frame))
    for (let index = 0; index < count; index++)
      assert.notDeepEqual(p.states[0].positions[index], p.states[3].positions[index])
    assert.deepEqual(p.states, host.states)
    assert.deepEqual(p.hashes, host.hashes)
    assert.deepEqual(p.roster, host.roster)
    assert.equal(new Set(Object.values(p.hashes)).size, 5)
    for (const [label, hash] of Object.entries(p.hashes))
      verifyImage(folder, label === 'cenaFinal' ? 'rede-cena-final' : 'rede-' + label, hash)
    verifyImage(folder, 'rede-vitoria', p.victoryHud)
    if (i) assert.notEqual(p.victoryHud, host.victoryHud)
  }
  assert.equal(slots.size, count)
  return host
}

export function checkLabs(folder, warp) {
  const labs = json(folder, 'laboratorios.json')
  if (warp) assert.match(labs.adaptador, /^WARP/)
  assert.equal(labs.centrosX.length, 3)
  for (const [i, x] of [3.77, -0.27, -6.03].entries()) assert.ok(Math.abs(labs.centrosX[i] - x) < 0.002)
  for (const [file, hash] of Object.entries({ ...labs.impact, ...labs.torque, ...labs.pipelines, ...labs.propriedades, ...labs.composicao }))
    verifyImage(folder, file, hash)
  const [one, two, four] = labs.grausPorSegundo
  assert.equal(labs.grausPorSegundo.length, 3)
  assert.ok(one > 220 && Math.abs(one - 2 * two) <= 1 && Math.abs(one - 4 * four) <= 2)
  const torque = labs.torque
  for (const name of ['inicio', 'meio', 'previsao', 'previsto', 'direto', 'direto-meio', 'freio', 'inverso', 'reinicio'])
    assert.ok(torque['torque-' + name], name)
  assert.notEqual(torque['torque-inicio'], torque['torque-meio'])
  assert.notEqual(torque['torque-previsao'], torque['torque-previsto'])
  assert.equal(torque['torque-direto'], torque['torque-direto-meio'])
  assert.notEqual(torque['torque-freio'], torque['torque-inverso'])
  assert.equal(labs.impact['impacto-inicio'], labs.impact['impacto-reposto'])
  assert.equal(new Set(Object.values(labs.impact)).size, 2)
  assert.equal(labs.pipelines['luz-ciclo'], labs.pipelines['luz-materiais'])
  assert.equal(labs.pipelines['luz-restaurada'], labs.pipelines['luz-materiais'])
  assert.notEqual(labs.pipelines['luz-emissao'], labs.pipelines['luz-materiais'])
  assert.equal(new Set(Object.values(labs.pipelines)).size, 4)
  const o = labs.composicao
  for (const pass of ['aneis', 'fundo', 'cinza', 'negativo']) {
    assert.notEqual(o['orbita-' + pass], o.orbita)
    assert.equal(o['orbita-' + pass + '-restaurada'], o.orbita)
  }
  assert.equal(o['orbita-voltar'], labs.pipelines['luz-materiais'])
  assert.equal(new Set(Object.values(o)).size, 8)
  const blocks = labs.propriedades
  for (const name of ['bloco', 'uv', 'ambiente', 'cor', 'malha']) {
    assert.ok(blocks[name])
    assert.notEqual(blocks[name], labs.pipelines['luz-materiais'])
    assert.equal(blocks[name + '-restaurado'], labs.pipelines['luz-materiais'])
  }
  for (const mode of ['urp', 'hdrp']) {
    const initial = labs.pipelines['luz-' + mode]
    assert.equal(blocks['perfil-' + mode], initial)
    for (const action of ['peso-', 'exposicao-']) {
      assert.ok(blocks[action + mode])
      assert.notEqual(blocks[action + mode], initial)
      assert.equal(blocks[action + mode + '-restaurado'], initial)
    }
  }
  assert.ok(blocks['perfil-fxaa'])
  assert.notEqual(blocks['perfil-fxaa'], blocks['perfil-urp'])
  assert.equal(blocks['perfil-sem-fxaa'], blocks['perfil-urp'])
  assert.ok(blocks['perfil-desligado'])
  assert.notEqual(blocks['perfil-desligado'], blocks['perfil-urp'])
  assert.equal(blocks['perfil-restaurado'], blocks['perfil-urp'])
  return labs
}

export function compareSkybox(base) {
  const folder = base + '-Skybox'
  function inspect(dir, warp, player) {
    const sky = json(dir, 'Skybox.json')
    assert.equal(sky.player, player)
    assert.equal(/^WARP/.test(sky.gpu), warp)
    assert.deepEqual(Object.keys(sky.sha256), ['Manha', 'Meio-dia', 'Entardecer', 'Noite', 'Pausa', 'Manual', 'Continuar'])
    for (const [file, hash] of Object.entries(sky.sha256)) verifyImage(dir, file, hash)
    assert.equal(sky.sha256.Noite, sky.sha256.Pausa)
    assert.equal(new Set(Object.values(sky.sha256)).size, 6)
    return sky
  }
  const sky = inspect(folder, false, false)
  const software = inspect(folder + '-WARP', true, false)
  const exported = inspect(join(folder, 'Exportado'), false, true)
  assert.deepEqual(exported.sha256, sky.sha256)
  assert.equal(exported.gpu, sky.gpu)
  return { sky, software, exported }
}

export function compareStudies(base) {
  const room = base + '-Rede',
    labs = base + '-Laboratorios'
  const host = checkNetwork(room, 2, false, false)
  const game = checkNetwork(join(room, 'Exportado'), 2, true, false)
  const squad = checkNetwork(join(room, 'Equipe'), 4, true, false)
  const software = checkNetwork(room + '-WARP', 2, false, true)
  assert.deepEqual(host.states, game.states)
  assert.deepEqual(host.hashes, game.hashes)
  assert.equal(host.victoryHud, game.victoryHud)
  assert.deepEqual(host.states, software.states)
  assert.equal(host.adapter, squad.adapter)
  const a = checkLabs(labs, false),
    b = checkLabs(labs + '-WARP', true)
  assert.deepEqual(a.centrosX, b.centrosX)
  assert.deepEqual(a.grausPorSegundo, b.grausPorSegundo)
  assert.equal(a.adaptador, host.adapter)
  assert.equal(b.adaptador, software.adapter)
  return { host, game, squad, software, a, b }
}

if (import.meta.main) {
  const version = json('.', 'package.json').version
  const base = resolve(process.argv[2] ?? 'reports/Estudos-' + Date.now())
  const editor = resolve('dist/Windows-' + version + '/Somnium.exe')
  const room = base + '-Rede',
    labs = base + '-Laboratorios'
  const game = join(room, 'Windows', 'Jogar.exe')
  function run(exe, dir, ...options) {
    console.log('Prova em ' + dir)
    assert.equal(existsSync(dir), false, 'Escolha outro destino de teste.')
    try {
      execFileSync(exe, ['--test', dir, ...options], {
        cwd: dirname(exe),
        windowsHide: true,
        timeout: 180000,
        stdio: 'inherit',
      })
    } catch (e) {
      const failure = join(dir, 'error.txt')
      if (existsSync(failure)) console.error(readFileSync(failure, 'utf8'))
      throw e
    }
  }
  if (!process.argv.includes('--check')) {
    run(editor, room, '--network-checks', '--ship')
    assert.equal(json(join(room, 'Windows'), 'Jogo.json').individualInput, true)
    run(game, join(room, 'Exportado'), '--network-checks')
    run(game, join(room, 'Equipe'), '--network-checks', '--squad')
    run(editor, room + '-WARP', '--network-checks', '--warp')
    run(editor, labs, '--lab-checks')
    run(editor, labs + '-WARP', '--lab-checks', '--warp')
    for (const warp of [false, true]) {
      const dir = base + '-Skybox' + (warp ? '-WARP' : '')
      run(editor, dir, '--skybox-checks', join(dirname(editor), 'Library', 'skybox.somnium'), warp ? '--warp' : '--ship')
      if (!warp) run(join(dir, 'Windows', 'Jogar.exe'), join(dir, 'Exportado'), '--skybox-checks')
    }
    execFileSync(process.execPath, ['tests/studies.mjs', join(room, 'Farois.html')], {
      windowsHide: true,
      stdio: 'inherit',
    })
  }
  compareSkybox(base)
  console.log('Farol da Enseada · sete capturas conferidas na GPU e no WARP, idênticas entre editor e jogo exportado na GPU.')
  const { host, a, software } = compareStudies(base)
  console.log('Partidas concluídas em 2 e 4 processos, com cinco comparações de imagem por participante.')
  console.log(
    'Posições das cápsulas',
    a.centrosX,
    '· Três perfis de iluminação e Órbita de âmbar · ' + host.adapter + ' e ' + software.adapter,
  )
}
