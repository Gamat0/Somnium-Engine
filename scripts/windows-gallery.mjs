// SPDX-License-Identifier: MIT
import { existsSync, readFileSync } from 'node:fs'
import { join, relative } from 'node:path'
import { createHash } from 'node:crypto'
import assert from 'node:assert/strict'
import { compareStudies, compareSkybox } from './windows-studies.mjs'

const studioLabels = {
  'editor-busca-global': 'Busca rápida por objeto, recurso, comando ou componente',
  'editor-usos': 'Objetos da cena que utilizam o material selecionado',
  'editor-inspetor-depuracao': 'Inspeção dos valores serializados em modo de depuração',
  'editor-referencia': 'Seletor de referências com caminho e prévia',
  'editor-cena-2d': 'Vista 2D da cena no plano XY',
  'editor-favoritos-camera': 'Enquadramentos favoritos da câmera de edição',
  'editor-jogo-formatos': 'Prévia em diferentes proporções de tela',
  'editor-projeto-favoritos': 'Pesquisas favoritas do painel Projeto',
  'editor-inspetor-filtro': 'Filtro de componentes do Inspetor',
  'editor-historico-inspetor': 'Histórico de seleções do Inspetor',
  'editor-layouts': 'Layouts com prévia e opção de abertura',
  'editor-painel-ampliado': 'Painel ampliado na área de trabalho',
  'editor-renomear-lote': 'Prévia de renomeação em lote',
  'editor-conjuntos-selecao': 'Conjuntos de seleção da Hierarquia',
  'editor-pai-padrao': 'Pai padrão para novos objetos',
}
const labels = {
  'editor-prisma': 'Área de trabalho do Prisma',
  'editor-hierarquia': 'Hierarquia e linhas de parentesco',
  'editor-projeto-grade': 'Miniaturas no painel Projeto',
  'editor-projeto-pesquisa': 'Pesquisa com filtros de tipo',
  'editor-console': 'Detalhes da mensagem selecionada no Console',
  'editor-adicionar': 'Seletor de componentes',
  'editor-componentes': 'Busca de componentes',
  'editor-corpo': 'Corpo e colisor no Inspetor',
  'editor-lume': 'Seleção de clipes e tutorial do Hangar',
  'editor-busca': 'Filtro de script e Rigidbody2D na Hierarquia',
  'hangar-lume': 'Hangar do Lume em Direct3D 12',
  'hangar-aceno': 'Aceno com animação de FBX controlada por C#',
  'editor-duplo': 'Cena e jogo lado a lado',
  'editor-inspetor': 'Edição no Inspetor',
  'editor-camera': 'Câmera fixada na cena',
  'editor-compacto': 'Layout compacto',
  'editor-modelos': 'Biblioteca de modelos pessoais',
  'editor-camadas': 'Camadas por câmera',
  'editor-atalhos': 'Atalhos de teclado',
  'editor-guia': 'Manual integrado',
  'editor-tutorial': 'Tutoriais na área de trabalho',
  'editor-grafo': 'Grafo de material',
  'editor-volumes': 'Volumes e correção de cor',
  'editor-volume-local': 'Volume local vinculado à câmera',
  'editor-extensoes': 'Extensões do editor em C#',
  'editor-profiler': 'Tempos da CPU e da GPU',
  'editor-quadro': 'Depurador de quadro',
  'editor-iluminacao': 'Laboratório com 45 luzes locais',
  'editor-normais': 'Mapa de normais',
  'editor-orm': 'Oclusão, rugosidade e metal',
  'editor-pbr': 'Material com mapas de superfície',
  'editor-lod': 'Níveis de detalhe',
  'editor-aditivas': 'Composição de cenas',
  'editor-bosque': 'Bosque no Prisma',
  'editor-conversao': 'Importação de cena em texto',
}
const toolTitles = {
  'authoring-Animation': 'Linha do tempo de animação',
  'authoring-Director': 'Direção e cortes de câmera',
  'authoring-Effects': 'Luzes e partículas',
  'authoring-Joints': 'Juntas entre corpos',
  'authoring-Logic': 'Lógica visual',
  'authoring-Physics': 'Colisores e navegação',
  'authoring-Capsule': 'Cápsula, eixo e detecção contínua',
  'authoring-Rules': 'Regras de jogo',
  'authoring-Sprites': 'Editor de sprites',
  'authoring-States': 'Controlador de animação',
  'authoring-PrefabStage': 'Edição isolada de prefab',
  'monitor-panel-monitor-break': 'Pausa condicional em C#',
  'audio-panel-mixer': 'Mixer de áudio',
  'settings-panel-settings-input': 'Ações de entrada',
  'settings-panel-settings-localization': 'Localização e idiomas',
  'packages-panel-packages': 'Gerenciador de pacotes',
  'playtests-panel-playtests': 'Gravação e repetição de testes',
  'viewport-flight-settings': 'Velocidade e sensibilidade da navegação livre',
  'viewport-terreno': 'Escultura de terreno',
  'viewport-mapa': 'Mapa de blocos',
  'viewport-canvas-orbit-1': 'Interface do jogo',
  'modeling-gpu-editor': 'Modelagem de malhas',
  'splines-gpu-editor': 'Curvas e caminhos',
  'assets-gpu-resource-model': 'Inspeção de um modelo',
  'assets-gpu-resource-audio': 'Inspeção de áudio',
  'glb-gpu-duas-poses': 'Animação esquelética',
  'gltf-gpu-movimento': 'Importação local de glTF',
  'fbx-gpu-Guia-aceno': 'Guia em FBX e troca de clipe',
  'fbx-gpu-Braco-movimento': 'Braço articulado convertido de FBX',
  'scatter-gpu-editor': 'Distribuição de objetos',
  'templates-panel-templates': 'Galeria de componentes C#',
  'atlas-Atlas': 'Atlas de sprites',
}
const esc = (s) =>
  String(s).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;')
