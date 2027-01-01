// SPDX-License-Identifier: MIT
// Monta e relê pacotes locais. Nenhum arquivo é enviado para um servidor.
import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import {
  mkdirSync,
  mkdtempSync,
  readFileSync,
  readdirSync,
  writeFileSync,
  existsSync,
  renameSync,
} from 'node:fs'
import { join } from 'node:path'
import { zipSync, unzipSync } from 'fflate'
import { gallery } from './template-gallery.mjs'

const read = (name) => readFileSync(name)
const version = JSON.parse(read('package.json')).version
if (!/^\d+\.\d+\.\d+$/.test(version)) throw Error('Versão de pacote inválida.')
const banner = 'Somnium-' + version
const rootWindows = 'dist/Windows-' + version + '/'
const manifest = JSON.parse(read(rootWindows + 'Files.json'))
const windowsFiles = [...manifest.editor, ...manifest.player]
const win = {},
  source = {},
  examples = {},
  sums = []
const checksum = (bytes) => createHash('sha256').update(bytes).digest('hex')
const roots = [
  'art',
  'docs',
  'editor',
  'engine',
  'extensions',
  'extras/Compatibilidade',
  'licenses',
  'managed',
  'native',
  'player',
  'scripts',
  'shaders',
  'tests',
  'windows',
]
const ok =
  /\.(?:mjs|ts|tsx|css|md|json|svg|png|webp|ico|ps1|py|txt|lua|cs|csproj|props|cpp|hpp|h|c|hlsl|hlsli|rc|wasm|bin|fbx|glb)$/i
// Em uma árvore compartilhada, rascunhos locais de outra revisão podem
// coexistir com as fontes prontas. O modo padrão também funciona sem Git.
const tracked = process.argv.includes('--tracked')
  ? new Set(
      execFileSync('git', ['ls-files', '--cached', '-z'], {
        encoding: 'utf8',
        windowsHide: true,
        maxBuffer: 8 * 1024 * 1024,
      }).split('\0').filter(Boolean),
    )
  : null
const requiredFolders = new Set()
if (tracked) {
  for (const file of tracked) {
    for (let end = file.indexOf('/'); end !== -1; end = file.indexOf('/', end + 1))
      requiredFolders.add(file.slice(0, end))
  }
}
function collect(folder) {
  for (const entry of readdirSync(folder, { withFileTypes: true })) {
    const file = folder + '/' + entry.name
    if (tracked && !tracked.has(file) && !requiredFolders.has(file)) continue
    if (entry.isSymbolicLink()) throw Error('Link inesperado em ' + file)
    if (entry.isDirectory()) {
      if (!['bin', 'obj', '.vs', 'node_modules', '.git', '.local'].includes(entry.name)) collect(file)
    } else if (
      (ok.test(file) ||
        /^(extensions|tests)\/vscode\/[^/]+\.cjs$/.test(file) ||
        file === 'tests/fixtures/UnityInputManager.asset' ||
        file === 'extras/Compatibilidade/painel.html') &&
      !/^art\/brand\/(?!README\.md$)/i.test(file) &&
      !entry.name.startsWith('.')
    )
      source[file] = read(file)
  }
}
for (const name of roots) collect(name)
assert.deepEqual(
  Object.keys(source)
    .filter((f) => /\.(?:glb|fbx)$/i.test(f))
    .sort(),
  ['art/guide/Braco.fbx', 'art/guide/Guia.fbx', 'art/guide/Guia.glb'],
  'Revise a autoria e a licença dos modelos antes de empacotar.',
)
for (const name of [
  'README.md',
  'CONTRIBUTING.md',
  'CHANGELOG.md',
  '.gitattributes',
  '.github/ISSUE_TEMPLATE/erro.md',
  '.github/ISSUE_TEMPLATE/recurso.md',
  '.github/PULL_REQUEST_TEMPLATE.md',
  'LICENSE',
  'CMakeLists.txt',
  'package.json',
  'package-lock.json',
  'tsconfig.json',
  '.editorconfig',
  '.gitignore',
  '.prettierrc.json',
  '.clang-format',
])
  source[name] = read(name)
