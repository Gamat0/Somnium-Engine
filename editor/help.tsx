import { useEffect, useMemo, useRef, useState } from 'react'
import { marked } from 'marked'
import { ArrowLeft, ArrowRight, Search, X } from 'lucide-react'
import { Modal } from './ui'
import start from '../docs/Primeiros-passos.md'
import editor from '../docs/Editor.md'
import lua from '../docs/Lua.md'
import csharp from '../docs/CSharp.md'
import workspace from '../docs/Area-de-trabalho.md'
import engine from '../docs/Arquitetura.md'
import docks from '../docs/Paineis.md'
import builds from '../docs/Compilacao.md'
import examples from '../docs/Exemplos.md'
import models from '../docs/Modelos-e-estilos.md'
import tides from '../docs/Jardim-das-mares.md'
import lookout from '../docs/Mirante-do-sol.md'
import boreal from '../docs/Boreal.md'
import orbit from '../docs/Orbita.md'
import ide from '../docs/IDE.md'
import extensions from '../docs/Extensoes.md'
import identity from '../docs/Identidade.md'

import prefabs from '../docs/Prefabs.md'
import queries from '../docs/Consultas.md'
import animation from '../docs/Animacao.md'
import sprites from '../docs/Sprites.md'
import materials from '../docs/Materiais.md'

// O slug mantém os links existentes válidos quando a ordem de leitura muda.
const chapters = [
  ['inicio', 'Primeiros passos', start, 'Primeiros-passos'],
  ['espaco', 'Área de trabalho', workspace, 'Area-de-trabalho'],
  ['editor', 'Editor e componentes', editor, 'Editor'],
  ['csharp', 'Scripts em C#', csharp, 'CSharp'],
  ['ide', 'Usar uma IDE', ide, 'IDE'],
  ['consultas', 'Consultas físicas', queries, 'Consultas'],
  ['prefabs', 'Prefabs', prefabs, 'Prefabs'],
  ['animacao', 'Animação', animation, 'Animacao'],
  ['sprites', 'Folhas de sprites', sprites, 'Sprites'],
  ['materiais', 'Materiais', materials, 'Materiais'],
  ['modelos', 'Modelos e estilos', models, 'Modelos-e-estilos'],
  ['exemplos', 'Exemplos jogáveis', examples, 'Exemplos'],
  ['jardim', 'Jardim das Marés', tides, 'Jardim-das-mares'],
  ['mirante', 'Mirante do Sol', lookout, 'Mirante-do-sol'],
  ['orbita', 'Órbita Zero', orbit, 'Orbita'],
  ['boreal', 'Estação Boreal', boreal, 'Boreal'],
  ['arquitetura', 'Por dentro da engine', engine, 'Arquitetura'],
  ['paineis', 'Modificar o editor', docks, 'Paineis'],
  ['compilar', 'Compilar e modificar', builds, 'Compilacao'],
  ['extensoes', 'Criar uma extensão', extensions, 'Extensoes'],
  ['visual', 'Identidade visual', identity, 'Identidade'],
  ['lua', 'Scripts em Lua', lua, 'Lua'],
  ['licencas', 'Licenças', SOMNIUM_LICENSES, 'Licencas'],
  ...SOMNIUM_GUIDES,
] as const
type Chapter = (typeof chapters)[number][0]
export const chapterIndex = Object.fromEntries(chapters.map(([slug], i) => [slug, i])) as Record<
  Chapter,
  number
