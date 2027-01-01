// SPDX-License-Identifier: MIT
// Testa o mesmo binário que abre o projeto, sem acessar o perfil do usuário.
// node tests/windows-events.mjs [pasta do editor Windows compilado] [--web-roundtrip] [--report=pasta]
import { execFileSync } from 'node:child_process'
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, readFileSync } from 'node:fs'
import path from 'node:path'
const { version } = JSON.parse(readFileSync('package.json', 'utf8'))
const arguments_ = process.argv.slice(2)
const app = path.resolve(arguments_.find((arg) => !arg.startsWith('--')) ?? 'dist/Windows-' + version)
const reportDir = arguments_.find((arg) => arg.startsWith('--report='))?.slice('--report='.length)
if (reportDir && existsSync(reportDir)) throw Error('Escolha uma nova pasta para o relatório de eventos.')
const sample = path.resolve('tests/fixtures/Eventos.json')
if (!existsSync(path.join(app, 'Somnium.exe')))
  throw Error('Compile o editor Windows antes de iniciar o teste.')
mkdirSync('build', { recursive: true })
const out = mkdtempSync(path.resolve('build/eventos-'))
const player = path.join(out, 'Exportado')
function check(folder, exe, args, report) {
  try {
    execFileSync(path.join(folder, exe), ['--test', out, '--warp', ...args], {
      cwd: folder,
      env: { ...process.env, SOMNIUM_TEST_ROOT: path.join(out, 'Perfil'), SOMNIUM_TEST_OFFSCREEN: '1' },
      windowsHide: true,
      stdio: 'inherit',
      timeout: 240000,
    })
    console.log(readFileSync(path.join(out, report), 'utf8'))
  } catch (error) {
    if (existsSync(path.join(out, 'error.txt')))
      console.error(readFileSync(path.join(out, 'error.txt'), 'utf8'))
    throw error
  }
}
check(app, 'Somnium.exe', ['--event-checks', sample, '--event-export', player], 'resultado.txt')
check(player, 'Jogar.exe', ['--event-player'], 'jogo.txt')
if (arguments_.includes('--web-roundtrip')) {
  // O CLI publica usando o Player da árvore dist. Exige também o editor web compilado.
  const options = { windowsHide: true, stdio: 'inherit', timeout: 240000 }
  const other = path.join(out, 'Intercambio')
  execFileSync(process.execPath, ['tests/events-web.mjs', path.join(out, 'Gravado.somnium')], options)
  execFileSync(
    process.execPath,
    ['build/apps/scripts/cli.mjs', 'windows', 'build/test-web/Eventos-editado.somnium', other],
    options,
  )
  check(other, 'Jogar.exe', ['--event-player', '--web-roundtrip'], 'intercambio.txt')
}
if (reportDir) {
  mkdirSync(path.dirname(path.resolve(reportDir)), { recursive: true })
  mkdirSync(reportDir)
  for (const file of ['editor-eventos.png', 'pulso.png', 'jogo-exportado.png', 'resultado.txt', 'jogo.txt'])
    copyFileSync(path.join(out, file), path.join(reportDir, file))
  if (arguments_.includes('--web-roundtrip')) {
    copyFileSync(path.join(out, 'intercambio.txt'), path.join(reportDir, 'intercambio.txt'))
    for (const file of ['event-game.png', 'event-menu.png'])
      copyFileSync(path.join('build/test-web', file), path.join(reportDir, file))
  }
}
console.log('Verificações de eventos concluídas em ' + out)