for (const f of [
  'engine/runtime.bin',
  'engine/compiler.bin',
  'engine/dotnet.bin',
  'engine/core.wasm',
  'managed/api/Engine.cs',
  'managed/api/SceneManager.cs',
  'art/components/Lanternas.cs',
  'editor/forest.ts',
  'engine/scene-set.ts',
  'managed/windows/Hub.cs',
  'managed/windows/HubTrash.cs',
  'managed/windows/Hub.Creation.cs',
  'managed/windows/Hub.Management.cs',
  'managed/windows/Hub.Library.cs',
  'managed/windows/Verification.Library.cs',
  'managed/windows/Panels/ComponentPalette.cs',
  'managed/windows/Panels/HierarchyPlacement.cs',
  'managed/windows/Panels/ProjectBrowser.Query.cs',
  'docs/Hub-Windows.md',
  'docs/Hierarquia-Windows.md',
  'docs/Busca-e-paineis-Windows.md',
  'docs/Vista-2D-Windows.md',
  'docs/Vista-Jogo-Windows.md',
  'docs/Eventos-e-reuso-Windows.md',
  'managed/windows/Panels/QuickSearch.cs',
  'managed/windows/Panels/SceneReferences.cs',
  'managed/windows/Panels/InspectorDebug.cs',
  'managed/windows/Panels/Layouts.cs',
  'managed/api/GridBounds.cs',
  'managed/api/Events.cs',
  'managed/api/Pool.cs',
  'managed/api/BodyQueries.cs',
  'managed/api/BodyMotion.cs',
  'managed/api/ContactFilter2D.cs',
  'managed/api/BufferedPhysics.cs',
  'managed/api/FilteredQueries2D.cs',
  'native/box-queries.hpp',
  'native/capsule-queries.hpp',
  'docs/Painel-Projeto-Windows.md',
  'docs/Componentes-Windows.md',
  'managed/windows/Panels/SceneComposition.cs',
  'native/d3d12/frustum.hpp',
  'managed/windows/Import/UnityConversion.cs',
  'managed/compiler/UnityPort.cs',
  'tests/fixtures/SinalDaCena.cs',
  'tests/signals.ts',
  'tests/contact-behavior.ts',
  'managed/api/Renderers.cs',
  'extras/Compatibilidade/painel.html',
  'extras/Compatibilidade/estilo.css',
  'extras/Compatibilidade/interface.mjs',
  'extras/Compatibilidade/compilador.mjs',
  'extras/Compatibilidade/gerar.mjs',
  'extras/Compatibilidade/testar.mjs',
  'extras/Compatibilidade/validar-ide.mjs',
  'extras/Compatibilidade/LEIA-ME.md',
  'art/observatory.json',
  'editor/hangar.ts',
  'editor/duet.ts',
  'editor/labs.ts',
  'art/components/Farol.cs',
  'art/components/Impacto.cs',
  'art/components/Perfis.cs',
  'art/components/CicloSolar.cs',
  'scripts/skybox-example.mjs',
  'tests/skybox.mjs',
  'tests/skybox-ui.mjs',
  'tests/SkyboxChecks.cs',
  'art/pipelines.json',
  'managed/api/Multiplayer.cs',
  'engine/multiplayer.ts',
  'managed/windows/Runtime/MatchWire.cs',
  'managed/windows/Runtime/MatchRoom.cs',
  'native/physics-continuous.hpp',
  'native/physics-oriented.hpp',
  'native/physics-impact.hpp',
  'native/physics-patch.hpp',
  'native/physics-support.hpp',
  'engine/terrain-arc.ts',
  'engine/terrain-triangle.ts',
  'tests/web-transform-drag.mjs',
  'tests/impact-rotation.ts',
  'tests/windows-authoring/ImpactPreviewChecks.cs',
  'engine/collider-pose.ts',
  'editor/collider-gizmo.ts',
  'managed/windows/Import/UnityShaderGraph.cs',
  'scripts/windows-studies.mjs',
  'scripts/pipeline-study.mjs',
  'docs/Multiplayer-Windows.md',
  'docs/API-Unity-Windows.md',
  'docs/Fisica-Avancada-Windows.md',
  'docs/Contatos-e-Gravidade.md',
  'docs/Forcas-Acumuladas.md',
  'docs/Sincronizacao-Fisica.md',
  'engine/contact-frame.ts',
  'engine/physics-settings.ts',
  'engine/force.ts',
  'engine/query-transforms.ts',
  'managed/api/Contacts.cs',
  'managed/api/BodyShapes.cs',
  'managed/api/LegacyQueries2D.cs',
  'managed/api/PhysicsSettings.cs',
  'managed/api/PhysicsSync.cs',
  'managed/api/UnityRayQueries.cs',
  'managed/windows/Verification.PhysicsTiming.cs',
  'tests/oriented-bounds.ts',
  'tests/oriented-queries.ts',
  'tests/windows-authoring/ColliderOrientationChecks.cs',
  'tests/body-force.ts',
  'tests/body-shapes.ts',
  'tests/physics-sync.ts',
  'tests/queries-legacy2d.ts',
  'docs/Pipelines-Unity-Windows.md',
  'docs/Skybox-Windows.md',
  'managed/windows/Panels/ProjectBrowser.Models.cs',
  'managed/windows/Panels/Skybox.cs',
  'docs/Pilha-de-cameras.md',
  'docs/Passes-de-tela.md',
  'docs/Subgrafos-Unity.md',
  'docs/Matrizes-Camera.md',
  'docs/Cores-API.md',
  'editor/orbit-study.ts',
  'tests/camera-stack.mjs',
  'managed/windows/Rendering/ScreenPrograms.cs',
  'docs/Volumes-CSharp.md',
  'managed/api/CameraPipeline.cs',
  'managed/api/MaterialPropertyBlock.cs',
  'managed/api/Volumes.cs',
  'managed/windows/ViewportFlight.cs',
  'managed/windows/ViewportPointer.cs',
  'art/guide/Guia.fbx',
  'art/guide/Braco.fbx',
  'art/guide/Guia.glb',
  'engine/model-clips.ts',
  'art/components/Piloto.cs',
  'art/guide/Guia.py',
  'managed/windows/AssetsFbx.cs',
  'managed/windows/Panels/ComponentSearch.cs',
  'managed/windows/Verification.Discovery.cs',
  'managed/api/PhysicsComponents.cs',
  'docs/FBX-Windows.md',
  'docs/Corpos-CSharp-Windows.md',
  'docs/Recursos-e-limites-Windows.md',
  'native/fbx/Import.cpp',
  'native/fbx/Glb.hpp',
  'native/fbx/Mesh.hpp',
  'native/vendor/ufbx/ufbx.c',
  'native/vendor/ufbx/ufbx.h',
  'native/vendor/ufbx/LICENSE.txt',
  'scripts/fbx.ps1',
  'managed/vm/packages.lock.json',
  'art/boreal/BorealMission.cs',
  'art/lookout/MiranteSolar.cs',
  'art/tides/Travessia.cs',
  'art/looks/tides.webp',
  'art/looks/lookout.webp',
  'editor/lookout.ts',
  'editor/tides.ts',
  'editor/template-looks.ts',
  'editor/volume-controls.tsx',
  'docs/Modelos-e-estilos.md',
  'docs/Mirante-do-sol.md',
  'docs/Jardim-das-mares.md',
  'scripts/template-gallery.mjs',
  'player/example-look.ts',
  'scripts/template-covers.mjs',
  'tests/template-gallery.mjs',
  'tests/windows-template-preview.mjs',
  'docs/CSharp.md',
  'native/physics.cpp',
  'native/queries.hpp',
  'native/animation.cpp',
  'native/simulation.cpp',
  'native/host/Node.cpp',
  'windows/native-core.ts',
  'scripts/core-windows.ps1',
  'managed/editor/SceneTools.cs',
  'managed/editor/Catalog.cs',
  'managed/windows/Studio.cs',
  'managed/windows/Rendering/SceneRenderer.cs',
  'managed/windows/Runtime/NativeSession.cs',
  'windows/simulation.ts',
  'native/d3d12/Renderer.cpp',
  'shaders/d3d12/Scene.hlsl',
  'scripts/windows-native.ps1',
  'scripts/windows-files.mjs',
  'shaders/Grid.hlsl',
  'shaders/Outline.hlsl',
  'shaders/Sky.hlsl',
  'shaders/Surface.hlsl',
  'shaders/Particles.hlsl',
])
  assert.ok(source[f]?.length, 'Falta ' + f)
