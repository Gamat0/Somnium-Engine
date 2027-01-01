// SPDX-License-Identifier: MIT
const vscode = require('vscode')
const path = require('node:path')
const { Session, isProject, rootOf } = require('./session.cjs')
const { register } = require('./providers.cjs')

function activate(context) {
  const sessions = new Map()
  const { window, workspace, commands } = vscode
  const output = window.createOutputChannel('Somnium • C#', { log: true })
  const status = window.createStatusBarItem('somnium.api', vscode.StatusBarAlignment.Right, 20)
  status.name = 'Somnium • API C#'
  status.text = '$(symbol-class) Somnium'
  status.command = 'somnium.api'
  status.tooltip = 'Consultar a API C# deste projeto'
  let lastError = ''
  let pageId = 0

  function report(error) {
    const message = error?.message ?? String(error)
    if (message === lastError) return
    lastError = message
    output.error(message)
    void window.showWarningMessage('Somnium • ' + message, 'Ver saída').then((choice) => {
      if (choice) output.show()
    })
  }

  function project(root) {
    if (!root) return
    if (sessions.has(root)) return sessions.get(root)
    if (!isProject(root)) return
    const session = new Session(root, context.extensionPath, report)
    session.pageId = ++pageId
    sessions.set(root, session)
    session.refresh()
    return session
  }

  function lookup(doc) {
    if (doc?.uri.scheme === 'file' && doc.languageId === 'csharp') return project(rootOf(doc.fileName))
  }

  function focus() {
    const session = lookup(window.activeTextEditor?.document)
    if (session) status.show()
    else status.hide()
  }

  async function choose() {
    const selected = lookup(window.activeTextEditor?.document)
    if (selected) return selected
    const roots = new Set(sessions.keys())
    for (const folder of workspace.workspaceFolders ?? []) {
      if (folder.uri.scheme !== 'file') continue
      const file = folder.uri.fsPath
      const root = path.basename(file) === 'Scripts' ? path.dirname(file) : file
      if (isProject(root)) roots.add(root)
    }
    if (!roots.size) {
      void window.showInformationMessage(
        'Abra a pasta exportada pela Somnium com Somnium.json, Somnium.dll e Projeto.csproj.',
      )
      return
    }
    const root =
      roots.size === 1 ? [...roots][0] : await window.showQuickPick([...roots], { title: 'Projetos Somnium' })
    if (root) return project(root)
  }

  function command(id, action) {
    return commands.registerCommand('somnium.' + id, async () => {
      try {
        const session = await choose()
        if (session) await action(session)
      } catch (error) {
        report(error)
      }
    })
  }

  const showApi = register(context, lookup, report)
  context.subscriptions.push(
    output,
    status,
    {
      dispose() {
        for (const session of sessions.values()) session.dispose()
      },
    },
    command('api', showApi),
    command('check', async (session) => {
      session.reload = true
      const issues = await session.check()
      if (!issues) return
      const errors = issues.filter((item) => item.error).length
      if (issues.length) await commands.executeCommand('workbench.actions.view.problems')
      void window.showInformationMessage(
        issues.length
          ? 'Somnium • ' + errors + ' erro(s) e ' + (issues.length - errors) + ' aviso(s).'
          : 'Somnium • Scripts verificados sem erros ou avisos.',
      )
    }),
    command('restart', (session) => {
      lastError = ''
      session.restart()
      output.info('Assistência recarregada para ' + path.basename(session.root))
    }),
    workspace.onDidOpenTextDocument((doc) => lookup(doc)?.refresh(doc)),
    workspace.onDidChangeTextDocument(({ document, contentChanges }) => {
      if (contentChanges.length) lookup(document)?.refresh(document)
    }),
    workspace.onDidCloseTextDocument((doc) => {
      if (doc.uri.scheme !== 'file') return
      const root = rootOf(doc.fileName)
      const session = sessions.get(root)
      if (!session) return
      if (workspace.textDocuments.some((d) => d.uri.scheme === 'file' && rootOf(d.fileName) === root))
        session.refresh()
      else {
        session.dispose()
        sessions.delete(root)
      }
    }),
    workspace.onDidChangeConfiguration((event) => {
      if (event.affectsConfiguration('somnium')) for (const s of sessions.values()) s.refresh()
    }),
    window.onDidChangeActiveTextEditor(focus),
  )
  for (const doc of workspace.textDocuments) lookup(doc)
  focus()
}

module.exports = { activate }
