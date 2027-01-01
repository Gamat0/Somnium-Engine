// SPDX-License-Identifier: MIT
import { readFileSync } from 'node:fs'

export function cursorStudy({ project, entity, part, validate, problems }) {
  const p = project('Cursor em jogo', '2D')
  const scene = p.scenes[0]
  scene.background = '#0c1624'
  const code = readFileSync('art/components/CursorEmJogo.cs', 'utf8')
  p.scripts.push({ id: 'cursor-script', name: 'CursorEmJogo.cs', code })
  const component = (acao) => ({
    id: 'controle-' + acao,
    script: 'cursor-script',
    enabled: true,
    values: { acao },
  })
  scene.entities[0].components = [component(0)]
  const line = (name, text, x, y, width, height, size, color, bg, action) => {
    const obj = entity(name, {
      ui: part('ui', {
        type: action ? 'button' : 'label',
        text,
        x,
        y,
        width,
        height,
        size,
        color,
        background: bg ?? scene.background,
        align: 'center',
        opacity: bg ? 1 : 0,
      }),
    })
    if (action) obj.components = [component(action)]
    scene.entities.push(obj)
  }
  const ink = '#f0f6ff',
    mint = '#5af0cb',
    quiet = '#acc4da',
    surface = '#21364e'
  line('Título', 'Cursor em jogo', 27, 11, 40, 9, 34, ink)
  line('Estado', 'Aguardando o jogo', 72, 11, 37, 7, 20, mint, '#123632')
  line('Modos', 'MOVIMENTO', 27, 23, 40, 5, 15, quiet)
  line('Livre', '1     Livre', 27, 31, 36, 8, 20, ink, surface, 1)
  line('Confine', '2     Confinado', 27, 41, 36, 8, 20, ink, surface, 2)
  line('Trava', '3     Travado no centro', 27, 51, 36, 8, 20, ink, surface, 3)
  line('Aparência', 'PONTEIRO', 72, 23, 37, 5, 15, quiet)
  line('Automático', '4     Mira automática', 72, 31, 36, 8, 20, ink, surface, 4)
  line('Software', '5     Mira por software', 72, 41, 36, 8, 20, ink, surface, 5)
  line('Padrão', '0     Restaurar seta', 72, 51, 36, 8, 20, ink, surface, 6)
  line('Visível', 'V     Mostrar ou ocultar', 27, 67, 36, 10, 20, mint, '#16423f', 7)
  line('Alvo', 'Clique para testar a mira', 72, 67, 36, 10, 20, '#10202b', '#f4c879', 8)
  line(
    'Instruções',
    'Use os botões ou as teclas. Pressione 1 para voltar ao mouse livre.',
    50,
    82,
    92,
    6,
    19,
    ink,
  )
  line(
    'Dica',
    'Esc solta a captura. Se o navegador pedir permissão, clique no fundo do jogo.',
    50,
    89,
    94,
    6,
    17,
    quiet,
  )
  const sample = validate(p)
  const issues = problems(sample)
  if (issues.length) throw Error(issues.join('\n'))
  return sample
}