assert.ok(!Object.keys(source).some((k) => k.toLowerCase() === 'art/brand/somnium.png'))
assert.ok(manifest.player.includes('Runtime/Somnium.Core.node'), 'Núcleo x64 ausente no player.')
assert.ok(manifest.editor.includes('Somnium.Fbx.dll') && !manifest.player.includes('Somnium.Fbx.dll'))
assert.ok(manifest.editor.includes('ufbx-LICENSE.txt'))
assert.ok(manifest.player.includes('Somnium.exe'), 'O Player precisa do executável de origem de Jogar.exe.')
for (const host of ['Somnium.Hub.exe', 'Somnium.Editor.exe']) {
  assert.ok(manifest.editor.includes(host), 'Falta um executável do ambiente de criação · ' + host)
  assert.ok(!manifest.player.includes(host), 'Executável de criação no Player · ' + host)
  assert.ok(read(rootWindows + host).equals(read(rootWindows + 'Somnium.exe')), 'Versão diferente · ' + host)
}
const privateImage = 'art/brand/SOMNIUM.png'
for (const name of windowsFiles) {
  assert.ok(!name.includes('..') && !name.match(/webview|\.html$/i))
  win[name] = read(rootWindows + name)
}
if (
  read('dist/Licencas.txt').includes('Arte privada do Hub') ||
  (existsSync(privateImage) && win['Library/horizon.png'].equals(read(privateImage)))
)
  throw Error('A arte opcional está ativa. Gere o build com SOMNIUM_PUBLIC=1 e repita.')
