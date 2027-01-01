// SPDX-License-Identifier: MIT
import { zipSync, strToU8 } from 'fflate'
import { scriptWorkspace } from '../../engine/ide.ts'

const el = (id) => document.getElementById(id)
const input = el('source'),
  converted = el('converted')
const example = {
  name: 'Sonda.cs',
  code: [
    'using UnityEngine;',
    '',
    'public class Sonda : MonoBehaviour',
    '{',
    '    void Start()',
    '    {',
    '        Vector2 ponto = transform.position;',
    '        var hit = Physics2D.CircleCast(',
    '            ponto, .25f, Vector2.right, 8f);',
    '        if (hit)',
    '            Debug.Log(hit.distance);',
    '    }',
    '}',
  ].join('\n'),
}
const sources = [{ ...example }]
const fold = (name) => name.normalize('NFC').toLowerCase()
const limit = 4000000
let index = 0,
  result = null,
  running = null,
  busy = false
const validName = /^[\p{L}_][\p{L}\p{N}_]{0,79}\.cs$/u
const reserved = /^(aux|nul|con|prn|com[1-9¹²³]|lpt[1-9¹²³])\.cs$/i
function validate(files) {
  let n = 0
  const names = new Set()
  if (!files.length || files.length > 512) throw Error('Use de 1 a 512 scripts por lote.')
  for (const { name, code } of files) {
    if (!validName.test(name) || reserved.test(name))
      throw Error('Nome inválido. Use letras, dígitos e sublinhados, como Piloto.cs.')
    if (names.has(fold(name))) throw Error('O lote já contém ' + name + '. Renomeie uma das cópias.')
    if (code.length > 250000) throw Error(name + ' excede 250 mil caracteres.')
    if (code.includes('\0')) throw Error('Confira a codificação de ' + name + '. Use um arquivo de texto.')
    if (!code.trim()) throw Error('Preencha o script ' + name + '.')
    names.add(fold(name))
    n += code.length
  }
  if (n > limit) throw Error('O lote excede quatro milhões de caracteres.')
}
function state(text, kind = '') {
  el('state').textContent = text
  el('state').dataset.state = kind
}
function lock(value) {
  busy = value
  for (const id of ['compile', 'name', 'remove', 'open', 'demo', 'new']) el(id).disabled = value
  input.readOnly = value
  el('cancel').hidden = !running
  el('export').disabled = el('ide').disabled = value || !result?.ok
  el('report').disabled = value || !result
}
function message(text, issue) {
  const row = document.createElement(issue ? 'button' : 'p')
  row.textContent = text
  if (issue) {
    row.className = issue.severity
    row.onclick = () => {
      const i = sources.findIndex((x) => x.name === issue.file)
      if (i < 0) return
      select(i)
      const start =
        converted.value
          .split('\n')
          .slice(0, issue.line - 1)
          .reduce((s, line) => s + line.length + 1, 0) +
        issue.column -
        1
      converted.focus()
      converted.setSelectionRange(start, start + Math.max(1, issue.length))
      converted.scrollTop = Math.max(0, (issue.line - 4) * parseFloat(getComputedStyle(converted).lineHeight))
    }
  }
  el('messages').append(row)
}
function list() {
  el('total').textContent = String(sources.length)
  const items = sources.map((file, i) => {
    const row = document.createElement('button')
    row.setAttribute('aria-pressed', String(index === i))
    row.title = file.name
    const icon = document.createElement('b')
    icon.textContent = 'C#'
    const label = document.createElement('span')
    label.textContent = file.name || 'Sem nome'
    row.append(icon, label)
    row.onclick = () => select(i)
    return row
  })
  el('list').replaceChildren(...items)
}
function showOutput() {
  const code = result?.scripts[index]?.code
  converted.value = code ?? ''
  el('flag').textContent =
    code == null ? 'Aguardando' : code === sources[index].code ? 'Sem alterações' : 'Adaptado'
}
function select(i) {
  index = i
  el('name').value = sources[i].name
  input.value = sources[i].code
  list()
  showOutput()
  el('list').children[i]?.scrollIntoView({ block: 'nearest', inline: 'nearest' })
}
function dirty() {
  result = null
  el('export').disabled = el('ide').disabled = el('report').disabled = true
  el('messages').replaceChildren()
  state('Pronto para analisar')
  message('Pressione Ctrl + Enter para conferir os arquivos juntos. A ferramenta não executa os scripts.')
  showOutput()
}
function failure(e) {
  state('Revisão necessária', 'error')
  el('messages').replaceChildren()
  message(e.message || String(e))
}
function cleanSeed() {
  return sources.length === 1 && sources[0].name === example.name && sources[0].code === example.code
}
function add(batch) {
  validate(batch)
  const next = cleanSeed() ? batch : [...sources, ...batch]
  validate(next)
  sources.splice(0, sources.length, ...next)
  select(next.length - batch.length)
  dirty()
}
async function importCs(files) {
  if (busy || !files.length) return
  lock(true)
  try {
    if (files.length > 512 || files.reduce((n, f) => n + f.size, 0) > limit * 4)
      throw Error('Lote muito grande.')
    const batch = []
    for (const file of files) {
      if (!/\.cs$/i.test(file.name)) throw Error('Selecione somente arquivos .cs.')
      const data = new Uint8Array(await file.arrayBuffer())
      const encoding =
        data[0] === 255 && data[1] === 254
          ? 'utf-16le'
          : data[0] === 254 && data[1] === 255
            ? 'utf-16be'
            : 'utf-8'
      const code = new TextDecoder(encoding, { fatal: true }).decode(data)
      batch.push({ name: file.name.normalize('NFC').replace(/\.CS$/i, '.cs'), code })
    }
    add(batch)
    state(batch.length === 1 ? '1 arquivo adicionado' : batch.length + ' arquivos adicionados')
  } catch (e) {
    dirty()
    failure(e)
  } finally {
    lock(false)
    el('files').value = ''
  }
}
function stop() {
  if (running) {
    clearTimeout(running.timer)
    running.worker.terminate()
    URL.revokeObjectURL(running.url)
    running = null
  }
  lock(false)
}
function compile() {
  if (busy) return
  dirty()
  try {
    validate(sources)
    const url = URL.createObjectURL(new Blob([el('worker').textContent], { type: 'text/javascript' }))
    const worker = new Worker(url, { name: 'Somnium • Análise C#' })
    running = {
      worker,
      url,
      timer: setTimeout(() => {
        stop()
        failure(Error('O lote excedeu 90 segundos. Separe conjuntos menores de arquivos relacionados.'))
      }, 90000),
    }
    lock(true)
    state('Analisando com Roslyn…')
    el('messages').replaceChildren()
    message('Compilando o lote localmente. Você pode cancelar e continuar editando.')
    worker.onerror = (e) => {
      e.preventDefault()
      stop()
      failure(Error(e.message || 'Erro no ambiente de compilação.'))
    }
    worker.onmessage = ({ data }) => {
      if (worker !== running?.worker) return
      if (data.error) {
        stop()
        failure(Error(data.error))
        return
      }
      result = data
      stop()
      showOutput()
      el('messages').replaceChildren()
      const changed = data.scripts.filter((s, i) => s.code !== sources[i].code).length
      state(data.ok ? 'Compilação concluída' : 'Revise o código', data.ok ? 'ok' : 'error')
      const quantity = (n, title) => n + ' ' + title + (n === 1 ? '' : 's')
      message(
        changed +
          ' de ' +
          quantity(sources.length, 'arquivo') +
          (sources.length === 1 ? ' adaptado' : ' adaptados') +
          ' · ' +
          quantity(data.types.length, 'componente') +
          ' · ' +
          quantity(data.diagnostics.length, 'diagnóstico') +
          (data.diagnostics.length === 100 ? ' (limite da lista)' : ''),
      )
      for (const d of data.diagnostics)
        message(d.file + ' (' + d.line + ', ' + d.column + ')  ' + d.code + '  ' + d.message, d)
      if (data.diagnostics.some((d) => d.code === 'CS0246' || d.code === 'CS0234'))
        message(
          'Tipo ou namespace ausente. Inclua os outros scripts do projeto. Para APIs externas, confira se o recurso está disponível na Somnium.',
        )
      if (data.diagnostics.some((d) => d.code === 'CS1061' || d.code === 'CS0117'))
        message(
          'Membro ausente. Compare a propriedade ou o método com a API da Somnium. Se faltar um método de extensão, inclua a classe que o declara.',
        )
      if (data.ok) {
        if (data.types.length)
          message('Componentes disponíveis · ' + data.types.map((t) => t.name).join(', '))
        message(
          'A compilação verifica as referências e os tipos. Confirme o comportamento e os vínculos na cena com F5.',
        )
      }
    }
    worker.postMessage({
      files: sources.map((file, i) => ({ ...file, id: 'script' + i })),
      runtime: el('runtime').textContent,
      compiler: el('compiler').textContent,
    })
  } catch (e) {
    stop()
    failure(e)
  }
}
function download(name, data) {
  const url = URL.createObjectURL(new Blob([data], { type: 'application/octet-stream' }))
  const a = document.createElement('a')
  a.download = name
  a.href = url
  a.click()
  setTimeout(() => URL.revokeObjectURL(url), 30000)
}
function report() {
  return (
    JSON.stringify(
      {
        somnium: document.querySelector('.brand small').textContent,
        ok: result.ok,
        files: result.scripts.map((s, i) => ({ name: s.name, adapted: s.code !== sources[i].code })),
        components: result.types,
        diagnostics: result.diagnostics,
      },
      null,
      2,
    ) + '\n'
  )
}
el('export').onclick = () => {
  if (!result?.ok) return
  try {
    validate(result.scripts)
    const zip = { 'Compatibilidade.json': strToU8(report()) }
    for (const s of result.scripts) zip['Scripts/' + s.name] = strToU8(s.code)
    download('Scripts-Somnium.zip', zipSync(zip))
  } catch (e) {
    message('Não foi possível salvar os scripts. ' + e.message)
  }
}
function unpackBase64(id) {
  const bytes = atob(el(id).textContent)
  const data = new Uint8Array(bytes.length)
  for (let i = 0; i < bytes.length; ++i) data[i] = bytes.charCodeAt(i)
  return data
}
el('ide').onclick = () => {
  if (!result?.ok || busy) return
  try {
    validate(sources)
    const project = {
      id: crypto.randomUUID(),
      name: 'Scripts convertidos',
      version: '1.0.0',
      scripts: sources.map(({ name, code }) => ({ id: crypto.randomUUID(), name, code })),
    }
    const bytes = scriptWorkspace(project, unpackBase64('runtime'), unpackBase64('compiler'))
    download('Projeto-Somnium.zip', bytes)
    message(
      'Extraia o projeto e abra Projeto.csproj. A pasta Scripts preserva a entrada. Use dotnet build com o SDK .NET 10.',
    )
  } catch (e) {
    message('Não foi possível criar o projeto. ' + e.message)
  }
}
el('report').onclick = () => {
  if (result) download('Compatibilidade.json', report())
}
el('open').onclick = () => el('files').click()
el('files').onchange = (e) => importCs([...e.target.files])
input.oninput = () => {
  sources[index].code = input.value
  dirty()
}
el('name').oninput = (e) => {
  sources[index].name = e.target.value
  list()
  dirty()
}
el('compile').onclick = compile
el('cancel').onclick = () => {
  stop()
  dirty()
  state('Análise cancelada')
}
el('demo').onclick = () => {
  try {
    const batch = [example, ...JSON.parse(el('examples').textContent)].map((s) => ({ ...s }))
    const extra = batch.filter((a) => !sources.some((b) => fold(a.name) === fold(b.name)))
    if (cleanSeed()) add(batch)
    else if (extra.length) add(extra)
    compile()
  } catch (e) {
    failure(e)
  }
}
function blank() {
  let n = 1
  while (sources.some((f) => fold(f.name) === 'script' + n + '.cs')) ++n
  return {
    name: 'Script' + n + '.cs',
    code:
      'using UnityEngine;\n\npublic class Script' +
      n +
      ' : MonoBehaviour\n{\n    void Start()\n    {\n    }\n}\n',
  }
}
el('new').onclick = () => {
  if (sources.length >= 512) {
    failure(Error('Limite de 512 scripts.'))
    return
  }
  if (cleanSeed()) sources[0] = blank()
  else sources.push(blank())
  select(sources.length - 1)
  dirty()
  input.focus()
  input.select()
}
el('remove').onclick = () => {
  if (!confirm('Remover ' + sources[index].name + ' do lote? As edições feitas aqui serão perdidas.')) return
  sources.splice(index, 1)
  if (!sources.length) sources.push({ ...example })
  select(Math.min(index, sources.length - 1))
  dirty()
}
for (const [button, target] of [
  ['help', 'guide'],
  ['credits', 'terms'],
]) {
  el(button).onclick = () => {
    el('guide').hidden = target !== 'guide'
    el('terms').hidden = target !== 'terms'
    el('info').showModal()
    el('info').scrollTop = 0
  }
}
document.addEventListener('keydown', (event) => {
  if ((event.ctrlKey || event.metaKey) && event.key === 'Enter' && !el('info').open) {
    event.preventDefault()
    compile()
  }
})
document.addEventListener('dragover', (e) => {
  if (!e.dataTransfer.types.includes('Files')) return
  e.preventDefault()
  document.body.classList.add('drag')
})
document.addEventListener('dragleave', (e) => {
  if (!e.relatedTarget) document.body.classList.remove('drag')
})
document.addEventListener('drop', (e) => {
  if (!e.dataTransfer.files.length) return
  e.preventDefault()
  document.body.classList.remove('drag')
  importCs([...e.dataTransfer.files])
})
select(0)
dirty()
