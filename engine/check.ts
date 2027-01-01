import type { Project } from './model'
import { Kernel } from './kernel'
export function syntax(p: Project) {
  const logs: string[] = []
  const kernel = new Kernel()
  for (const s of [...p.scenes, ...p.prefabs])
    for (const e of s.entities)
      if (e.script) {
        try {
          kernel.check(e.script.code)
        } catch (err) {
          logs.push(s.name + ' / ' + e.name + ' — ' + String(err))
        }
      }
  kernel.dispose()
  return logs
}