for (const [f, data] of Object.entries(source)) {
  if (!/\.(?:ts|tsx|js|mjs|cjs|css|md|cs|ps1|json|cpp|hpp|h|hlsl|hlsli|c|html|lua)$/.test(f)) continue
  if (/[A-Z]:[\\/](?:Users|Documentos|Documents and Settings)[\\/]/i.test(data.toString()))
    throw Error('Caminho particular em ' + f)
}
const makeText = (lines) => Buffer.from(lines.join('\r\n') + '\r\n')
win['LEIA-ME.txt'] = makeText([
  'SOMNIUM ENGINE  ' + version,
  '',
  '1. Extraia a pasta inteira. Mantenha os arquivos juntos.',
  '2. Abra Somnium.Hub.exe no Windows x64. Somnium.exe também abre o Hub.',
  '3. Selecione um projeto ou escolha Novo projeto. Compare os estilos com Ctrl + 1 a 4.',
  '   Use F5 para testar um jogo. Depois dê um nome à cópia e clique em Criar projeto.',
  '   O projeto abre em outra janela, no Somnium.Editor.exe com Direct3D 12.',
  '   Você pode fechar o Hub sem interromper o editor.',
  '   Use Ctrl + N para criar em pasta ou arquivo portátil e Ctrl + O para abrir.',
  '   O menu de cada cartão permite duplicar, retirar da lista e mover para a lixeira.',
  '   Lixeira > Restaurar devolve o projeto à origem. Excluir exige confirmar o título.',
  '4. F5 inicia ou encerra o teste. Esc solta o mouse. Clique no jogo para prendê-lo de novo. F1 abre o guia.',
  '5. Use Adicionar componente para anexar scripts C# ao objeto selecionado.',
  '   Para receber sugestões no VS Code, use Scripts > Editor de scripts > Instalar assistência C# no VS Code.',
  '   Em um script, Ctrl+Espaço mostra membros da API e F12 abre a definição.',
  '6. Salve com Ctrl + S. Exportar jogo gera uma pasta Windows com Jogar.exe.',
  '7. Abra o Bosque das Lanternas no menu Tutoriais. Durante o jogo, L liga e desliga a luz.',
  '8. Em Tutoriais, abra o Hangar do Lume. Pressione F5 e use Espaço para acenar.',
  '9. Em Observatório e Vagalumes, mude para Vagalumes no menu Cena e reúna as oito luzes.',
  '10. Em Aprender, crie uma cópia do Farol da Enseada. Selecione o Sol e gire com E.',
  '    Pressione F5 e escolha o horário com 1 a 4. Espaço pausa e retoma o ciclo solar.',
  '11. Na Oficina de luz e movimento, use Espaço para desligar o motor. L e S controlam as sombras.',
  '',
  'F6 abre o Multiplayer. Em Tutoriais, abra Faróis do Céu para uma partida em equipe.',
  'Experimente também a Bancada de torque e os laboratórios de impactos e de luz pelo mesmo menu.',
  'No de luz, use 1, 2 e 3 para comparar perfis. M muda a emissão e C muda a cor.',
  'Pressione 4 para abrir Órbita de âmbar. X alterna os anéis, Z muda a profundidade.',
  'Use G para tons de cinza, N para negativo e I para alternar a força entre 40% e 100%.',
  'Nos perfis 2 e 3, V alterna o peso do volume e H reduz ou restaura a exposição.',
  'Na vista 3D, segure o botão direito para olhar. Use WASD, Q e E para voar.',
  'Ajuste a velocidade com a roda ou abra Câmera > Navegação livre.',
  'Consulte Windows.md e Runtime/Licencas.txt para detalhes e avisos.',
])
win.LICENSE = source.LICENSE
const games = {
  lookout: 'Mirante do Sol',
  tides: 'Jardim das Marés',
  prism: 'Prisma',
  stars: 'Rota das Estrelas',
  doors: 'As Duas Portas',
  archipelago: 'Ilhas de Âmbar',
  orbit: 'Órbita Zero',
  boreal: 'Estação Boreal',
}
for (const [key, title] of Object.entries(games)) {
  const playable = read('build/games/' + key + '.html')
  const raw = read('build/games/' + key + '.somnium')
  const p = JSON.parse(raw)
  assert.equal(p.name, title)
  assert.ok(
    !p.scenes.some((s) => s.entities.some((e) => e.script)) &&
      !p.prefabs.some((s) => s.entities.some((e) => e.script)),
    'Os exemplos usam C# ou regras visuais.',
  )
  assert.equal(playable.includes('id="somnium-runtime"'), p.scripts.length > 0)
  assert.ok(!playable.includes('id="somnium-compiler"'))
  examples['Jogos/' + title + '.html'] = playable
  examples['Projetos/' + title + '.somnium'] = raw
}
examples['Projetos/Bosque das Lanternas.somnium'] = win['Library/forest.somnium']
examples['Projetos/Observatório e Vagalumes.somnium'] = win['Library/observatory.somnium']
examples['Projetos/Hangar do Lume.somnium'] = win['Library/hangar.somnium']
examples['Projetos/Faróis do Céu.somnium'] = win['Library/duet.somnium']
examples['Projetos/Laboratório de impactos.somnium'] = win['Library/impact.somnium']
examples['Projetos/Eventos no Inspetor.somnium'] = source['tests/fixtures/Eventos.json']
examples['Projetos/Luzes do Cais.somnium'] = read('build/studies/cais.somnium')
examples['Projetos/Cursor em jogo.somnium'] = read('build/studies/cursor.somnium')
examples['Scripts/CursorEmJogo.cs'] = source['art/components/CursorEmJogo.cs']
examples['Capas/cais.png'] = source['docs/galeria/cais.png']
examples['Projetos/Bancada de torque.somnium'] = win['Library/torque.somnium']
examples['Projetos/Oficina de luz e movimento.somnium'] = win['Library/pendulum.somnium']
examples['Projetos/Laboratório de luz.somnium'] = win['Library/pipelines.somnium']
examples['Projetos/Farol da Enseada.somnium'] = win['Library/skybox.somnium']
const ide = mkdtempSync('build/projetos-ide-')
for (const [key, name] of [
  ...Object.entries(games).filter(([key]) => key !== 'doors'),
  ['events', 'Eventos no Inspetor'],
  ['cursor', 'Cursor em jogo'],
  ['cais', 'Luzes do Cais'],
  ['duet', 'Faróis do Céu'],
  ['pipelines', 'Laboratório de luz'],
  ['skybox', 'Farol da Enseada'],
  ['impact', 'Laboratório de impactos'],
  ['torque', 'Bancada de torque'],
  ['pendulum', 'Oficina de luz e movimento'],
]) {
  const project = JSON.parse(examples['Projetos/' + name + '.somnium'])
  const input = key === 'events' ? 'tests/fixtures/Eventos.json' :
    key === 'cais' || key === 'cursor' ? 'build/studies/' + key + '.somnium' :
    (Object.hasOwn(games, key) ? 'build/games/' : rootWindows + 'Library/') + key + '.somnium'
  if (key === 'events') {
    const page = join(ide, key + '.html')
    execFileSync(process.execPath, ['build/apps/scripts/cli.mjs', 'web', input, page], { windowsHide: true })
    examples['Estudos/' + name + '.html'] = read(page)
  }
  const dest = join(ide, name + '.zip')
  execFileSync(
    process.execPath,
    ['build/apps/scripts/cli.mjs', 'scripts', input, dest],
    { windowsHide: true },
  )
  const data = read(dest)
  const files = unzipSync(data)
  assert.equal(JSON.parse(Buffer.from(files['Somnium.json']).toString()).project.id, project.id)
  assert.equal(!!files['Somnium.Compiler.dll'], ['pipelines', 'impact', 'torque', 'pendulum', 'skybox', 'cursor'].includes(key))
  for (const script of project.scripts)
    assert.equal(Buffer.from(files['Scripts/' + script.name]).toString(), script.code)
  examples['IDE/' + name + '.zip'] = data
}
for (const file of ['Guia.fbx', 'Braco.fbx', 'Guia.glb'])
  examples['Modelos/' + file] = source['art/guide/' + file]
