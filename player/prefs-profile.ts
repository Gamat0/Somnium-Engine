// SPDX-License-Identifier: MIT
import type { Output } from '../engine/world'

// Uma única entrada por perfil, projeto e modo. O código do jogo só vê as
// chaves internas do mapa, nunca a chave do localStorage ou outros perfis.
export function openPlayerPrefs(
  id: string,
  preview: boolean,
  log: Output['log'],
  storage: () => Pick<Storage, 'getItem' | 'setItem'> = () => localStorage,
): Pick<Output, 'playerPrefs' | 'savePlayerPrefs'> {
  const key = 'somnium.prefs.' + (preview ? 'preview.' : 'release.') + id
  let previous: string | null
  try {
    previous = storage().getItem(key)
  } catch {
    log('PlayerPrefs sem acesso ao armazenamento local. Os valores ficarão na memória.', true)
    return {}
  }
  let warned = false
  return {
    playerPrefs: previous ?? undefined,
    savePlayerPrefs(data) {
      if (data === previous) return
      try {
        const profile = storage()
        if (profile.getItem(key) !== previous) {
          if (!warned) log('PlayerPrefs mudou em outra janela. O perfil gravado foi preservado.', true)
          warned = true
          return
        }
        profile.setItem(key, data)
        previous = data
        warned = false
      } catch {
        if (!warned) log('Não foi possível gravar PlayerPrefs neste navegador. Os valores continuam na memória.', true)
        warned = true
      }
    },
  }
}
