// SPDX-License-Identifier: MIT
// O mapa vive no mesmo processo que os scripts. Só o retrato final de um lote de
// passos atravessa a fronteira da VM, mesmo quando o jogo produz muitos eventos.
type Entry = [string, 'int' | 'float', number] | [string, 'string', string]
const format = (entries: Entry[]) => JSON.stringify({ version: 1, entries })
const encoder = new TextEncoder()
const bytes = (value: string) => encoder.encode(value).length
const emptySize = bytes(format([]))
const limit = 256 * 1024
const validKey = (key: unknown): key is string =>
  typeof key === 'string' && key.length > 0 && key.length <= 128 && !key.includes('\0')

function valid(entry: unknown): entry is Entry {
  if (!Array.isArray(entry) || entry.length !== 3 || !validKey(entry[0])) return false
  const [, kind, value] = entry
  switch (kind) {
    case 'string':
      return typeof value === 'string' && value.length <= 4096
    case 'int':
      return Number.isInteger(value) && value >= -2147483648 && value <= 2147483647
    case 'float':
      return Number.isFinite(value) && Number.isFinite(Math.fround(value))
    default:
      return false
  }
}

export class PlayerPreferences {
  private entries = new Map<string, Entry>()
  private size = emptySize
  private dirty = false
  private edited = false
  private blocked = false

  constructor(raw?: string, report?: (message: string) => void) {
    if (raw === undefined) return
    try {
      if (raw.length > limit || bytes(raw) > limit) throw Error()
      const data = JSON.parse(raw)
      if (data?.version !== 1 || !Array.isArray(data.entries) || data.entries.length > 256) throw Error()
      for (const row of data.entries) {
        if (!valid(row) || this.entries.has(row[0]) || !this.put(row)) throw Error()
      }
    } catch {
      // Nunca substituir um perfil futuro, incompleto ou editado incorretamente.
      this.entries.clear()
      this.size = emptySize
      this.blocked = true
      report?.('PlayerPrefs inválido ou incompatível. O perfil foi preservado. As alterações ficarão na memória.')
    }
    this.edited = this.dirty = false
  }

  private put(entry: Entry) {
    const old = this.entries.get(entry[0])
    if (old && old[1] === entry[1] && old[2] === entry[2]) return true
    if (!old && this.entries.size >= 256) return false
    const delta = bytes(JSON.stringify(entry)) - (old ? bytes(JSON.stringify(old)) : 0)
    const size = this.size + delta + (!old && this.entries.size ? 1 : 0)
    if (size > limit) return false
    this.entries.set(entry[0], entry)
    this.size = size
    this.edited = this.dirty = true
    return true
  }

  call(op: string, key: string, text: string, x: number): string {
    if (op === 'save') {
      // Permite repetir uma gravação após falha de armazenamento do player.
      this.dirty = this.edited
      return ''
    }
    if (op === 'clear') {
      if (this.entries.size) {
        this.entries.clear()
        this.size = emptySize
        this.edited = this.dirty = true
      }
      return ''
    }
    if (!validKey(key)) return op === 'has' || op.startsWith('set') ? '0' : ''
    const existing = this.entries.get(key)
    switch (op) {
      case 'getInt':
        return existing?.[1] === 'int' ? String(existing[2]) : ''
      case 'getFloat':
        return existing?.[1] === 'float' ? String(existing[2]) : ''
      case 'getString':
        return existing?.[1] === 'string' ? '1' + existing[2] : ''
      case 'has':
        return existing ? '1' : '0'
      case 'delete':
        if (existing) {
          this.entries.delete(key)
          this.size -= bytes(JSON.stringify(existing)) + (this.entries.size ? 1 : 0)
          this.edited = this.dirty = true
        }
        return ''
      case 'setInt':
      case 'setFloat':
      case 'setString': {
        const row: Entry =
          op === 'setString' ? [key, 'string', text] : op === 'setFloat' ? [key, 'float', Math.fround(x)] : [key, 'int', x]
        return valid(row) && this.put(row) ? '1' : '0'
      }
      default:
        return ''
    }
  }

  take(): string | undefined {
    if (!this.dirty || this.blocked) return
    this.dirty = false
    return format([...this.entries.values()])
  }
}
