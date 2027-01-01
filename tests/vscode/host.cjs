// SPDX-License-Identifier: MIT
// Testa o VSIX instalado. Nenhuma chamada vai para os provedores por import direto.
const vscode = require('vscode')
const assert = require('node:assert/strict')
const path = require('node:path')
const fs = require('node:fs')
const { commands, languages, Uri, workspace, window } = vscode

async function until(condition, label) {
  for (let i = 0; i < 160; ++i) {
    if (await condition()) return
    await new Promise((resolve) => setTimeout(resolve, 100))
  }
  throw Error('Tempo excedido em ' + label)
}

async function run() {
  const dir = workspace.workspaceFolders[0].uri.fsPath
  const log = (name) => fs.appendFileSync(path.join(dir, '..', 'checks.log'), name + '\n')
  const api = vscode.extensions.getExtension('somnium-engine.somnium-csharp')
  assert.ok(api, 'VSIX instalado')
  const open = async (file, base = dir) => {
    const doc = await workspace.openTextDocument(Uri.file(path.join(base, 'Scripts', file)))
    await window.showTextDocument(doc)
    return doc
  }
  const changes = async (doc, text) => {
    const edit = new vscode.WorkspaceEdit()
    edit.replace(doc.uri, new vscode.Range(doc.positionAt(0), doc.positionAt(doc.getText().length)), text)
    assert.ok(await workspace.applyEdit(edit))
  }
  const pos = (doc, pattern, delta = 0) => {
    const begin = doc.getText().indexOf(pattern)
    assert.notEqual(begin, -1, pattern)
    return doc.positionAt(begin + delta)
  }
  const execute = (command, doc, position) =>
    commands.executeCommand('vscode.execute' + command + 'Provider', doc.uri, position)
  const suggest = async (doc, position) => {
    const response = await execute('CompletionItem', doc, position)
    return response?.items ?? []
  }
  const issues = (doc) => languages.getDiagnostics(doc.uri).filter((d) => d.source === 'Somnium')
  const sample = await open('Rotores.cs')
  await until(() => api.isActive, 'ativação automática do VSIX')
  log('Extensão ativa ao abrir o script')
  const start = pos(sample, 'AddTorque')
  const suggestions = await suggest(sample, start)
  log('Sugestões em Rigidbody ' + suggestions.length)
  assert.ok(suggestions.some((i) => i.label === 'AddTorque' && i.detail.includes('Rigidbody.')))
  assert.ok(!suggestions.some((i) => i.label === 'simulated'))
  const signature = await execute('SignatureHelp', sample, pos(sample, 'impulso, ForceMode'))
  assert.equal(signature?.activeParameter, 2)
  assert.ok(signature.signatures.length >= 2)
  const hover = await execute('Hover', sample, start.translate(0, 2))
  assert.match(
    hover
      .flatMap((h) => h.contents)
      .map((m) => m.value ?? m)
      .join('\n'),
    /inércia/,
  )
  const references = await execute('Definition', sample, start.translate(0, 2))
  const reference = references.find((location) => location.uri?.scheme === 'somnium-api')
  assert.ok(reference, 'Referência da Somnium')
  const page = await workspace.openTextDocument(reference.uri)
  assert.match(page.lineAt(reference.range.start.line).text, /AddTorque/)
  assert.ok(!issues(sample).some((d) => d.severity === vscode.DiagnosticSeverity.Error))
  log('Sobrecargas, parâmetros, ajuda e F12 na referência da engine')

  const test = await open('Teste.cs')
  const items = await suggest(test, new vscode.Position(0, 0))
  assert.ok(
    items
      .find((i) => i.label === 'somcomponente')
      ?.insertText?.value.includes('class Teste : SomniumBehaviour'),
  )
  log('Modelo com nome do arquivo')
  const prefix = async (code, word, label, expected) => {
    await changes(test, code)
    const matches = await suggest(test, pos(test, word, word.length))
    const item = matches.find((i) => i.label === label && i.kind === vscode.CompletionItemKind.Snippet)
    assert.ok(item?.insertText?.value.includes(expected), word + ' → ' + label)
  }
  await prefix('somcom', 'somcom', 'somcomponente', 'class Teste : SomniumBehaviour')
  const component = 'using Somnium;\npublic class Teste : SomniumBehaviour {\n    '
  await prefix(component + 'somcorpo2\n}', 'somcorpo2', 'somcorpo2d', 'GetComponent<Rigidbody2D>()')
  await prefix(component + 'OnTrig\n}', 'OnTrig', 'OnTriggerEnter2D', 'Collider2D outro')
  await prefix(component + 'void Start(){\n    somlo\n}\n}', 'somlo', 'somlog', 'Debug.Log')
  log('Modelos durante a digitação na raiz, na classe e no método')
  const native =
    'using Somnium;\r\npublic class Teste : SomniumBehaviour {\r\n    void Update(){ var corpo = GetComponent<Rigidbody2D>(); corpo. }\r\n}'
  await changes(test, native)
  const body = await suggest(test, pos(test, 'corpo.', 6))
  assert.ok(body.some((i) => i.label === 'simulated'))
  assert.ok(body.some((i) => i.label === 'useAutoMass'))
  assert.ok(body.some((i) => i.label === 'AddTorque'))
  assert.ok(!body.some((i) => i.label === 'FixedUpdate'))
  log('C# incompleto e inferência de var com Rigidbody2D')
  const unity =
    'using UnityEngine; public class Teste : MonoBehaviour { void Update(){ transform.position = Vector3.zero; transform.Inexistente(); } }'
  await changes(test, unity)
  await until(() => issues(test).some((d) => d.code === 'CS1061'), 'diagnóstico sem salvar')
  const bad = issues(test).find((d) => d.code === 'CS1061')
  assert.equal(test.getText(bad.range), 'Inexistente')
  assert.ok(!issues(test).some((d) => d.code === 'CS0246'))
  await changes(test, unity.replace('Inexistente()', 'Rotate(0, 1, 0)'))
  await until(() => !issues(test).length, 'limpeza do diagnóstico')
  log('UnityEngine, erro no intervalo original e correção antes de salvar')
  const correct = async (id, expected) => {
    await until(() => issues(test).some((d) => d.code === id), 'correção de ' + id)
    const issue = issues(test).find((d) => d.code === id)
    const actions = await commands.executeCommand('vscode.executeCodeActionProvider', test.uri, issue.range)
    const action = actions.find((a) => a.title.includes(expected))
    assert.ok(action?.edit, 'Correção para ' + expected)
    assert.ok(await workspace.applyEdit(action.edit))
    await until(() => !issues(test).length, 'resultado da correção')
  }
  await changes(
    test,
    'using Somnium; class Teste : SomniumBehaviour { void Start(){ GetComponent<Rigidbody2D>().AddTorqe(3); } }',
  )
  await correct('CS1061', 'AddTorque')
  assert.ok(test.getText().includes('.AddTorque(3)'))
  await changes(test, '// autoria\npublic class Teste : SomniumBehaviour {}')
  await correct('CS0246', 'using Somnium')
  assert.ok(test.getText().replaceAll('\r', '').startsWith('// autoria\nusing Somnium;'))
  log('Correções rápidas de membro e importação com prévia de alteração')
  await changes(
    test,
    'using Somnium;\npublic class Teste : SomniumBehaviour {\n    \n    void Update(){ var alvo = GetComponent<Rotores>(); alvo.impulso = 2; }\n}',
  )
  const hooks = await suggest(test, new vscode.Position(2, 4))
  assert.ok(hooks.some((i) => i.label === 'OnTriggerEnter2D'))
  assert.ok(!hooks.some((i) => i.label === 'Update' && i.kind === vscode.CompletionItemKind.Snippet))
  const [definition] = await execute('Definition', test, pos(test, 'impulso', 2))
  assert.equal(definition.uri.toString(), sample.uri.toString())
  assert.equal(sample.getText(definition.range), 'impulso')
  log('Ciclo de vida e F12 em outro script do projeto misto')
  const companion = path.join(dir, 'Scripts', 'AlvoTesteDisco.cs')
  await changes(test, component + 'void Start(){ AlvoTesteDisco.Mover(); }\n}')
  await until(() => issues(test).some((d) => d.code === 'CS0103'), 'tipo ausente antes de criar o arquivo')
  fs.writeFileSync(companion, 'class AlvoTesteDisco { public static void Mover(){} }', { flag: 'wx' })
  try {
    await until(() => !issues(test).length, 'arquivo criado por outro editor')
    fs.writeFileSync(companion, 'class AlvoTesteDisco { public static void Girar(){} }')
    await until(() => issues(test).some((d) => d.code === 'CS0117'), 'método alterado no disco')
  } finally {
    fs.unlinkSync(companion)
  }
  await until(() => issues(test).some((d) => d.code === 'CS0103'), 'arquivo removido por outro editor')
  assert.ok(test.isDirty && test.getText().includes('AlvoTesteDisco.Mover()'))
  log('Criação, edição e remoção em disco preservam o texto ainda não salvo')
  await changes(
    test,
    'using Somnium;\npublic class Teste : SomniumBehaviour { void Update(){ /* transform. */ } }',
  )
  const comment = await suggest(test, pos(test, 'transform.', 10))
  assert.ok(!comment.some((i) => i.detail?.includes('Transform.')))
  await changes(test, '')
  await test.save()
  const foreign = await open('Externo.cs', path.join(dir, '..', 'CSharp'))
  const otherItems = await suggest(foreign, pos(foreign, 'transform.', 10))
  assert.ok(!otherItems.some((i) => i.detail?.includes('Transform.')))
  assert.equal(issues(foreign).length, 0)
  log('Sem interferência em comentários ou pastas C# externas')
  log('OK')
}

module.exports = {
  run: async () => {
    try {
      await run()
    } catch (error) {
      fs.writeFileSync(path.join(workspace.workspaceFolders[0].uri.fsPath, '..', 'failure.log'), error.stack)
      throw error
    }
  },
}
