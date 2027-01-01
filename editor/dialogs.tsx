import { useState } from 'react'
import { LanguageTable } from './languages'
import { AxesSettings } from './input-settings'
import { Check, Download, FileBox, FolderOpen, Globe, Monitor } from 'lucide-react'
import { validate, problems } from '../engine/model'
import type { Project, Action } from '../engine/model'
import { deliver, storage, windows } from './storage'
import type { Format } from './storage'
import { Field, Modal, Num, Select, textError } from './ui'
import { syntax } from '../engine/check'
export function SettingsDialog({
  p,
  close,
  apply,
}: {
  p: Project
  close: () => void
  apply: (p: Project) => void
}) {
  const [draft, set] = useState(p)
  const [error, report] = useState('')
  const [tab, change] = useState('Geral')
  const patch = (v: Partial<Project>) => set({ ...draft, ...v })
  const fields = {
    left: 'Esquerda',
    right: 'Direita',
    up: 'Cima ou frente',
    down: 'Baixo ou trás',
    jump: 'Pular',
    use: 'Interagir',
    fire: 'Disparar',
  }
  return (
    <Modal
      title="Configurar projeto"
      wide={tab === 'Idiomas' ? 'translation-dialog' : tab === 'Eixos' ? 'axis-dialog' : ''}
      close={close}
      actions={
        <>
          <button className="btn" onClick={close}>
            Cancelar
          </button>
          <button
            className="btn primary"
            onClick={() => {
              try {
                const clean = validate(draft)
                apply({ ...draft, name: clean.name })
                close()
              } catch (err) {
                report(textError(err))
              }
            }}
          >
            <Check />
            Aplicar
          </button>
        </>
      }
    >
      <div className="row switch-tabs">
        {['Geral', 'Controles', 'Eixos', 'Idiomas'].map((name) => (
          <button key={name} className={tab === name ? 'active' : ''} onClick={() => change(name)}>
            {name}
          </button>
        ))}
      </div>
      <div className="fields form">
        {tab === 'Idiomas' ? (
          <LanguageTable table={draft.translations} change={(translations) => patch({ translations })} />
        ) : tab === 'Eixos' ? (
          <AxesSettings
            draft={draft}
            change={(inputAxes) => {
              report('')
              patch({ inputAxes: inputAxes.length ? inputAxes : undefined })
            }}
          />
        ) : tab === 'Controles' ? (
          <>
            {(Object.keys(fields) as Action[]).map((k) => (
              <Field key={k} label={fields[k]}>
                <input
                  value={draft.input[k]}
                  onChange={(ev) => patch({ input: { ...draft.input, [k]: ev.target.value } })}
                />
              </Field>
            ))}
            <small>
              Use códigos separados por vírgula, como KeyW,ArrowUp. O botão principal do mouse é Mouse0. P
              pausa o jogo.
            </small>
            <b>Ações adicionais</b>
            <div className="axis-actions">
              {draft.inputActions?.map((action, i) => (
                <div key={i}>
                  <input
                    aria-label={'Ação ' + (i + 1)}
                    value={action.name}
                    maxLength={48}
                    onChange={(e) =>
                      patch({
                        inputActions: draft.inputActions!.map((item, k) =>
                          k === i ? { ...item, name: e.target.value } : item,
                        ),
                      })
                    }
                  />
                  <input
                    aria-label={'Botões da ação ' + (i + 1)}
                    value={action.bindings}
                    maxLength={256}
                    placeholder="KeyQ,pad:y"
                    onChange={(e) =>
                      patch({
                        inputActions: draft.inputActions!.map((item, k) =>
                          k === i ? { ...item, bindings: e.target.value } : item,
                        ),
                      })
                    }
                  />
                  <button
                    aria-label={'Excluir ação ' + (i + 1)}
                    onClick={() => patch({ inputActions: draft.inputActions!.filter((_, k) => k !== i) })}
                  >
                    ×
                  </button>
                </div>
              ))}
            </div>
            <button
              className="btn"
              disabled={(draft.inputActions?.length ?? 0) >= 64}
              onClick={() =>
                patch({
                  inputActions: [
                    ...(draft.inputActions ?? []),
                    { name: 'Ação ' + ((draft.inputActions?.length ?? 0) + 1), bindings: '' },
                  ],
                })
              }
            >
              + Nova ação
            </button>
          </>
        ) : (
          <>
            <Field label="Projeto">
              <input
                aria-label="Nome do projeto"
                value={draft.name}
                maxLength={100}
                onChange={(ev) => patch({ name: ev.target.value })}
              />
            </Field>
            <Field label="Autor">
              <input
                value={draft.author}
                maxLength={200}
                onChange={(ev) => patch({ author: ev.target.value })}
              />
            </Field>
            <Field label="Versão">
              <input
                value={draft.version}
                maxLength={50}
                onChange={(ev) => patch({ version: ev.target.value })}
              />
            </Field>
            <Field label="Cena inicial">
              <Select
                value={draft.start}
                options={p.scenes.map((s) => [s.id, s.name])}
                change={(start) => patch({ start })}
              />
            </Field>
            <Field label="Largura">
              <Num
                value={draft.width}
                min={160}
                max={7680}
                step={1}
                change={(n) => patch({ width: Math.round(n) })}
              />
            </Field>
            <Field label="Altura">
              <Num
                value={draft.height}
                min={90}
                max={4320}
                step={1}
                change={(n) => patch({ height: Math.round(n) })}
              />
            </Field>
            <Field label="Sombras">
              <input
                type="checkbox"
                checked={draft.shadows}
                onChange={(ev) => patch({ shadows: ev.target.checked })}
              />
            </Field>
            <Field label="Volume geral">
              <input
                type="range"
                min={0}
                max={1}
                step={0.01}
                value={draft.volume}
                onChange={(ev) => patch({ volume: ev.target.valueAsNumber })}
              />
            </Field>
            <label className="stack">
              Dica ao iniciar
              <textarea
                rows={3}
                maxLength={250}
                value={draft.goal}
                onChange={(ev) => patch({ goal: ev.target.value })}
              />
            </label>
          </>
        )}
        {error && <small className="err">{error}</small>}
      </div>
    </Modal>
  )
}
export function ExportDialog({
  p,
  close,
  log,
}: {
  p: Project
  close: () => void
  log: (text: string, error?: boolean) => void
}) {
  const [format, pick] = useState<Format>(windows ? 'windows' : 'html')
  const [error, report] = useState('')
  const [dest, result] = useState<{ slug: string; path: string }>()
  const [busy, set] = useState(false)
  const items = [
    {
      k: 'windows',
      title: 'Windows x64',
      detail: 'Pasta com Jogar.exe e arquivos locais. Requer WebView2.',
      icon: Monitor,
    },
    {
      k: 'html',
      title: 'Web · HTML offline',
      detail: 'Jogo completo em um único arquivo para o navegador.',
      icon: Globe,
    },
    {
      k: 'copy',
      title: 'Projeto editável',
      detail: 'Arquivo .somnium com cenas, recursos e scripts.',
      icon: FileBox,
    },
  ] as const
  const run = async () => {
    report('')
    set(true)
    try {
      await new Promise<void>((r) => requestAnimationFrame(() => requestAnimationFrame(() => r())))
      if (format !== 'copy') {
        const messages = [...problems(validate(p)), ...syntax(p)]
        if (messages.length) throw Error(messages.join('\n'))
      }
      const d = await deliver(p, format)
      result(d)
      log('Exportado em ' + d.path)
    } catch (e) {
      report(textError(e))
      log(textError(e), true)
    } finally {
      set(false)
    }
  }
  return (
    <Modal
      title="Exportar"
      close={close}
      actions={
        dest ? (
          <>
            <button className="btn" onClick={() => result(undefined)}>
              Outra exportação
            </button>
            <button className="btn primary" onClick={close}>
              Concluir
            </button>
          </>
        ) : (
          <>
            <button className="btn" onClick={close}>
              Cancelar
            </button>
            <button className="btn primary" disabled={busy} onClick={run}>
              <Download />
              {busy ? 'Preparando…' : format === 'copy' ? 'Exportar projeto' : 'Exportar jogo'}
            </button>
          </>
        )
      }
    >
      {dest ? (
        <div className="result">
          <h2>
            <Check /> {windows ? 'Arquivos gravados' : 'Download iniciado'}
          </h2>
          <p className="path">{dest.path}</p>
          {windows && (
            <button
              className="btn"
              onClick={() => storage.show(dest.slug).catch((e) => report(textError(e)))}
            >
              <FolderOpen />
              Abrir pasta
            </button>
          )}
        </div>
      ) : (
        <div className="formats">
          {items
            .filter((item) => windows || item.k !== 'windows')
            .map(({ k, title, detail, icon: Glyph }) => (
              <button key={k} className={format === k ? 'active' : ''} onClick={() => pick(k)}>
                <Glyph />
                <span>
                  <b>{title}</b>
                  <small>{detail}</small>
                </span>
                {k === format && <Check size={17} />}
              </button>
            ))}
          <small>
            {p.name} · {p.width} × {p.height} · {p.scenes.length} cena(s)
          </small>
        </div>
      )}
      {error && <p className="err">{error}</p>}
    </Modal>
  )
}
