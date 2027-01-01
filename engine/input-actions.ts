// SPDX-License-Identifier: MIT
// A ordem segue os botões padrão da Gamepad API. Os sete códigos históricos
// também circulam no XInput, no controle por toque e nos testes gravados.
export const padButtons = [
  'pad:jump', 'pad:use', 'pad:fire', 'pad:y',
  'pad:lb', 'pad:rb', 'pad:lt', 'pad:rt',
  'pad:back', 'pad:start', 'pad:ls', 'pad:rs',
  'pad:up', 'pad:down', 'pad:left', 'pad:right',
] as const

const reserved = new Set([
  'left', 'right', 'up', 'down', 'jump', 'use', 'interact', 'fire', 'fire1', 'horizontal', 'vertical',
])
const physical = /^(?:Key[A-Z]|Digit[0-9]|Numpad[0-9]|Mouse[0-4]|F(?:[1-9]|1[0-9]|2[0-4])|Arrow(?:Up|Down|Left|Right)|(?:Shift|Control|Alt)(?:Left|Right)|Space|Enter|Escape|Tab|Backspace|Delete|Insert|Home|End|PageUp|PageDown)$/
const reservedCode = new RegExp(physical, 'i')
const gamepad = new Set<string>(padButtons)

export function checkInputActions(actions?: { name: string; bindings: string }[]) {
  if (!actions) return
  const names = new Set<string>()
  for (const action of actions) {
    const { name, bindings } = action
    if (!/^[\p{L}_][\p{L}\p{M}\p{Nd}_ -]*$/u.test(name) || name !== name.trim())
      throw Error('Nome inválido nas ações de entrada.')
    const key = name.normalize('NFC').toLowerCase()
    if (reserved.has(key) || reservedCode.test(name))
      throw Error('Nome reservado nas ações de entrada — ' + name)
    if (names.has(key)) throw Error('Ação de entrada repetida — ' + name)
    names.add(key)
    const seen = new Set<string>()
    if (bindings === '') continue
    for (const part of bindings.split(',')) {
      const code = part.trim()
      if (!physical.test(code) && !gamepad.has(code))
        throw Error('Código de entrada inválido em ' + name + ' — ' + code)
      if (seen.has(code)) throw Error('Código de entrada repetido em ' + name + ' — ' + code)
      seen.add(code)
    }
  }
}
