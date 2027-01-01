import { useState } from 'react'
import { Plus, Trash2, Languages } from 'lucide-react'
import { languageName, localeCode } from '../engine/locale'
import type { Table } from '../engine/locale'
import { Icon, Select } from './ui'

export function LanguageTable({ table, change }: { table: Table; change: (v: Table) => void }) {
  const [code, input] = useState('')
  const [key, edit] = useState('')
  const [target, choose] = useState(table.locales[1] ?? table.locales[0])
  const [search, filter] = useState('')
  const [remove, confirm] = useState(false)
  const { locales, rows } = table
  const index = locales.indexOf(target)
  const nextCode = localeCode(code)
  const valid = /^[a-zA-Z0-9_-]{1,80}$/.test(key) && !rows.some((r) => r.key === key)
  const addLanguage = () => {
    if (!nextCode || locales.includes(nextCode) || locales.length >= 32) return
    change({ locales: [...locales, nextCode], rows: rows.map((r) => ({ ...r, values: [...r.values, ''] })) })
    choose(nextCode)
    input('')
    confirm(false)
  }
  const removeLanguage = () => {
    if (index < 0 || locales.length < 2) return
    const remaining = locales.filter((_, i) => i !== index)
    change({
      locales: remaining,
      rows: rows.map((r) => ({ ...r, values: r.values.filter((_, i) => i !== index) })),
    })
    choose(remaining[1] ?? remaining[0])
    confirm(false)
  }
  const addRow = () => {
    if (!valid || rows.length >= 4096) return
    change({ ...table, rows: [{ key, values: locales.map(() => '') }, ...rows] })
    edit('')
    filter('')
  }
  const cell = (r: Table['rows'][number], i: number) => (
    <textarea
      aria-label={r.key + ' · ' + locales[i]}
      placeholder={i === 0 ? 'Texto de origem' : 'Usar texto de origem'}
      rows={2}
      maxLength={2048}
      value={r.values[i]}
      onChange={(ev) =>
        change({
          ...table,
          rows: rows.map((row) =>
            row === r
              ? { ...row, values: r.values.map((text, k) => (k === i ? ev.target.value : text)) }
              : row,
          ),
        })
      }
    />
  )
  const results = rows.filter((r) =>
    [r.key, ...r.values].some((v) => v.toLocaleLowerCase().includes(search.toLocaleLowerCase())),
  )
  return (
    <div className="languages">
      <p>
        Use <b>@chave</b> em rótulos, botões, dicas e mensagens. O primeiro idioma é o padrão. Textos em
        branco nas traduções usam o original.
      </p>
      <div className="row add-lang">
        <Languages size={17} />
        <Select
          label="Idioma em edição"
          value={target}
          options={locales.map((l) => [l, languageName(l) + ' · ' + l])}
          change={(s) => {
            choose(s)
            confirm(false)
          }}
        />
        <Icon
          title="Remover idioma"
          disabled={locales.length === 1}
          icon={Trash2}
          onClick={() => confirm(true)}
        />
        <div className="grow" />
        <input
          placeholder="Ex. en-US"
          aria-label="Código do novo idioma"
          maxLength={64}
          value={code}
          onChange={(e) => input(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter') addLanguage()
          }}
        />
        <button
          className="btn"
          disabled={!nextCode || locales.includes(nextCode) || locales.length >= 32}
          onClick={addLanguage}
        >
          <Plus />
          Idioma
        </button>
      </div>
      {remove && (
        <div className="row confirm-lang">
          Remover a coluna {target} e suas traduções?
          <button className="btn" onClick={() => confirm(false)}>
            Manter
          </button>
          <button className="btn danger" onClick={removeLanguage}>
            Remover
          </button>
        </div>
      )}
      {code && (!nextCode || locales.includes(nextCode)) && (
        <small className="err">Use outro código de idioma válido.</small>
      )}
      <div className="row add-key">
        <input
          type="search"
          aria-label="Filtrar textos"
          placeholder="Filtrar textos"
          value={search}
          onChange={(e) => filter(e.target.value)}
        />
        <div className="grow" />
        <input
          placeholder="Ex. placar"
          aria-label="Nova chave de texto"
          maxLength={80}
          value={key}
          onChange={(e) => edit(e.target.value.replace(/^@/, ''))}
          onKeyDown={(e) => {
            if (e.key === 'Enter') addRow()
          }}
        />
        <button className="btn" disabled={!valid || rows.length >= 4096} onClick={addRow}>
          <Plus />
          Chave
        </button>
      </div>
      {key && !valid && (
        <small className="err">
          Crie uma chave única usando letras sem acento, números, hífen ou sublinhado.
        </small>
      )}
      <div className={'lang-grid' + (index ? ' translated' : '')}>
        <b>Chave</b>
        <b>{locales[0]} · padrão</b>
        {index > 0 && <b>{target}</b>}
        <span />
      </div>
      <div className="lang-scroll">
        {results.map((r) => (
          <div key={r.key} className={'lang-grid' + (index ? ' translated' : '')}>
            <code>@{r.key}</code>
            {cell(r, 0)}
            {index > 0 && cell(r, index)}
            <Icon
              icon={Trash2}
              title={'Excluir @' + r.key}
              onClick={() => change({ ...table, rows: rows.filter((row) => row !== r) })}
            />
          </div>
        ))}
        {!results.length && (
          <p>{search ? 'Nenhum resultado.' : 'Adicione uma chave e escreva o texto de origem.'}</p>
        )}
      </div>
      <small>Durante a partida, pressione P. O seletor aparece quando há pelo menos dois idiomas.</small>
    </div>
  )
}
