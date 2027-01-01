// SPDX-License-Identifier: MIT
// Executa dentro de um Worker dedicado. O único caminho é Roslyn. Não
// carregamos o assembly do usuário na VM, nem iniciamos uma cena.
self.onmessage = async ({ data: { files, runtime, compiler } }) => {
  try {
    const vm = await globalThis.somniumNet(runtime, compiler, () => {
      throw Error('Execução de jogo desativada.')
    })
    const { scripts } = JSON.parse(vm.PortSources(JSON.stringify(files)))
    const { ok, diagnostics, types } = JSON.parse(vm.Compile(JSON.stringify(scripts)))
    self.postMessage({ scripts, ok, diagnostics, types })
  } catch (e) {
    self.postMessage({ error: String(e).slice(0, 700) })
  }
}
