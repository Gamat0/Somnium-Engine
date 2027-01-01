import type { Project, Entity } from './model'

// Uma sessão compartilha decodificação e volume mestre. Cada fonte tem seu ganho.
export class Mixer {
  context?: AudioContext
  private master?: GainNode
  private decoded = new Map<string, Promise<AudioBuffer>>()
  private active = new Map<
    AudioScheduledSourceNode,
    { entity: Entity; gain: GainNode; pan: StereoPannerNode }
  >()
  private waiting = new Set<{ id: string; loop: boolean }>()
  constructor(
    private project: Project,
    private error: (s: string) => void,
  ) {
    try {
      this.context = new AudioContext()
      this.master = this.context.createGain()
      this.master.gain.value = project.volume
      this.master.connect(this.context.destination)
    } catch {
      this.error('O áudio não está disponível.')
    }
  }
  resume() {
    this.context?.resume().catch(() => {})
  }
  pause() {
    this.context?.suspend().catch(() => {})
  }
  volume(v: number) {
    if (this.master) this.master.gain.value = v
  }
  update(listener?: Entity, positions?: Map<string, Entity>) {
    for (const { entity: source, gain, pan } of this.active.values()) {
      const sound = source.sound!
      if (!sound.spatial || !listener) continue
      // A VM envia uma foto da fonte. A cena mantém a sua posição atualizada.
      const e = positions?.get(source.id) ?? source
      const dx = e.position[0] - listener.position[0]
      const d = Math.hypot(dx, e.position[1] - listener.position[1], e.position[2] - listener.position[2])
      gain.gain.setTargetAtTime(sound.volume / (1 + d * 0.3), gain.context.currentTime, 0.025)
      pan.pan.value = Math.min(1, Math.max(-1, dx / 8))
    }
  }
  async play(e: Entity) {
    const a = this.context,
      s = e.sound
    if (!a || !s || a.state === 'closed') return
    const request = { id: e.id, loop: s.loop }
    const asset = this.project.assets.find((b) => b.id === s.asset && b.kind === 'audio')
    let node: AudioScheduledSourceNode
    const gain = a.createGain(),
      pan = a.createStereoPanner()
    gain.gain.value = s.volume
    try {
      if (asset) {
        if (!this.decoded.has(asset.id)) {
          const raw = Uint8Array.from(atob(asset.data.split(',')[1]), (c) => c.charCodeAt(0))
          this.decoded.set(asset.id, a.decodeAudioData(raw.buffer))
        }
        this.waiting.add(request)
        const buffer = await this.decoded.get(asset.id)!
        if (!this.waiting.delete(request)) return
        const src = a.createBufferSource()
        src.buffer = buffer
        src.loop = s.loop
        node = src
      } else if (s.tone !== 'none') {
        const osc = a.createOscillator()
        const [start, end, length] = {
          chime: [1150, 1780, 0.33],
          tap: [220, 48, 0.09],
          error: [180, 65, 0.24],
          jump: [280, 770, 0.17],
        }[s.tone]
        const t = a.currentTime
        osc.type = s.tone === 'error' ? 'triangle' : 'sine'
        osc.frequency.setValueAtTime(start, t)
        osc.frequency.exponentialRampToValueAtTime(end, t + length)
        const envelope = a.createGain()
        envelope.gain.setValueAtTime(0.0001, t)
        envelope.gain.exponentialRampToValueAtTime(0.45, t + 0.009)
        envelope.gain.exponentialRampToValueAtTime(0.0001, t + length)
        osc.connect(envelope)
        envelope.connect(gain)
        node = osc
      } else return
      if (this.active.size >= 64) this.active.keys().next().value?.stop()
      if (node instanceof AudioBufferSourceNode) node.connect(gain)
      gain.connect(pan)
      pan.connect(this.master!)
      this.active.set(node, { entity: e, gain, pan })
      node.onended = () => {
        this.active.delete(node)
        node.disconnect()
        gain.disconnect()
        pan.disconnect()
      }
      node.start()
      if (node instanceof OscillatorNode) node.stop(a.currentTime + 0.36)
    } catch {
      this.waiting.delete(request)
      this.error('Não foi possível reproduzir ' + (asset?.name ?? e.name))
    }
  }
  stop(id?: string, loopsOnly = false) {
    // Destruir uma moeda deixa o toque terminar. AudioSource.Stop é explícito.
    for (const req of this.waiting)
      if (!id || (req.id === id && (!loopsOnly || req.loop))) this.waiting.delete(req)
    for (const [node, v] of this.active)
      if (!id || (v.entity.id === id && (!loopsOnly || v.entity.sound?.loop))) {
        try {
          node.stop()
        } catch {}
        this.active.delete(node)
      }
  }
  dispose() {
    this.stop()
    this.decoded.clear()
    this.context?.close().catch(() => {})
  }
}
