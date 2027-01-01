// SPDX-License-Identifier: MIT
const vscode = require('vscode')
const path = require('node:path')
const { help, templates } = require('./help.cjs')
const { setting } = require('./session.cjs')
const { actions } = require('./fixes.cjs')

const kinds = vscode.CompletionItemKind
const apiScheme = 'somnium-api'
const selector = { language: 'csharp', scheme: 'file', pattern: '**/Scripts/*.cs' }

function methodText(item) {
  const args = Array.from({ length: item.generic }, (_, i) => '$' + (i + 1)).join(', ')
  const suffix = item.arguments ? '($' + (item.generic + 1) + ')$0' : '()$0'
  return new vscode.SnippetString(item.name + (args ? '<' + args + '>' : '') + suffix)
}

function complete(document, position, data) {
  const result = []
  const line = document.lineAt(position.line).text
  const following = line.slice(position.character)
  const call = !/^\s*[<(]/.test(following)
  const word = document.getWordRangeAtPosition(position, /[\p{L}\p{N}_]+/u)
  const range = word ?? new vscode.Range(position, position)
  for (const symbol of data.items) {
    const { name, text, key, kind, count } = symbol
    const item = new vscode.CompletionItem(name, kinds[kind] ?? kinds.Text)
    item.range = range
    item.sortText = (symbol.local ? '0' : key ? '1' : '3') + name
    item.detail = text + (count > 1 ? '  (+' + (count - 1) + ')' : '')
    item.documentation = help(key)
    if (kind === 'Method' && call) {
      item.insertText = methodText(symbol)
      if (symbol.arguments && !symbol.generic)
        item.command = { command: 'editor.action.triggerParameterHints', title: 'Mostrar parâmetros' }
    }
    result.push(item)
  }
  if (!data.member && (data.inMethod || data.inType || /^\s*\w*\s*$/.test(document.getText()))) {
    const stem = path.parse(document.fileName).name
    const before = line.slice(0, position.character)
    for (const { name, note, code } of templates(stem, document.getText(), before, data.inMethod)) {
      const item = new vscode.CompletionItem(name, kinds.Snippet)
      item.range = range
      item.sortText = '1' + name
      item.detail = 'Somnium • ' + note
      item.insertText = new vscode.SnippetString(code)
      item.documentation = new vscode.MarkdownString().appendCodeblock(
        code.replace(/\$\{\d+:([^}]+)\}/g, '$1').replace(/\$\d+/g, ''),
        'csharp',
      )
      result.push(item)
    }
  }
  return result
}

// Uma declaração virtual somente para leitura. Nunca materializar definições
// de tipos da engine como arquivos .cs dentro da pasta do jogo.
async function apiLocation(session, key, pages) {
  const [name, member] = key.split('.')
  const types = await session.request('api', name)
  if (!types) return
  const lines = [
    '// Somnium • Referência da API do projeto',
    '// ' + help(name),
    '',
    'namespace Somnium;',
    '',
  ]
  const keywords = {
    Class: 'class',
    Delegate: 'delegate',
    Interface: 'interface',
    Struct: 'struct',
    Enum: 'enum',
  }
  let line = 5
  for (const type of types) {
    lines.push(
      'public ' +
        (keywords[type.kind] ?? 'class') +
        ' ' +
        type.title +
        (type.parent ? ' : ' + type.parent : ''),
      '{',
    )
    let previous
    for (const item of type.members) {
      if (item.name !== previous) {
        const note = help(item.key)
        if (note && !note.startsWith('Membro de ')) lines.push('    // ' + note)
        previous = item.name
      }
      if (item.name === member && line === 5) line = lines.length
      const end = item.kind === 'EnumMember' ? ',' : item.text.endsWith('}') ? '' : ';'
      lines.push('    ' + item.text + end)
    }
    lines.push('}', '')
  }
  const uri = vscode.Uri.from({ scheme: apiScheme, path: '/' + session.pageId + '/' + name + '.cs' })
  pages.set(uri.toString(), lines.join('\n'))
  return new vscode.Location(uri, new vscode.Position(line, Math.max(0, lines[line].indexOf(member ?? name))))
}

function register(context, lookup, report) {
  const pages = new Map()
  const { languages } = vscode
  const request = async (kind, doc, pos, token, option) => {
    if (token.isCancellationRequested || (option && !setting(option, doc.uri))) return
    const session = lookup(doc)
    if (!session) return
    try {
      const version = doc.version
      const data = await session.request(kind, path.basename(doc.fileName), doc.offsetAt(pos))
      if (data && !token.isCancellationRequested && doc.version === version) return data
    } catch (error) {
      report(error)
    }
  }
  context.subscriptions.push(
    languages.registerCodeActionsProvider(selector, actions(lookup, report), {
      providedCodeActionKinds: [vscode.CodeActionKind.QuickFix],
    }),
    vscode.workspace.registerTextDocumentContentProvider(apiScheme, {
      provideTextDocumentContent(uri) {
        return pages.get(uri.toString())
      },
    }),
    languages.registerCompletionItemProvider(
      selector,
      {
        async provideCompletionItems(doc, pos, token) {
          const result = await request('complete', doc, pos, token, 'suggestions')
          if (result) return complete(doc, pos, result)
        },
      },
      '.',
    ),
    languages.registerHoverProvider(selector, {
      async provideHover(doc, pos, token) {
        const result = await request('hover', doc, pos, token)
        if (!result) return
        const md = new vscode.MarkdownString().appendCodeblock(result.text, 'csharp')
        if (result.key) md.appendText('\n' + help(result.key))
        return new vscode.Hover(
          md,
          new vscode.Range(doc.positionAt(result.range[0]), doc.positionAt(result.range[1])),
        )
      },
    }),
    languages.registerSignatureHelpProvider(
      selector,
      {
        async provideSignatureHelp(doc, pos, token) {
          const result = await request('signature', doc, pos, token, 'signatures')
          if (!result?.length) return
          const signatures = new vscode.SignatureHelp()
          signatures.signatures = result.map((s) => {
            const info = new vscode.SignatureInformation(s.text, help(s.key))
            info.parameters = s.parameters.map((p) => new vscode.ParameterInformation(p))
            info.activeParameter = s.index
            return info
          })
          signatures.activeSignature = 0
          signatures.activeParameter = result[0].index
          return signatures
        },
      },
      '(',
      ',',
    ),
    languages.registerDefinitionProvider(selector, {
      async provideDefinition(doc, pos, token) {
        const result = await request('definition', doc, pos, token)
        const session = lookup(doc)
        if (!session || !result) return
        if (result.file)
          return new vscode.Location(session.uri(result.file), new vscode.Range(...result.range))
        if (result.key) return apiLocation(session, result.key, pages)
      },
    }),
    vscode.workspace.onDidCloseTextDocument((doc) => {
      if (doc.uri.scheme === apiScheme) pages.delete(doc.uri.toString())
    }),
  )
  return async function showApi(session) {
    const names = await session.request('types')
    if (!names) return
    const name = await vscode.window.showQuickPick(names, {
      title: 'Somnium • API do projeto',
      placeHolder: 'Procure um tipo, por exemplo Rigidbody2D ou Transform',
    })
    if (!name) return
    const location = await apiLocation(session, name, pages)
    if (location)
      await vscode.window.showTextDocument(location.uri, { selection: location.range, preview: true })
  }
}

module.exports = { register }
