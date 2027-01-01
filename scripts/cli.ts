import {
  statSync,
  readFileSync,
  writeFileSync,
  mkdirSync,
  copyFileSync,
  mkdtempSync,
  renameSync,
  rmSync,
  constants,
  existsSync,
} from 'node:fs'
import path from 'node:path'
import { projectFromDisk } from './source-folder'
import { validate, problems } from '../engine/model'
import { syntax } from '../engine/check'
import { makeProject, templates } from '../editor/templates'
import { standalone, playerData } from '../engine/export'
import { compile, verifyTools } from './csharp-cli'
import { maxWorkspaceBytes, readWorkspace, scriptWorkspace } from '../engine/ide'
const [op, input, output, title] = process.argv.slice(2)
const info = `Somnium • CLI

  modelos
  criar <modelo> <arquivo.somnium> [nome]
  verificar <projeto>
  empacotar <projeto> <novo.somnium>
  scripts <projeto> <Fontes.zip>
  atualizar <projeto> <Fontes.zip> <novo.somnium>
  web <projeto> <jogo.html>
  windows <projeto> <nova-pasta>

  <projeto> aceita uma pasta, Projeto.somnium.json ou arquivo .somnium.`
async function main() {
  if (op === 'modelos') {
    console.table(templates)
    return
  }
  if (op === 'criar') {
    const t = templates.find((x) => x.key === input)
    if (!t || !output) throw Error(info)
    const p = validate(makeProject(t.key, title || t.name))
    writeFileSync(output, JSON.stringify(p, null, 2), { flag: 'wx' })
    console.log('Projeto criado · ' + output)
    return
  }
  if (!['verificar', 'empacotar', 'web', 'windows', 'scripts', 'atualizar'].includes(op) || !input) {
    if (op && op !== '--help') throw Error(info)
    console.log(info)
    return
  }
  const p = validate(projectFromDisk(input))
  if (op === 'empacotar') {
    if (!output) throw Error(info)
    writeFileSync(output, JSON.stringify(p), { flag: 'wx' })
    console.log('Projeto portátil criado em ' + output)
    return
  }
  if (op === 'scripts') {
    if (!output) throw Error(info)
    const zip = scriptWorkspace(p, readFileSync('engine/runtime.bin'), readFileSync('engine/compiler.bin'))
    writeFileSync(output, zip, { flag: 'wx' })
    console.log('Projeto C# exportado em ' + output)
    return
  }
  if (op === 'atualizar') {
    if (!output || !title) throw Error(info)
    if (statSync(output).size > maxWorkspaceBytes) throw Error('O ZIP do projeto C# excede 64 MiB.')
    const patch = readWorkspace(p, readFileSync(output))
    for (const f of patch) {
      const old = p.scripts.find((file) => file.id === f.id)
      if (old) old.code = f.code
      else p.scripts.push(f)
    }
    p.updated = Date.now()
    validate(p)
    console.log(patch.length + ' script(s) novo(s) ou alterado(s)')
  }
  const diagnostics = problems(p).concat(syntax(p))
  if (diagnostics.length) throw Error(diagnostics.join('\n'))
  const result = await compile(p)
  if (op === 'verificar') await verifyTools(p)
  console.log(p.name + ' · ' + p.scenes.length + ' cena(s), ' + p.assets.length + ' recurso(s) · OK')
  if (op === 'verificar') return
  if (op === 'atualizar') {
    writeFileSync(title, JSON.stringify(p, null, 2), { flag: 'wx' })
    console.log('Cópia criada em ' + title)
    return
  }
  if (!output) throw Error(info)
  if (op === 'web') {
    const html = standalone(
      p,
      readFileSync('build/player.html', 'utf8'),
      result,
      result ? readFileSync('build/runtime.html', 'utf8') : undefined,
    )
    writeFileSync(output, html, { flag: 'wx' })
  } else {
    const root = 'dist/Windows-' + JSON.parse(readFileSync('package.json', 'utf8')).version + '/'
    if (!existsSync(root + 'Files.json'))
      throw Error('Execute npm run native antes de exportar para Windows.')
    const files: string[] = JSON.parse(readFileSync(root + 'Files.json', 'utf8')).player
    for (const file of files)
      if (path.isAbsolute(file) || file.includes('..') || !existsSync(root + file))
        throw Error('Arquivo do Player ausente ou inválido · ' + file)
    const individualInput = p.scripts.some((s) => /\bMultiplayer\s*\.\s*GetPlayer\s*\(/.test(s.code))
    const { project, managed } = playerData(p, result)
    const scripts = managed ?? { assembly: '', classes: {}, interacts: [] }
    if (existsSync(output)) throw Error('Escolha uma pasta de destino nova.')
    const temp = mkdtempSync(path.resolve(output) + '.tmp-')
    try {
      for (const file of files) {
        const dest = path.join(temp, file === 'Somnium.exe' ? 'Jogar.exe' : file)
        mkdirSync(path.dirname(dest), { recursive: true })
        copyFileSync(root + file, dest, constants.COPYFILE_EXCL)
      }
      writeFileSync(path.join(temp, 'Jogo.json'), JSON.stringify({ project, scripts, individualInput }), {
        flag: 'wx',
      })
      renameSync(temp, output)
    } catch (error) {
      rmSync(temp, { recursive: true, force: true })
      throw error
    }
  }
  console.log('Exportado em ' + path.resolve(output))
}
try {
  await main()
} catch (err) {
  console.error(err instanceof Error ? err.message : String(err))
  process.exitCode = 1
}
