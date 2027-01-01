// SPDX-License-Identifier: MIT
const vscode = require('vscode')
const fs = require('node:fs')
const path = require('node:path')
const { Worker } = require('node:worker_threads')

function rootOf(file) {
  const scripts = path.dirname(file)
  return path.basename(scripts) === 'Scripts' && /\.cs$/i.test(file) ? path.dirname(scripts) : null
}

function isProject(root) {
  return (
    !!root &&
    ['Somnium.json', 'Somnium.dll', 'Projeto.csproj'].every((file) => fs.existsSync(path.join(root, file)))
  )
}

function setting(key, uri) {
  return vscode.workspace.getConfiguration('somnium', uri).get(key, true)
}

// Cada pasta tem um grafo de símbolos e uma coleção de diagnósticos separados.
// A fila do worker ordena as alterações antes do pedido que precisa delas.
class Session {
  constructor(root, extensionPath, report) {
    this.root = root
    this.extensionPath = extensionPath
    this.report = report
    this.serial = 0
    this.revision = 0
    this.pending = new Map()
    this.changed = new Set()
    this.reload = true
    this.problems = vscode.languages.createDiagnosticCollection('Somnium')
    const base = vscode.Uri.file(root)
    const files = vscode.workspace.createFileSystemWatcher(new vscode.RelativePattern(base, 'Scripts/*.cs'))
    for (const event of [files.onDidCreate, files.onDidChange, files.onDidDelete]) event(() => this.refresh())
    const api = vscode.workspace.createFileSystemWatcher(
      new vscode.RelativePattern(base, '{Somnium.dll,Somnium.json,Projeto.csproj}'),
    )
    for (const event of [api.onDidCreate, api.onDidChange, api.onDidDelete]) event(() => this.restart())
    this.subscriptions = [files, api, this.problems]
  }

  start() {
    this.reload = true
    const worker = new Worker(path.join(this.extensionPath, 'service.mjs'), {
      workerData: { root: this.root, framework: path.join(this.extensionPath, 'framework') },
    })
    this.worker = worker
    worker.on('message', ({ id, result, error }) => {
      const request = this.pending.get(id)
      if (!request) return
      this.pending.delete(id)
      if (error) {
        this.reload = true
        request.reject(Error(error))
      } else request.resolve(request.revision === this.revision ? result : null)
    })
    worker.on('error', (e) => {
      if (this.worker === worker) this.stop(e)
    })
    worker.on('exit', (code) => {
      if (this.worker === worker) this.stop(Error('Analisador encerrado com código ' + code))
    })
  }

  request(kind, file = '', offset = 0) {
    if (this.closed) return Promise.resolve(null)
    if (!this.worker) this.start()
    const buffers = Object.create(null)
    if (this.reload || this.changed.size) {
      for (const document of vscode.workspace.textDocuments) {
        if (document.uri.scheme !== 'file' || rootOf(document.fileName) !== this.root) continue
        if (this.reload || this.changed.has(document.fileName))
          buffers[path.basename(document.fileName)] = document.getText()
      }
    }
    const id = ++this.serial
    const result = new Promise((resolve, reject) =>
      this.pending.set(id, { resolve, reject, revision: this.revision }),
    )
    this.worker.postMessage({
      id,
      kind,
      file,
      offset,
      reload: this.reload,
      buffers: Object.keys(buffers).length ? buffers : undefined,
    })
    this.changed.clear()
    this.reload = false
    return result
  }

  refresh(document) {
    if (this.closed) return
    this.revision++
    if (document) this.changed.add(document.fileName)
    else this.reload = true
    clearTimeout(this.timer)
    if (!setting('diagnostics', vscode.Uri.file(this.root))) {
      this.problems.clear()
      return
    }
    this.timer = setTimeout(() => this.check().catch(this.report), 450)
  }

  async check() {
    clearTimeout(this.timer)
    const issues = await this.request('diagnostics')
    if (!issues || this.closed) return
    const groups = new Map()
    for (const problem of issues) {
      const { file, range, message, error, code } = problem
      const diagnostic = new vscode.Diagnostic(
        new vscode.Range(...range),
        message,
        error ? vscode.DiagnosticSeverity.Error : vscode.DiagnosticSeverity.Warning,
      )
      diagnostic.code = code
      diagnostic.source = 'Somnium'
      if (!groups.has(file)) groups.set(file, [])
      groups.get(file).push(diagnostic)
    }
    this.problems.clear()
    this.problems.set([...groups].map(([name, values]) => [this.uri(name), values]))
    return issues
  }

  uri(name) {
    return vscode.Uri.file(path.join(this.root, 'Scripts', name))
  }

  stop(error) {
    const worker = this.worker
    this.worker = null
    if (worker) void worker.terminate()
    for (const { reject, resolve } of this.pending.values())
      if (error) reject(error)
      else resolve(null)
    this.pending.clear()
    this.problems.clear()
  }

  restart() {
    if (this.closed) return
    this.stop()
    if (isProject(this.root)) this.refresh()
  }

  dispose() {
    this.closed = true
    clearTimeout(this.timer)
    this.stop()
    for (const subscription of this.subscriptions) subscription.dispose()
  }
}

module.exports = { rootOf, isProject, setting, Session }
