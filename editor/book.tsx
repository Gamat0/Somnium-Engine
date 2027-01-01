import { createRoot } from 'react-dom/client'
import './base.css'
import './guide.css'
import { Guide } from './help'
import logo from '../art/mark.svg'
import wordmark from '../art/wordmark.svg'
import { Printer } from 'lucide-react'
import { VERSION } from '../engine/model'

function Book() {
  return (
    <main className="book">
      <header>
        <img width="36" height="36" src={logo} alt="" />
        <img width="124" src={wordmark} alt="Somnium" />
        <b>Manual da engine</b>
        <small>v{VERSION}</small>
        <div className="grow" />
        <button className="btn" onClick={() => window.print()}>
          <Printer />
          Imprimir capítulo
        </button>
      </header>
      <Guide standalone />
    </main>
  )
}
createRoot(document.getElementById('root')!).render(<Book />)
