import React, { useState } from 'react'
import { createRoot } from 'react-dom/client'
import type { Project } from '../engine/model'
import { Hub } from './hub'
import { Workspace } from './workspace'
import './base.css'
import './hub.css'
import './studio.css'
import './navigation.css'
import './guide.css'

class Boundary extends React.Component<React.PropsWithChildren, { error?: string }> {
  state: { error?: string } = {}
  static getDerivedStateFromError(error: Error) {
    return { error: error.message }
  }
  render() {
    return this.state.error ? (
      <main style={{ padding: 40 }}>
        <h1>Não foi possível abrir esta tela.</h1>
        <p style={{ marginBlock: 16 }}>{this.state.error}</p>
        <button className="btn" onClick={() => location.reload()}>
          Reabrir o Hub
        </button>
      </main>
    ) : (
      this.props.children
    )
  }
}
function App() {
  const [project, open] = useState<Project>()
  return project ? <Workspace initial={project} back={() => open(undefined)} /> : <Hub open={open} />
}
createRoot(document.getElementById('root')!).render(
  <Boundary>
    <App />
  </Boundary>,
)