const ref = (root, folder, name) =>
  relative(root, join(folder, name)).split(/[\\/]/).map(encodeURIComponent).join('/')
const link = (url, name) => '<a href="' + esc(url) + '">' + esc(name) + '</a>'
const figure = (path, title) =>
  '<figure><a href="' +
  esc(path) +
  '"><img loading="lazy" decoding="async" src="' +
  esc(path) +
  '" alt="' +
  esc(title) +
  '"></a><figcaption>' +
  esc(title) +
  '</figcaption></figure>'
// As duas imagens vêm da mesma execução. O script só troca os arquivos
// locais já verificados por compareStudies, preservando resolução e proporção.
function comparePipelines(root, labs, sky) {
  const pairs = [
    ['orbita', 'orbita-fundo', 'Órbita · limpar a profundidade antes dos anéis'],
    ['orbita', 'orbita-aneis', 'Órbita · desativar a câmera dos anéis'],
    ['orbita', 'orbita-cinza', 'Órbita · aplicar um grafo em tons de cinza'],
    ['orbita', 'orbita-negativo', 'Órbita · inverter as cores em espaço linear'],
    ['orbita', 'orbita-parcial', 'Órbita · aplicar o filtro com força de 40%'],
    ['orbita-parcial', 'orbita-duplo', 'Órbita · acrescentar o segundo passe'],
    ['luz-materiais', 'luz-urp', 'Aplicar o perfil URP'],
    ['luz-materiais', 'luz-hdrp', 'Aplicar o perfil HDRP'],
    ['luz-urp', 'exposicao-urp', 'Diminuir a exposição em URP'],
    ['luz-hdrp', 'exposicao-hdrp', 'Diminuir a exposição em HDRP'],
    ['luz-urp', 'peso-urp', 'Zerar o peso do volume em URP'],
    ['luz-hdrp', 'peso-hdrp', 'Zerar o peso do volume em HDRP'],
    ['luz-materiais', 'bloco', 'Aplicar um bloco de propriedades'],
    ['luz-materiais', 'uv', 'Repetir e deslocar a textura'],
    ['luz-materiais', 'luz-emissao', 'Acender a emissão do material'],
    ['luz-materiais', 'ambiente', 'Alterar a cor da iluminação ambiente'],
    ['luz-materiais', 'malha', 'Desativar o renderizador de uma esfera'],
    ['luz-urp', 'perfil-fxaa', 'Suavizar as bordas com FXAA'],
    ['torque-inicio', 'torque-meio', 'Bancada de torque · interpolação entre dois passos'],
    ['torque-previsao', 'torque-previsto', 'Bancada de torque · extrapolação do giro'],
  ]
  if (sky) pairs.push(
    ['Manha', 'Meio-dia', 'Farol da Enseada · manhã e meio-dia', sky],
    ['Meio-dia', 'Entardecer', 'Farol da Enseada · luz ao entardecer', sky],
    ['Entardecer', 'Noite', 'Farol da Enseada · acender as balizas à noite', sky],
    ['Noite', 'Manha', 'Farol da Enseada · nascer do sol', sky],
  )
  const src = (key, folder = labs) => esc(ref(root, folder, key + '.png'))
  const options = pairs
    .map(
      ([from, to, title, folder]) => `<option data-from="${src(from, folder)}" data-to="${src(to, folder)}">${esc(title)}</option>`,
    )
    .join('')
  return `<article id="comparar">
    <label for="efeito">Laboratório de luz</label>
    <select id="efeito">${options}</select>
    <figure>
      <img src="${src(pairs[0][0])}" alt="Cena inicial">
      <img src="${src(pairs[0][1])}" alt="Cena com o ajuste escolhido">
      <strong>Antes</strong><strong>Depois</strong>
    </figure>
    <label for="divisao">Deslize para comparar as duas imagens</label>
    <input type="range" id="divisao" min="0" max="100" value="50">
    <a href="${src(pairs[0][1])}">Abrir o resultado em tamanho original</a>
  </article>
  <script>
    (() => {
      const box = document.getElementById('comparar'), choice = box.querySelector('select')
      const slider = box.querySelector('input'), [left, right] = box.querySelectorAll('img')
      choice.onchange = () => {
        const item = choice.selectedOptions[0]
        left.src = item.dataset.from
        right.src = box.querySelector('a').href = item.dataset.to
        right.alt = item.textContent
      }
      slider.oninput = () => box.style.setProperty('--cut', slider.value + '%')
      choice.onchange()
      slider.oninput()
    })()
  </script>`
}
const read = (dir, name) => JSON.parse(readFileSync(join(dir, name), 'utf8'))
export function evidence(root, software, toolsDir) {
  const editor = read(root, 'editor.json'),
    warp = software ? read(software, 'editor.json') : null
  for (const run of [editor, warp].filter(Boolean)) {
    assert.equal(run.passed, run.checks.length)
    assert.ok(run.passed >= 100)
  }
  const tools = toolsDir ? read(toolsDir, 'tools.json') : null
  const pictures = [],
    summaries = [],
    expected = new Set(Object.keys(toolTitles))
  const rooms = root + '-Rede'
  const labs = root + '-Laboratorios'
  const profiles = root + '-Pipelines'
  let studies = ''
  const more = []
  if (
    existsSync(join(labs + '-WARP', 'laboratorios.json')) &&
    existsSync(join(rooms, 'Equipe', 'rede.json'))
  ) {
    const { host, squad, a } = compareStudies(root)
    const figures = [
      [rooms, 'editor-farois', 'O projeto e o roteiro de criação'],
      [rooms, 'sala-Host', 'Escolha de endereço, vagas e controles'],
      [rooms, 'sala-ativa', 'Anfitrião e convidado na mesma sala'],
      [rooms, 'rede-inicio', 'Dois pilotos em processos separados'],
      [join(rooms, 'Equipe'), 'rede-inicio', 'Quatro processos do jogo exportado'],
      [join(rooms, 'Equipe'), 'rede-vitoria', 'Os dois faróis acesos'],
      [labs, 'editor-impact', 'Ajustes da cápsula no Inspetor'],
      [labs, 'torque-inicio', 'Mesmo impulso em três rotores de 1, 2 e 4 kg'],
      [labs, 'torque-meio', 'Imagem interpolada entre passos'],
      [labs, 'torque-previsto', 'Posição do giro por extrapolação'],
      [labs, 'torque-freio', 'Rotores após a frenagem'],
      [labs, 'impacto-inicio', 'Discreta, contínua e contínua com restituição'],
      [labs, 'impacto-disparo', 'Passagem, contato e rebote após o lançamento'],
      [labs, 'orbita', 'Planeta, anéis e sondas em três câmeras'],
      [labs, 'orbita-fundo', 'Overlay com limpeza de profundidade'],
      [labs, 'orbita-duplo', 'Dois passes de tela antes da interface'],
      [labs, 'luz-materiais', 'Seis materiais convertidos, sem volume'],
      [labs, 'luz-emissao', 'Emissão HDR e acabamento alterados pelo script C#'],
      [labs, 'luz-urp', 'Perfil importado de URP'],
      [labs, 'luz-hdrp', 'Perfil importado de HDRP'],
    ]
    const links = [
      [rooms, 'rede.json', 'Anfitrião'],
      [rooms, 'Convidado/rede.json', 'Convidado'],
      [rooms, 'Exportado/rede.json', 'Jogo exportado'],
      [rooms, 'Equipe/rede.json', 'Quatro jogadores'],
      [rooms + '-WARP', 'rede.json', 'Sala em WARP'],
      [labs, 'laboratorios.json', 'Laboratórios em GPU'],
      [labs + '-WARP', 'laboratorios.json', 'Laboratórios em WARP'],
    ]
    const sky = existsSync(join(root + '-Skybox', 'Skybox.json')) ? root + '-Skybox' : null
    if (sky) {
      compareSkybox(root)
      links.push([sky, 'Skybox.json', 'Sol na GPU'], [sky + '-WARP', 'Skybox.json', 'Sol em WARP'],
        [sky, 'Exportado/Skybox.json', 'Farol exportado'])
      figures.unshift(
        [sky, 'Modelos', 'Farol da Enseada · rotação da luz direcional e modelos 3D'],
        [sky, 'Tutorial', 'Roteiro para criar um ciclo solar no editor'],
        [sky, 'Ambiente', 'Skybox · diâmetro solar, nuvens e bruma'],
        [sky, 'Compacto', 'Inspetor e ferramentas na janela compacta'],
        [sky, 'Manha', 'Manhã na enseada'],
        [sky, 'Entardecer', 'Luz rasante no fim da tarde'],
        [sky, 'Noite', 'Luz do farol e balizas noturnas'],
      )
    }
    if (existsSync(join(profiles, 'Verificacao.txt')))
      links.push([profiles, 'Verificacao.txt', 'Importação dos pacotes'])
    if (existsSync(join(root + '-API', 'index.html')))
      links.push([root + '-API', 'index.html', 'Medições em C# nos dois editores'])
    for (const [dir, file] of figures) assert.ok(existsSync(join(dir, file + '.png')), file)
    studies =
      '<section id="estudos"><small>ESTUDOS &nbsp; / &nbsp; MULTIPLAYER, FÍSICA E MATERIAIS</small><h2>Faróis do Céu e os laboratórios</h2>' +
      '<p>O editor e o jogo exportado concluíram a partida com ' +
      host.seats +
      ' participantes. Outra partida reuniu ' +
      squad.seats +
      ' processos de Jogar.exe no mesmo computador. Cada convidado reproduziu os oito estados registrados e as cinco imagens em comum. Na vitória, os botões do anfitrião e do convidado têm funções diferentes.</p>' +
      '<p>Com o mesmo impulso, os rotores de 1, 2 e 4 kg atingiram ' + a.grausPorSegundo.join(', ') + ' °/s, respectivamente. As velocidades coincidiram na GPU e no WARP.</p>' +
      '<p>O laboratório de física reproduziu as posições nos dois adaptadores. Órbita de âmbar mostra as camadas da câmera e os passes de tela. Os seis materiais usam a iluminação da Somnium. As imagens mostram a conversão dos perfis, sem comparar pixels com a Unity.</p>' +
      '<nav>' +
      links.map(([dir, file, title]) => link(ref(root, dir, file), title)).join(' ') +
      '</nav>' +
      (sky ? '<p>Em Farol da Enseada, as sete capturas do editor e do jogo exportado coincidem na GPU. As quatro posições do sol, a pausa e o ajuste manual também foram testados em WARP. Selecione uma comparação do Farol e mova o controle para observar o céu e as sombras.</p>' : '') +
      comparePipelines(root, labs, sky) +
      '<div class="gallery">' +
      figures.map(([dir, key, title]) => figure(ref(root, dir, key + '.png'), title)).join('') +
      '</div></section>'
    more.push(
      link(ref(root, rooms, 'Farois.html'), 'Jogar Faróis do Céu no teclado'),
      link(ref(root, rooms, 'Faróis do Céu.somnium'), 'Projeto cooperativo'),
    )
  }
  if (existsSync(join(root, 'editor-acompanhar.png'))) {
    for (const [file, title] of [
      ['editor-acompanhar', 'Shift + F mantém a seleção no centro durante a partida'],
      ['inspetor-corpos-3d', 'Corpos rígidos 3D e travas por eixo'],
      ['inspetor-capsula-3d', 'Dimensões da cápsula no colisor 3D'],
      ['inspetor-massa-automatica-2d', 'Massa calculada pela forma e pela densidade'],
      ['inspetor-massas-diferentes-2d', 'Intervalo de massas em uma seleção múltipla'],
    ]) pictures.push(figure(file + '.png', title))
  }
  if (existsSync(join(root, 'Eventos', 'intercambio.txt'))) {
    for (const [file, title] of [
      ['editor-eventos', 'Eventos persistentes no Inspetor do Windows'],
      ['event-menu', 'Escolha de função na edição Web'],
      ['event-game', 'Vínculos do projeto Windows em execução na Web'],
      ['jogo-exportado', 'Jogo com eventos no Player x64'],
    ]) pictures.push(figure('Eventos/' + file + '.png', title))
    more.push(link('Eventos/intercambio.txt', 'Eventos entre o Windows, a Web e o Player'))
  }
  for (const [key, title] of [
    ['editor-luz-local', 'Luz local 2D com alcance e abertura do cone na vista Cena'],
    ['editor-grade', 'Grade mundial, incrementos e alinhamento por eixo'],
  ]) {
    if (existsSync(join(root, key + '.png'))) pictures.push(figure(key + '.png', title))
  }
  const editorLabels = existsSync(join(root, 'editor-busca-global.png'))
    ? { ...studioLabels, ...labels }
    : labels
  for (const [key, name] of Object.entries(editorLabels)) {
    assert.ok(existsSync(join(root, key + '.png')), 'Captura ausente do editor. ' + key)
    pictures.push(figure(key + '.png', name))
  }
  if (existsSync(join(root, 'editor-reimportar.png')))
    pictures.push(figure('editor-reimportar.png', 'Localizar itens de um lote já importado sem duplicá-los'))
  if (existsSync(join(root, 'editor-observatorio.png'))) {
    for (const [key, title] of [
      ['editor-observatorio', 'Importação de cena do Unity Editor'],
      ['observatorio', 'Observatório no Direct3D 12'],
      ['editor-vagalumes', 'Importação de sprites e física 2D'],
      ['vagalumes', 'Vagalumes no Direct3D 12'],
      ['vagalumes-controle', 'Movimento e coleta com o script 2D convertido'],
      ['vagalumes-final', 'As oito luzes reunidas'],
      ['editor-codigo-convertido', 'Adaptação de um script C#'],
    ]) {
      assert.ok(existsSync(join(root, key + '.png')))
      pictures.push(figure(key + '.png', title))
    }
  }
  if (tools) {
    assert.equal(tools.complete, true)
    for (const task of tools.tests) {
      assert.equal(task.status, 'ok')
      assert.match(task.log, /^[a-z0-9_-]+\.txt$/i)
      assert.ok(existsSync(join(toolsDir, task.log)))
      const links = []
      for (const image of task.images) {
        assert.match(image.file, /^[\p{L}\d _.-]+\.png$/u)
        const bytes = readFileSync(join(toolsDir, image.file))
        assert.equal(createHash('sha256').update(bytes).digest('hex'), image.sha256)
        const path = ref(root, toolsDir, image.file)
        const file = image.file.slice(0, -4)
        if (toolTitles[file]) {
          pictures.push(figure(path, toolTitles[file]))
          expected.delete(file)
        }
        links.push(link(path, file.replace(task.key + '-', '')))
      }
      summaries.push(
        '<details><summary>' +
          esc(task.name) +
          ' <b>OK</b></summary><p>' +
          link(ref(root, toolsDir, task.log), 'Saída completa') +
          ' &nbsp; · &nbsp; ' +
          esc(task.seconds.toLocaleString('pt-BR')) +
          ' s</p><code>' +
          esc(task.command.join(' ')) +
          '</code><nav>' +
          links.join(' ') +
          '</nav></details>',
      )
    }
  }
  if (tools)
    assert.deepEqual([...expected], [], 'Faltam capturas de ferramentas. ' + [...expected].join(', '))
  function checklist(title, dir, data) {
    return (
      '<details><summary>' +
      title +
      ' <b>' +
      data.passed +
      ' verificações</b></summary><p>' +
      link(ref(root, dir, 'editor.json'), 'Dados da execução') +
      '</p><ol>' +
      data.checks.map((x) => '<li>' + esc(x) + '</li>').join('') +
      '</ol></details>'
    )
  }
  const gallery =
    '<section id="ferramentas"><header><h2>Por dentro do editor</h2><span>' +
    pictures.length +
    ' imagens</span></header>' +
    '<p>Escolha uma captura para ver a janela em tamanho real.</p><div class="gallery">' +
    pictures.join('') +
    '</div></section>'
  const results =
    '<section id="provas"><h2>Detalhes da verificação</h2><p>Os testes de autoria rodam numa cópia temporária. Cada execução usa as capturas do próprio adaptador para conferir os quadros.</p>' +
    checklist(editor.adapter?.startsWith('WARP') ? 'Editor com WARP' : 'Editor com GPU', root, editor) +
    (warp ? checklist('Editor com WARP', software, warp) : '') +
    summaries.join('') +
    '</section>'
  const examples = [
    ['Prisma.somnium', 'Projeto Prisma'],
    ['Laboratorio-de-luzes.somnium', 'Laboratório de luzes'],
    ['Pinheiro-LOD.somnium', 'Pinheiro com LOD'],
    ['Bosque-das-Lanternas.somnium', 'Bosque das Lanternas'],
    ['Hangar do Lume.somnium', 'Projeto do Lume'],
    ['Web-Hangar.html', 'Acenar com o Lume'],
    ['Web-Bosque.html', 'Jogar no bosque'],
    ['Web-LOD.html', 'Ver o pinheiro na Web'],
    ['Observatorio.somnium', 'Abrir as duas cenas convertidas'],
    ['Prisma.html', 'Jogar no navegador'],
    ['Prisma-Windows.zip', 'Executável do Prisma em ZIP'],
    ['Web-PBR.html', 'Teste de materiais'],
    ['Web-Graph.html', 'Teste de grafo'],
    ['Web-Camadas.html', 'Teste de camadas'],
  ]
    .filter(([file]) => existsSync(join(root, file)))
    .map(([file, title]) => link(file, title))
  return {
    gallery,
    studies,
    results,
    examples: [...more, ...examples].join(' '),
    passed: editor.passed,
    tools: tools?.tests.length || 0,
    version: read('.', 'package.json').version,
  }
}
