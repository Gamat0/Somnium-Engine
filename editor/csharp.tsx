import type { Entity, Project, Scene } from '../engine/model'
import type { Edit } from './history'
import type { Notice } from './ui'
import type { ReactNode } from 'react'

type Target = string | readonly string[]
export interface ScriptOptions {
  p: Project
  s: Scene
  e?: Entity
  edit: (fn: Edit, group?: string) => void
  panel: (tab: 'csharp' | 'console') => void
  log: (s: string, error?: boolean, source?: Diagnostic) => void
  notify: Notice
  help: (n: number) => void
}
export interface Scripts {
  open: (id: string, target?: Diagnostic) => void
  locate: (target: Diagnostic) => void
  create: (targetId?: Target) => void
  attach: (scriptId: string, targetId: Target) => void
  importFiles: (files: File[]) => Promise<void>
  remove: (id: string) => void
  compile: () => Promise<boolean>
  active: string
  compiling: boolean
  editor: ReactNode
  modal: ReactNode
}

import { useEffect, useMemo, useRef, useState } from 'react'
import {
  ArrowRight,
  BookOpen,
  Check,
  CodeXml,
  Download,
  FilePlus2,
  FileUp,
  Play,
  Trash2,
  FolderArchive,
  FolderSync,
} from 'lucide-react'
import { bindings, compileScripts, diagnosticText, lookup, scriptData } from '../engine/managed'
import type { Compilation, ScriptType, Diagnostic } from '../engine/managed'
import { Icon, Modal, Select, textError } from './ui'
import { SourceEditor } from './code-cs'
import { id } from '../engine/model'
import type { CSharpSource } from '../engine/model'
import { exportCSharp, saveScriptWorkspace } from './storage'
import { ScriptMerge } from './script-merge'
import { chapterIndex } from './help'
import { scriptWorkspace, readWorkspace, maxWorkspaceBytes, usesUnityScripts } from '../engine/ide'
import componentTemplate from '../art/components/Girar.cs'
import './csharp.css'

const valid = (name: string) => /^[\p{L}_][\p{L}\p{N}_]{0,79}$/u.test(name)
export const newScript = (name: string) => componentTemplate.replace('class Girar ', 'class ' + name + ' ')

export interface Scripts {
  metadata: (source: string) => ScriptType | undefined
  status: string
}