examples['Modelos/Guia.py'] = source['art/guide/Guia.py']
for (const [key, name] of [
  ['forest', 'Bosque das Lanternas'],
  ['cursor', 'Cursor em jogo'],
  ['cais', 'Luzes do Cais'],
  ['observatory', 'Observatório'],
  ['fireflies', 'Vagalumes'],
  ['hangar', 'Hangar do Lume'],
  ['duet', 'Faróis do Céu'],
  ['impact', 'Laboratório de impactos'],
  ['torque', 'Bancada de torque'],
  ['pendulum', 'Oficina de luz e movimento'],
  ['pipelines', 'Laboratório de luz'],
  ['skybox', 'Farol da Enseada'],
])
  examples['Estudos/' + name + '.html'] = read('build/studies/' + key + '.html')
examples['LEIA-ME.txt'] = makeText([
  'SOMNIUM  ' + version + '     |     EXEMPLOS',
  '',
  'Extraia a pasta inteira e abra index.html para comparar os estilos de cada jogo.',
  'Escolha um estilo para jogar ou salvar a cópia .somnium com esse visual.',
  'Em Jogos, abra um arquivo HTML para jogar sem conexão.',
  'Em Estudos, abra Cursor em jogo.html. Use 1, 2 e 3 para mudar o movimento e 4 e 5 para testar a mira.',
  'Em Projetos, abra Eventos no Inspetor.somnium. Selecione Botão Âmbar e veja aoAlternar.',
  'Pressione F5 para alternar as luzes pelos botões e emitir um pulso. Há uma cópia jogável em Estudos.',
  'Para editar, abra o Hub, pressione Ctrl + O e escolha um arquivo de Projetos.',
  'Os oito jogos ficam em Modelos. Ao criar um projeto, compare os estilos e pressione F5 para testar.',
  'Os nove estudos do Hub ficam em Aprender e no menu Tutoriais.',
  'A Oficina de luz e movimento também pode ser aberta em Tutoriais ou com Somnium.Editor.exe --oficina.',
  'Jardim das Marés    A e D ou setas, Espaço para saltar. Leve cinco pérolas até o farol.',
  'Mirante do Sol      WASD, botão direito ou IJKL, E para interagir e H para obter uma dica.',
  '',
  'Prisma              WASD ou setas, Espaço para pular. Colete os quatro cristais.',
  'Bosque das Lanternas é um estudo editável de Prisma com três cenas. L liga ou desliga as lanternas.',
  'Observatório e Vagalumes trazem duas cenas convertidas. Para trocar de cena no editor use o menu Cena.',
  'Vagalumes           A e D ou setas, Espaço para voar. Reúna as oito luzes.',
  'Hangar do Lume      A e D para girar, W e S para ajustar a altura, Espaço para acenar e R para voltar.',
  'Faróis do Céu       WASD e setas. Reúnam quatro núcleos e pousem juntos nos dois faróis.',
  'A versão HTML usa um teclado. F6 no Windows abre uma sala local ou em rede para 2 a 4 pessoas.',
  'Impactos            I alterna a parede da pista azul. Espaço lança três cápsulas. R repõe os objetos.',
  'Bancada de torque   Espaço aplica impulso, V inverte, B freia, I troca a interpolação e R reinicia.',
  'Oficina de luz e movimento   Espaço alterna o motor, L muda a borda da sombra e S alterna a intensidade.',
  'Luz                 1, 2, 3 ou Espaço alternam a cena sem volume e os perfis URP e HDRP convertidos.',
  '                    M alterna a emissão e C alterna a cor da esfera URP-Lit.',
  '                    Nos perfis 2 e 3, V alterna o peso do volume e H reduz ou restaura a exposição.',
  'Farol da Enseada    Use 1 a 4 para mudar o horário, Espaço para pausar ou retomar o ciclo e as setas para ajustá-lo.',
  'Em Modelos estão os FBX, o GLB do Lume e o script que gera os modelos no Blender.',
  'A pasta Estudos contém versões HTML independentes dessas experiências.',
  'Luzes do Cais       1 ajusta o luar, 2 as lanternas e 3 a luz do mastro sobre a vela.',
  'Em IDE, extraia o ZIP do jogo ou estudo e abra a pasta no VS Code com a extensão Somnium • Scripts C#.',
  'Para compilar externamente com o SDK .NET 10, abra Projeto.csproj.',
  'Edite os arquivos de Scripts. Para trazer as alterações, use Ferramentas > Scripts C# > Importar da IDE.',
  'As Duas Portas       WASD ou setas, E para interagir.',
  'Rota das Estrelas    A e D, Espaço para saltar.',
  'Ilhas de Âmbar       WASD, Espaço para pular. Ative o portal com três cristais.',
  'Órbita Zero          Enter para começar, A e D, Espaço ou F para disparar.',
  'Estação Boreal       WASD, botão direito e mouse ou IJKL para olhar, E para usar.',
  '',
  'P pausa a partida. R reinicia depois de uma vitória ou derrota.',
])
gallery(examples, win, version)
examples.LICENSE = source.LICENSE
examples['Licencas.txt'] = read('dist/Player-Licencas.txt')

