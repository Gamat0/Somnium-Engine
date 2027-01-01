import { Session } from './session'
import { validate, type Project } from '../engine/model'
import { decompressSync, strFromU8 } from 'fflate'

// Só a edição dos jogos distribuídos na galeria recebe este módulo no build.
declare const SOMNIUM_EXAMPLE_LOOK: ((project: Project) => void) | undefined

try {
  const data = document.getElementById('somnium')!.textContent!.trim()
  const input = JSON.parse(strFromU8(decompressSync(Uint8Array.from(atob(data), (c) => c.charCodeAt(0)))))
  const p = validate(input)
  document.title = p.name
  SOMNIUM_EXAMPLE_LOOK?.(p)
  const transient = location.protocol === 'blob:' && location.hash === '#template' && window !== window.top
  const game = new Session(document.body, p, p.start, { transient }, input.managed)
  window.addEventListener('pagehide', () => game.dispose(), { once: true })
} catch (e) {
  document.body.textContent = 'Erro ao abrir o jogo. ' + String(e)
  console.error(e)
}