export function useScripts({ p, s, edit, panel, notify, help, log }: ScriptOptions): Scripts {
  const [selected, select] = useState('')
  const [modal, dialog] = useState<{ target?: Target; erase?: string }>()
  const [name, rename] = useState('')
  const [busy, wait] = useState(false)
  const [result, update] = useState<Compilation | undefined>(() => lookup(p))
  const current = useRef(p)
  current.current = p
  const ticket = useRef(0)
  const timer = useRef<number | undefined>(undefined)
  const notifiedError = useRef(false)
  const analyzed = useRef(lookup(p) ? p.scripts : undefined)
  const input = useRef<HTMLInputElement>(null)
  const zip = useRef<HTMLInputElement>(null)
  const [pending, review] = useState<{ base: CSharpSource[]; patch: CSharpSource[] }>()
  const files = p.scripts
  const file = files.find((x) => x.id === selected) ?? files[0]
  const active = file?.id ?? ''
  const [cursor, moveCursor] = useState<Diagnostic>()
  const report = (e: unknown) => {
    notify(textError(e), true)
    log(textError(e), true)
  }
  const open = (id: string, target?: Diagnostic) => {
    moveCursor(target ? { ...target } : undefined)
    select(id)
    panel('csharp')
  }
  const locate = (target: Diagnostic) => {
    const match = files.find((f) => f.name === target.file)
    if (match) open(match.id, target)
    else notify('O arquivo ' + target.file + ' não está mais no projeto.', true)
  }
  const create = (target?: Target) => {
    let n = 1,
      base = 'Girar'
    while (files.some((f) => f.name.toLowerCase() === base.toLowerCase() + '.cs')) base = 'Girar' + ++n
    rename(base)
    dialog({ target })
  }
  const exists = (n: string) => files.some((f) => f.name.toLocaleLowerCase() === n.toLocaleLowerCase())
  function describe(target?: Target) {
    if (!target) return
    return typeof target === 'string'
      ? s.entities.find((o) => o.id === target)?.name
      : target.length + ' objetos'
  }
  function attachTo(scene: Scene, script: string, ids: Target) {
    const keys = new Set(typeof ids === 'string' ? [ids] : ids)
    const targets = scene.entities.filter((o) => keys.has(o.id))
    if (!targets.length || targets.length !== keys.size) throw Error('Selecione objetos da cena atual.')
    if (targets.some((o) => (o.components?.length ?? 0) >= 64))
      throw Error('Limite de 64 componentes C# por objeto.')
    for (const target of targets) {
      target.components ??= []
      target.components.push({ id: id(), script, enabled: true, values: {} })
    }
  }
  function attach(script: string, target: Target) {
    try {
      edit((sc) => attachTo(sc, script, target))
      const file = files.find((f) => f.id === script)
      log((file?.name ?? 'C#') + ' adicionado a ' + describe(target))
    } catch (e) {
      report(e)
    }
  }
  async function exportWorkspace() {
    try {
      const binary = (name: string) => {
        const raw = atob(scriptData(name))
        const data = new Uint8Array(raw.length)
        for (let i = 0; i < raw.length; i++) data[i] = raw.charCodeAt(i)
        return data
      }
      const bytes = scriptWorkspace(
        p,
        binary('runtime'),
        usesUnityScripts(p) ? binary('compiler') : undefined,
      )
      const path = await saveScriptWorkspace(p, bytes)
      notify('Projeto C# exportado em ' + path)
      log('Projeto C# exportado em ' + path)
    } catch (e) {
      report(e)
    }
  }
  async function loadWorkspace(f?: File) {
    if (!f) return
    try {
      if (f.size > maxWorkspaceBytes) throw Error('O ZIP do projeto C# excede 64 MiB.')
      const patch = readWorkspace(p, new Uint8Array(await f.arrayBuffer()))
      if (current.current.scripts !== files)
        throw Error('Os scripts mudaram durante a leitura. Selecione o arquivo novamente.')
      if (patch.length === 0) {
        notify('Os scripts já estão atualizados')
        return
      }
      review({ base: files, patch })
    } catch (e) {
      report(e)
    }
  }
  function applyPatch(patch: CSharpSource[]) {
    try {
      if (pending?.base !== current.current.scripts)
        throw Error('Os scripts mudaram. Repita a importação para revisar os valores atuais.')
      edit((_, draft) => {
        for (const f of patch) {
          const old = draft.scripts.find((x) => x.id === f.id)
          if (old) old.code = f.code
          else draft.scripts.push(f)
        }
      })
      open(patch[0].id)
      notify(patch.length === 1 ? 'Script atualizado' : patch.length + ' scripts atualizados')
      log('Scripts importados · ' + patch.map((f) => f.name).join(', '))
    } catch (e) {
      report(e)
    } finally {
      review(undefined)
    }
  }
  async function importFiles(input: File[]) {
    try {
      const scripts: CSharpSource[] = []
      for (const f of input) {
        if (!/\.cs$/i.test(f.name) || !valid(f.name.slice(0, -3)) || f.size > 1000000)
          throw Error('Arquivo C# inválido — ' + f.name)
        const code = (await f.text()).replace(/^\uFEFF/, '')
        if (code.length > 250000) throw Error(f.name + ' excede 250 mil caracteres.')
        if (scripts.some((o) => o.name.toLowerCase() === f.name.toLowerCase()))
          throw Error('Arquivos repetidos — ' + f.name)
        const old = files.find((o) => o.name.toLowerCase() === f.name.toLowerCase())
        scripts.push({ name: old?.name ?? f.name.slice(0, -3) + '.cs', id: old?.id ?? id(), code })
      }
      if (!scripts.length) return
      const fresh = scripts.filter((o) => !exists(o.name))
      if (files.length + fresh.length > 512) throw Error('O projeto aceita até 512 arquivos C#.')
      if (current.current.scripts !== files)
        throw Error('Os scripts mudaram durante a importação. Tente novamente.')
      const patch = scripts.filter((s) => files.find((f) => f.id === s.id)?.code !== s.code)
      if (patch.length > fresh.length) {
        review({ base: files, patch })
        return
      }
      if (fresh.length)
        edit((_, p) => {
          p.scripts.push(...fresh)
        })
      open(scripts[0].id)
    } catch (e) {
      report(e)
    }
  }
  const base = name.trim().replace(/\.cs$/i, '')
  const ok = valid(base) && !exists(base + '.cs') && files.length < 512
  function commit() {
    if (!ok) return
    const file = { id: id(), name: base + '.cs', code: newScript(base) }
    try {
      edit((sc, draft) => {
        draft.scripts.push(file)
        if (modal?.target) attachTo(sc, file.id, modal.target)
      })
      dialog(undefined)
      open(file.id)
    } catch (e) {
      report(e)
    }
  }
  const remove = (erase: string) => dialog({ erase })
  function erase() {
    edit((_, draft) => {
      draft.scripts = draft.scripts.filter((f) => f.id !== modal?.erase)
      for (const a of [...draft.scenes, ...draft.prefabs])
        for (const o of a.entities)
          if (o.components) o.components = o.components.filter((c) => c.script !== modal?.erase)
    })
    dialog(undefined)
  }
  const run = async (quiet = false) => {
    window.clearTimeout(timer.current)
    if (!files.length) {
      update(undefined)
      return true
    }
    const job = ++ticket.current
    wait(true)
    try {
      const result = await compileScripts(files)
      if (job !== ticket.current || current.current.scripts !== files) return false
      analyzed.current = files
      update(result)
      const missing = bindings(current.current, result)
      if (result.ok && !missing.length && notifiedError.current) {
        notifiedError.current = false
        notify('Scripts C# compilados com sucesso')
      }
      if (!quiet) {
        for (const d of result.diagnostics) log(diagnosticText(d), d.severity === 'error', d)
        for (const message of missing) log(message, true)
        if (!result.ok || missing.length) {
          notifiedError.current = true
          const first = result.diagnostics.find((d) => d.severity === 'error')
          notify(first ? diagnosticText(first) : missing[0], true)
          const obj = files.find((f) => f.name === first?.file)
          if (obj) open(obj.id, first)
          else panel('console')
        } else
          log('C# compilado · ' + files.length + ' arquivo(s) · ' + result.types.length + ' componente(s)')
      }
      return result.ok && !missing.length
    } catch (e) {
      if (!quiet && job === ticket.current) report(e)
      return false
    } finally {
      if (job === ticket.current) wait(false)
    }
  }
  useEffect(() => {
    if (!files.length) {
      notifiedError.current = false
      update(undefined)
      wait(false)
      return
    }
    const cached = lookup(current.current)
    if (cached) {
      analyzed.current = files
      update(cached)
      wait(false)
      if (cached.ok && notifiedError.current && !bindings(current.current, cached).length) {
        notifiedError.current = false
        notify('Scripts C# compilados com sucesso')
      }
    } else timer.current = window.setTimeout(() => void run(true), 550)
    return () => {
      ticket.current++
      window.clearTimeout(timer.current)
    }
  }, [files])
  const currentAnalysis = analyzed.current === files
  // Atualizar o foco de um painel não deve reescrever a seleção do CodeMirror.
  const diagnostics = useMemo(
    () => (currentAnalysis ? (result?.diagnostics.filter((d) => d.file === file?.name) ?? []) : []),
    [currentAnalysis, result, file?.name],
  )
  const first = diagnostics[0]
  const status = busy
    ? 'Compilando…'
    : !result || !currentAnalysis
      ? 'Aguardando'
      : result.ok
        ? 'Compilado'
        : 'Erro de compilação'
  const compile = () => run(false)
  const editor = (
    <div className="cs-editor">
      <div className="row cs-top">
        <Icon icon={FilePlus2} title="Criar script C#" onClick={() => create()} />
        <Icon icon={FileUp} title="Importar arquivos C#" onClick={() => input.current?.click()} />
        <input
          hidden
          type="file"
          accept=".cs"
          multiple
          ref={input}
          onChange={(ev) => {
            const all = Array.from(ev.target.files ?? [])
            ev.target.value = ''
            void importFiles(all)
          }}
        />
        {file && (
          <>
            <Select
              label="Arquivo C#"
              options={files.map((f) => [f.id, f.name])}
              value={active}
              change={select}
            />
            <Icon
              icon={Download}
              title="Exportar arquivo .cs"
              onClick={() =>
                exportCSharp(file.name, file.code)
                  .then((path) => notify('Script salvo em ' + path))
                  .catch(report)
              }
            />
            <Icon icon={Trash2} title="Excluir arquivo C#" onClick={() => remove(file.id)} />
            <button
              className="btn cs-compile"
              disabled={busy}
              title="Compilar scripts (Ctrl + Enter)"
              onClick={() => void compile()}
            >
              <Play />
              Compilar
            </button>
            <small className={currentAnalysis && result && !result.ok ? 'err' : ''}>{status}</small>
          </>
        )}
        <div className="grow" />
        <div className="row cs-ide">
          <Icon icon={FolderArchive} title="Exportar projeto C#" onClick={() => void exportWorkspace()} />
          <Icon icon={FolderSync} title="Atualizar scripts" onClick={() => zip.current?.click()} />
          <input
            hidden
            type="file"
            aria-label="Projeto C# em ZIP"
            ref={zip}
            accept=".zip"
            onChange={(ev) => {
              const f = ev.target.files?.[0]
              ev.target.value = ''
              void loadWorkspace(f)
            }}
          />
        </div>
        <Icon icon={BookOpen} title="Manual de C#" onClick={() => help(chapterIndex.csharp)} />
      </div>
      {file ? (
        <>
          <SourceEditor
            key={file.id}
            target={cursor?.file === file.name ? cursor : undefined}
            src={file.code}
            compile={() => void compile()}
            diagnostics={diagnostics}
            set={(code) => {
              if (code.length > 250000) {
                notify('O script aceita até 250 mil caracteres.', true)
                return
              }
              edit((_, draft) => {
                draft.scripts.find((f) => f.id === file.id)!.code = code
              }, 'cs.' + file.id)
            }}
          />
          {first && (
            <div className={'cs-diagnostic ' + (first.severity === 'error' ? 'err' : '')}>
              {diagnosticText(first)}
            </div>
          )}
        </>
      ) : (
        <div className="file-empty">
          <button className="btn" onClick={() => create()}>
            <CodeXml />
            Novo script C#
          </button>
        </div>
      )}
    </div>
  )
  const target = describe(modal?.target)
  const close = () => dialog(undefined)
  const windowNode = pending ? (
    <ScriptMerge
      files={pending.base}
      patch={pending.patch}
      apply={applyPatch}
      close={() => review(undefined)}
    />
  ) : modal?.erase ? (
    <Modal
      title="Excluir arquivo C#"
      close={close}
      actions={
        <>
          <button className="btn" onClick={close}>
            Cancelar
          </button>
          <button className="btn danger" onClick={erase}>
            Excluir
          </button>
        </>
      }
    >
      <p>
        Excluir {files.find((f) => f.id === modal.erase)?.name} e remover seus componentes das cenas e dos
        prefabs? Você pode desfazer com Ctrl + Z.
      </p>
    </Modal>
  ) : modal ? (
    <Modal
      title="Novo script C#"
      close={close}
      actions={
        <>
          <button className="btn" onClick={close}>
            Cancelar
          </button>
          <button className="btn primary" disabled={!ok} onClick={commit}>
            <Check />
            {target ? 'Criar e adicionar' : 'Criar script'}
          </button>
        </>
      }
    >
      <label className="stack">
        Nome da classe
        <input
          aria-label="Nome da classe"
          autoFocus
          value={name}
          maxLength={83}
          onFocus={(e) => e.target.select()}
          onKeyDown={(e) => {
            if (e.key === 'Enter') commit()
          }}
          onChange={(e) => rename(e.target.value)}
        />
      </label>
      {ok ? (
        <p className="row">
          <CodeXml size={16} />
          {base}.cs
          {target && (
            <>
              <ArrowRight size={15} />
              {target}
            </>
          )}
        </p>
      ) : (
        <p className="err">
          {exists(base + '.cs')
            ? 'Esse arquivo já existe.'
            : 'Use letras, números e sublinhado. Comece por letra ou sublinhado.'}
        </p>
      )}
      <small>
        O modelo inicial gira o objeto. Edite o código na aba C# e ajuste a velocidade no Inspetor.
      </small>
    </Modal>
  ) : null
  return {
    active,
    open,
    locate,
    create,
    attach,
    compile,
    remove,
    importFiles,
    compiling: busy,
    editor,
    modal: windowNode,
    metadata: (key) => result?.types.find((t) => t.id === key),
    status,
  }
}
