// SPDX-License-Identifier: MIT
const vscode = require('vscode')
const path = require('node:path')

// Distância de edição curta, incluindo a troca de duas letras vizinhas.
// Só oferecer se houver um vencedor claro entre os membros do receptor.
function distance(a, b) {
  if (Math.abs(a.length - b.length) > 2) return 3
  let prior
  let row = Array.from({ length: b.length + 1 }, (_, j) => j)
  for (let i = 1; i <= a.length; ++i) {
    const next = [i]
    for (let j = 1; j <= b.length; ++j) {
      next[j] = Math.min(next[j - 1] + 1, row[j] + 1, row[j - 1] + Number(a[i - 1] !== b[j - 1]))
      if (i > 1 && j > 1 && a[i - 2] === b[j - 1] && a[i - 1] === b[j - 2])
        next[j] = Math.min(next[j], prior[j - 2] + 1)
    }
    prior = row
    row = next
  }
  return row[b.length]
}

function closest(word, items) {
  let selected
  let tied = false
  let best = word.length < 4 ? 0 : word.length < 8 ? 1 : 2
  const value = word.toLowerCase()
  for (const name of new Set(items.map((item) => item.name))) {
    if (name === word) return
    const score = distance(value, name.toLowerCase())
    if (score > best) continue
    tied = score === best && selected !== undefined
    selected = name
    best = score
  }
  return tied ? undefined : selected
}

function actions(lookup, report) {
  return {
    async provideCodeActions(doc, range, context, token) {
      const issues = context.diagnostics.filter((d) => d.source === 'Somnium' && d.range.intersection(range))
      if (!issues.length || token.isCancellationRequested) return
      const session = lookup(doc)
      if (!session) return
      const version = doc.version
      const result = []
      function fix(issue, title, edit) {
        const action = new vscode.CodeAction(title, vscode.CodeActionKind.QuickFix)
        action.diagnostics = [issue]
        action.edit = edit
        action.isPreferred = true
        result.push(action)
      }
      try {
        for (const issue of issues.slice(0, 5)) {
          if (token.isCancellationRequested) return
          const code = issue.code?.value ?? issue.code
          const word = doc.getText(issue.range)
          if (!/^[\p{L}_][\p{L}\p{N}_]{0,79}$/u.test(word)) continue
          const edit = new vscode.WorkspaceEdit()
          if (code === 'CS1061' || code === 'CS0117') {
            const data = await session.request(
              'complete',
              path.basename(doc.fileName),
              doc.offsetAt(issue.range.end),
            )
            if (!data?.member) continue
            const name = closest(word, data.items)
            if (!name || !/^[\p{L}_][\p{L}\p{N}_]*$/u.test(name)) continue
            edit.replace(doc.uri, issue.range, name)
            fix(issue, 'Somnium • Substituir por ' + name, edit)
          } else if (code === 'CS0246' || code === 'CS0103') {
            const source = doc.getText()
            if (/^\s*(?:global\s+)?using\s+(Somnium|UnityEngine)\s*;/m.test(source)) continue
            const types = await session.request('types')
            if (!types || (!types.includes(word) && word !== 'MonoBehaviour')) continue
            const ns = /\bMonoBehaviour\b/.test(source) ? 'UnityEngine' : 'Somnium'
            const eol = doc.eol === vscode.EndOfLine.CRLF ? '\r\n' : '\n'
            const header = /^(?:(?:[ \t]*\/\/.*|[ \t]*global\s+using\s+.*;[ \t]*|[ \t]*)\r?\n)*/.exec(
              source,
            )[0]
            edit.insert(doc.uri, doc.positionAt(header.length), 'using ' + ns + ';' + eol)
            fix(issue, 'Somnium • Adicionar using ' + ns, edit)
          }
        }
      } catch (error) {
        report(error)
      }
      if (!token.isCancellationRequested && doc.version === version) return result
    },
  }
}

module.exports = { actions }