>
const sections = (s: string) => s.split(/\r?\n(?=## )/)
function internalLinks(html: string) {
  return html.replace(/href="(?:\.\/)?([\w-]+)\.md(?:#([^"]+))?"/g, (match, name, fragment) => {
    const target = chapters.find(([, , , path]) => path === name)
    if (!target) return match
    let part = 0
    if (fragment) {
      const id = decodeURIComponent(fragment)
      part = sections(target[2]).findIndex((text) =>
        text
          .split(/\r?\n/)
          .some(
            (line) =>
              /^#{2,} /.test(line) && line.replace(/^#+ /, '').toLowerCase().replaceAll(' ', '-') === id,
          ),
      )
    }
    return 'href="#' + target[0] + (part > 0 ? '/' + part : '') + '"'
  })
}
const normalize = (s: string) =>
  s
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
const pages = chapters.map(([slug, title, s], chapter) => {
  // Os avisos são texto integral. Um cabeçalho Markdown de terceiros faz parte da licença.
  const legal = slug === 'licencas'
  const parts = (legal ? [s] : sections(s)).map((text, n) => {
    const label = legal ? 'Licenças e créditos' : text.split('\n')[0].replace(/^#+ /, '')
    const html = legal
      ? '<h1>' + label + '</h1><pre>' + text.replaceAll('&', '&amp;').replaceAll('<', '&lt;') + '</pre>'
      : internalLinks(marked.parse(text, { async: false }))
    return { chapter, n, title: label, html, search: normalize(title + ' ' + text) }
  })
  return {
    slug,
    title,
    parts,
    html: parts.map((p) => '<section data-part="' + p.n + '">' + p.html + '</section>').join(''),
  }
})
const words = (s: string) => normalize(s).trim().split(/\s+/).filter(Boolean)
function destination() {
  const [slug, part] = location.hash.slice(1).split('/')
  const page = Math.max(
    0,
    pages.findIndex((p) => p.slug === slug),
  )
  const n = pages[page].parts[Number(part)]?.n ?? 0
  return { page, n }
}
export function Guide({ chapter = 0, standalone = false }: { chapter?: number; standalone?: boolean }) {
  const [active, open] = useState(() => (standalone ? destination() : { page: chapter, n: 0 }))
  const [query, setQuery] = useState('')
  const page = pages[active.page] ?? pages[0]
  const article = useRef<HTMLElement>(null)
  const input = useRef<HTMLInputElement>(null)
  const results = useMemo(() => {
    const tokens = words(query)
    return tokens.length
      ? pages.flatMap((p) => p.parts).filter((p) => tokens.every((t) => p.search.includes(t)))
      : null
  }, [query])
  function go(p: number, n = 0) {
    if (standalone) location.hash = pages[p].slug + (n ? '/' + n : '')
    setQuery('')
    open({ page: p, n })
  }
  useEffect(() => {
    function change() {
      if (standalone) open(destination())
    }
    function key(e: KeyboardEvent) {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault()
        input.current?.select()
      }
    }
    window.addEventListener('hashchange', change)
    window.addEventListener('keydown', key)
    return () => {
      window.removeEventListener('hashchange', change)
      window.removeEventListener('keydown', key)
    }
  }, [standalone])
  useEffect(() => {
    const el = article.current!
    if (standalone) document.title = page.title + ' · Manual da Somnium'
    el.scrollTop = 0
    if (active.n) el.querySelector('[data-part="' + active.n + '"]')?.scrollIntoView({ block: 'start' })
    // Os trechos vêm exclusivamente dos capítulos distribuídos com a engine.
    const added: HTMLElement[] = []
    for (const code of el.querySelectorAll('pre>code')) {
      const button = document.createElement('button')
      button.className = 'copy-code'
      button.innerText = 'Copiar'
      button.onclick = async () => {
        try {
          await navigator.clipboard.writeText(code.textContent ?? '')
          button.innerText = 'Copiado'
        } catch {
          const range = document.createRange()
          range.selectNodeContents(code)
          const sel = window.getSelection()
          sel?.removeAllRanges()
          sel?.addRange(range)
          button.innerText = 'Use Ctrl + C'
        }
        setTimeout(() => (button.innerText = 'Copiar'), 2500)
      }
      code.parentNode?.prepend(button)
      added.push(button)
    }
    return () => added.forEach((b) => b.remove())
  }, [active, page, standalone])
  return (
    <div className="guide">
      <nav aria-label="Capítulos">
        <div className="search">
          <Search size={15} />
          <input
            type="search"
            aria-label="Buscar no manual"
            ref={input}
            value={query}
            placeholder="Buscar no manual"
            onChange={(e) => setQuery(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && results?.length) go(results[0].chapter, results[0].n)
              if (e.key === 'Escape' && query) {
                e.preventDefault()
                e.stopPropagation()
                setQuery('')
              }
            }}
          />
          {query ? (
            <button aria-label="Limpar busca do manual" onClick={() => setQuery('')}>
              <X size={14} />
            </button>
          ) : (
            <kbd>Ctrl K</kbd>
          )}
        </div>
        {results ? (
          <>
            <h3>{results.length === 1 ? '1 resultado' : results.length + ' resultados'}</h3>
            {!results.length && <p>Nenhuma seção encontrada. Tente uma palavra mais curta.</p>}
            {results.map((p) => (
              <button className="guide-match" key={p.chapter + '-' + p.n} onClick={() => go(p.chapter, p.n)}>
                <small>{pages[p.chapter].title}</small>
                {p.title}
              </button>
            ))}
          </>
        ) : (
          <>
            <h3>Capítulos</h3>
            {pages.map((p, i) => (
              <button
                key={p.slug}
                className={active.page === i ? 'chosen' : ''}
                aria-current={active.page === i ? 'page' : undefined}
                onClick={() => go(i)}
              >
                <span aria-hidden="true">{String(i + 1).padStart(2, '0')}</span>
                {p.title}
              </button>
            ))}
            {page.parts.length > 1 && (
              <>
                <h3>Neste capítulo</h3>
                {page.parts.slice(1).map((part) => (
                  <button key={part.n} className="sub-link" onClick={() => go(active.page, part.n)}>
                    {part.title}
                  </button>
                ))}
              </>
            )}
          </>
        )}
      </nav>
      <article
        ref={article}
        tabIndex={0}
        aria-label={page.title}
        onClick={(e) => {
          const link = (e.target as Element).closest('a')
          if (!link) return
          const href = link.getAttribute('href') ?? ''
          const [hash, section] = href.split('/')
          const dest = pages.findIndex((p) => '#' + p.slug === hash)
          if (dest >= 0) {
            e.preventDefault()
            go(dest, pages[dest].parts[Number(section)]?.n ?? 0)
          }
        }}
      >
        <div className="paper">
          <div className="chapter-number">
            Capítulo {String(active.page + 1).padStart(2, '0')}
            {page.slug.startsWith('guia-') &&
              (page.slug.endsWith('-web')
                ? ' · Guia da Web'
                : ['guia-luz-2d-windows', 'guia-campos-serializados'].includes(page.slug)
                  ? ' · Windows e Web'
                  : ' · Guia do Windows')}
          </div>
          <div key={page.slug} dangerouslySetInnerHTML={{ __html: page.html }} />
          <footer>
            {active.page > 0 && (
              <button className="link" onClick={() => go(active.page - 1)}>
                <ArrowLeft size={16} />
                {pages[active.page - 1].title}
              </button>
            )}
            <div className="grow" />
            {active.page + 1 < pages.length && (
              <button className="link" onClick={() => go(active.page + 1)}>
                {pages[active.page + 1].title}
                <ArrowRight size={16} />
              </button>
            )}
          </footer>
        </div>
      </article>
    </div>
  )
}
export function Help({ close, chapter = 0 }: { close: () => void; chapter?: number }) {
  return (
    <Modal title="Manual da Somnium" wide="manual" close={close}>
      <Guide chapter={chapter} />
    </Modal>
  )
}
