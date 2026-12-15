import { useEffect, useState } from 'react'
import { api } from './api'
import { ErrorAlert, useAction, useLoad } from './components/ui'
import { Analysis } from './views/Analysis'
import { Board } from './views/Board'
import { Connect } from './views/Connect'
import { Context } from './views/Context'
import { Overview } from './views/Overview'
import { Setup } from './views/Setup'
import { Team } from './views/Team'
import type { ProjectDetail } from './types'

type View = 'overview' | 'analysis' | 'setup' | 'context' | 'board' | 'team' | 'connect'

const VIEWS: { id: View; label: string; hint: string }[] = [
  { id: 'overview', label: 'Lifecycle', hint: 'gates' },
  { id: 'setup', label: 'Intake & mode', hint: 'Discovery' },
  { id: 'analysis', label: 'Analysis', hint: 'Discovery' },
  { id: 'context', label: 'Context files', hint: 'Spec' },
  { id: 'board', label: 'Sprint board', hint: 'Build' },
  { id: 'team', label: 'Team', hint: 'reviews' },
  { id: 'connect', label: 'MCP & tokens', hint: 'agents' },
]

export default function App() {
  const projects = useLoad(() => api.projects(), [])
  const [projectId, setProjectId] = useState<number | null>(null)
  const [project, setProject] = useState<ProjectDetail | null>(null)
  const [view, setView] = useState<View>('overview')
  const [adding, setAdding] = useState(false)

  useEffect(() => {
    if (projectId === null && projects.data?.length) setProjectId(projects.data[0].id)
  }, [projects.data, projectId])

  const refreshProject = async () => {
    if (projectId === null) return
    setProject(await api.project(projectId))
    void projects.reload()
  }

  useEffect(() => { void refreshProject() }, [projectId]) // eslint-disable-line react-hooks/exhaustive-deps

  return (
    <div className="shell">
      <aside className="sidebar">
        <div className="brand">
          <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="#7C9CFF" strokeWidth="2" strokeLinecap="round" aria-hidden="true">
            <path d="M4 20h16M6 16l6-12 6 12M9 11h6" />
          </svg>
          <div>Forge<small>AI Engineering Hub</small></div>
        </div>

        <div>
          <div className="nav-label">Project</div>
          <select aria-label="Project" style={{ width: '100%' }} value={projectId ?? ''}
                  onChange={e => { setProjectId(Number(e.target.value)); setView('overview') }}>
            {projects.data?.map(p => <option key={p.id} value={p.id}>{p.name}</option>)}
          </select>
          <button className="btn small" style={{ marginTop: 8, width: '100%' }} onClick={() => setAdding(!adding)}>
            {adding ? 'Cancel' : '+ Connect a repository'}
          </button>
          {adding && (
            <AddProject onCreated={id => { setAdding(false); void projects.reload(); setProjectId(id); setView('setup') }} />
          )}
        </div>

        <nav className="nav" aria-label="Workflow">
          <div className="nav-label">Workflow</div>
          {VIEWS.map(v => (
            <button key={v.id} className={view === v.id ? 'active' : ''} aria-current={view === v.id ? 'page' : undefined}
                    onClick={() => setView(v.id)}>
              {v.label}<span className="hint">{v.hint}</span>
            </button>
          ))}
        </nav>

        {project && (
          <div className="card" style={{ marginTop: 'auto', fontSize: 13, lineHeight: 1.6 }}>
            <div>Phase: <strong style={{ color: 'var(--accent-soft)' }}>{project.phase}</strong></div>
            <div>Mode: <strong style={{ color: 'var(--warm)' }}>{project.mode}</strong></div>
            <div className="faint">{project.ticketCount} tickets</div>
          </div>
        )}
      </aside>

      <main className="main">
        <ErrorAlert message={projects.error} />
        {!project && !projects.error && <div className="empty">Loading…</div>}
        {project && view === 'overview' && <Overview project={project} onChanged={refreshProject} />}
        {project && view === 'setup' && <Setup project={project} onChanged={refreshProject} />}
        {project && view === 'analysis' && <Analysis project={project} onChanged={refreshProject} />}
        {project && view === 'context' && <Context project={project} onChanged={refreshProject} />}
        {project && view === 'board' && <Board project={project} onChanged={refreshProject} />}
        {project && view === 'team' && <Team project={project} />}
        {project && view === 'connect' && <Connect project={project} />}
      </main>
    </div>
  )
}

function AddProject({ onCreated }: { onCreated: (id: number) => void }) {
  const [name, setName] = useState('')
  const [path, setPath] = useState('')
  const action = useAction()

  const create = async () => {
    const p = await action.run(() => api.createProject(name, path))
    if (p) onCreated(p.id)
  }

  return (
    <div className="stack" style={{ marginTop: 10 }}>
      <ErrorAlert message={action.error} />
      <label className="field">Name<input value={name} onChange={e => setName(e.target.value)} /></label>
      <label className="field">Local folder path<input value={path} placeholder="/path/to/repo" onChange={e => setPath(e.target.value)} /></label>
      <button className="btn primary small" onClick={create} disabled={action.busy || !name.trim() || !path.trim()}>Register</button>
    </div>
  )
}
