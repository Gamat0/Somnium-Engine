// SPDX-License-Identifier: MIT
// Só fontes do manual entram no índice do editor. Nada disso acompanha Jogar.exe.
import { readFileSync, mkdirSync, copyFileSync, writeFileSync, readdirSync } from 'node:fs'
import { join } from 'node:path'
const version = JSON.parse(readFileSync('package.json')).version
const root = process.argv[2] ?? 'dist/Windows-' + version
const dir = join(root, 'Manual')
mkdirSync(dir, { recursive: true })
const chapters = [
  [
    'Comece aqui',
    'Windows',
    'Hub-Windows',
    'Modelos-e-estilos',
    'Busca-e-paineis-Windows',
    'Atalhos-Windows',
    'Hierarquia-Windows',
    'Painel-Projeto-Windows',
    'Componentes-Windows',
    'Prisma',
    'Multiplayer-Windows',
    'Navegacao-Windows',
    'Vista-2D-Windows',
    'Grade-Windows',
    'Vista-Jogo-Windows',
    'Configuracoes-Windows',
    'Acoes-de-entrada',
  ],
  [
    'Construção',
    'Recursos-Windows',
    'Importar-da-Unity-Windows',
    'Pipeline-da-Unity-Windows',
    'Pacote-Unity-Windows',
    'FBX-Windows',
    'Terreno-e-Mapas',
    'Sprites-Windows',
    'Luz-2D-Windows',
    'Luz-local-Inspector',
    'Luzes-locais-D3D12',
    'Canvas-Windows',
    'Animacao-e-Prefabs-Windows',
    'Animacao-GLB-Windows',
    'Direcao-de-Cena-Windows',
    'Fisica-e-Navegacao-Windows',
    'Fisica-Avancada-Windows',
    'Oficina-de-luz-Windows',
    'Fisica-no-Editor-Web',
    'Dobradicas',
    'Malhas-de-Colisao-Windows',
    'Editar-Colisores-de-Malha-Windows',
    'Contatos-e-Gravidade',
    'Forcas-Acumuladas',
    'Sincronizacao-Fisica',
    'Regras-Windows',
  ],
  ['Imagem e áudio', 'Renderizacao-Windows', 'Sombras-D3D12', 'Sombras-locais-D3D12', 'Sombras-locais-Web', 'Skybox-Windows', 'Pipelines-Unity-Windows', 'Pilha-de-cameras', 'Passes-de-tela', 'Subgrafos-Unity', 'Efeitos-Windows', 'Mixer-Windows'],
  [
    'Programação',
    'Scripts-Windows',
    'Cursor-CSharp-Windows',
    'Campos-CSharp-Windows',
    'Campos-serializados',
    'API-Unity-Windows',
    'Eventos-no-Inspetor-Windows',
    'Eventos-e-reuso-Windows',
    'Matrizes-Camera',
    'Cores-API',
    'Volumes-CSharp',
    'IDE',
    'CSharp',
    'CSharp-Runtime',
    'Corpos-CSharp-Windows',
    'Dobradicas-CSharp',
    'Animator-CSharp-Windows',
    'Aleatoriedade-Windows',
    'PlayerPrefs-Windows',
    'Consultas',
    'Consultas-de-malha',
    'Distancia-2D',
    'Extensoes-CSharp-Windows',
    'Pacotes-Windows',
  ],
  ['Exemplos', 'Exemplos', 'Jardim-das-mares', 'Mirante-do-sol', 'Boreal', 'Orbita'],
  ['Projeto livre', 'Recursos-e-limites-Windows', 'Atalhos-Web', 'Seguir-selecao-Web', 'Paineis', 'Compilacao', 'Arquitetura'],
]
const names = new Set(chapters.flatMap(([, ...books]) => books))
const other = readdirSync('docs')
  .filter((f) => /^[a-z0-9-]+-Windows\.md$/i.test(f))
  .map((f) => f.slice(0, -3))
  .filter((f) => !names.has(f))
if (other.length) chapters.splice(2, 0, ['Ferramentas', ...other.sort()])
let books = []
for (const [category, ...items] of chapters) {
  for (const name of items) {
    const file = name + '.md'
    const body = readFileSync(join('docs', file), 'utf8').replace(/^\uFEFF/, '')
    if (!body.startsWith('# ')) throw Error('Capítulo sem título em ' + file)
    const title = body.split(/\r?\n/, 1)[0].slice(2).trim()
    copyFileSync(join('docs', file), join(dir, file))
    books.push({ category, title, file })
  }
}
for (const [file, title] of [
  ['LICENSE', 'Licença MIT da Somnium'],
  ['CONTRIBUTING.md', 'Contribuir com a Somnium'],
]) {
  copyFileSync(file, join(dir, file))
  books.push({ category: 'Projeto livre', title, file })
}
writeFileSync(join(dir, 'indice.json'), JSON.stringify({ version, books }, null, 2))
console.log(books.length + ' capítulos offline em ' + dir)