mkdirSync('release', { recursive: true })
function pack(name, content) {
  const prefix = banner + '-' + name
  const file = join('release', prefix + '.zip')
  const items = Object.fromEntries(
    Object.keys(content)
      .sort()
      .map((k) => [prefix + '/' + k, content[k]]),
  )
  const packed = zipSync(items, { level: 6, mtime: new Date(2000, 0, 1) })
  const pending = file + '.part'
  writeFileSync(pending, packed)
  const verify = unzipSync(read(pending))
  assert.deepEqual(Object.keys(verify).sort(), Object.keys(items).sort())
  for (const [path, data] of Object.entries(items))
    assert.deepEqual(checksum(verify[path]), checksum(data), path)
  renameSync(pending, file)
  sums.push(checksum(read(file)) + '  ' + prefix + '.zip')
  console.log(
    file,
    '·',
    Object.keys(items).length,
    'arquivos verificados ·',
    (packed.length / 1048576).toFixed(2),
    'MiB',
  )
}
pack('Fonte', source)
pack('Windows-x64', win)
pack('Exemplos', examples)
pack('Web', {
  'index.html': read('dist/index.html'),
  'Manual.html': read('dist/Manual.html'),
  'Licencas.txt': read('dist/Licencas.txt'),
  LICENSE: source.LICENSE,
  'LEIA-ME.txt': makeText([
    'SOMNIUM ENGINE  ' + version + '   |   WEB',
    '',
    'Extraia a pasta e abra index.html em um navegador atual com WebGL 2 e WebAssembly.',
    'Manual.html inclui a documentação offline e a busca por Ctrl + K.',
    'Para guardar uma cópia fora do navegador, exporte o arquivo .somnium.',
    'O mesmo formato abre no editor Windows x64, que usa Direct3D 12.',
    'Os capítulos identificados como Guia do Windows descrevem ferramentas dessa edição.',
  ]),
})
await import('../extras/Compatibilidade/gerar.mjs')
for (const suffix of ['.html', '.zip']) {
  const name = banner + '-Conversor' + suffix
  sums.push(checksum(read(join('release', name))) + '  ' + name)
}
writeFileSync('release/SHA256SUMS-' + version + '.txt', sums.join('\n') + '\n')
