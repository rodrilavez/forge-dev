import { useEffect, useState } from 'react'
import { api } from './api'
import { AutoSetup } from './components/AutoSetup'
import { StepFooter, Stepper, STEPS, stepStatus, type StepId } from './components/Stepper'
import { ErrorAlert, useAction, useLoad } from './components/ui'
import { Analysis } from './views/Analysis'
import { Board } from './views/Board'
import { Chat } from './views/Chat'
import { Connect } from './views/Connect'
import { Context } from './views/Context'
import { Overview } from './views/Overview'
import { Review } from './views/Review'
import { Setup } from './views/Setup'
import { Team } from './views/Team'
import type { ProjectDetail } from './types'

type ToolId = 'chat' | 'team' | 'connect'
type View = StepId | ToolId
type Theme = 'dark' | 'light'

const TOOLS: { id: ToolId; label: string; hint: string }[] = [
  { id: 'chat', label: 'Project chat', hint: 'AI' },
  { id: 'team', label: 'Team', hint: 'reviews' },
  { id: 'connect', label: 'MCP & tokens', hint: 'agents' },
]

const isStep = (v: View): v is StepId => STEPS.some(s => s.id === v)

function initialTheme(): Theme {
  try {
    const saved = localStorage.getItem('forge-theme')
    if (saved === 'light' || saved === 'dark') return saved
  } catch { /* storage unavailable */ }
  return window.matchMedia?.('(prefers-color-scheme: light)').matches ? 'light' : 'dark'
}

export default function App() {
  const projects = useLoad(() => api.projects(), [])
  const [projectId, setProjectId] = useState<number | null>(null)
  const [project, setProject] = useState<ProjectDetail | null>(null)
  const [view, setView] = useState<View>('setup')
  const [adding, setAdding] = useState(false)
  const [autoOpen, setAutoOpen] = useState(false)
  const [theme, setTheme] = useState<Theme>(initialTheme)
  const [menuOpen, setMenuOpen] = useState(false)
  const go = (v: View) => { setView(v); setMenuOpen(false); window.scrollTo({ top: 0 }) }

  useEffect(() => {
    document.documentElement.dataset.theme = theme
    try { localStorage.setItem('forge-theme', theme) } catch { /* storage unavailable */ }
  }, [theme])

  useEffect(() => {
    if (projectId === null && projects.data?.length) setProjectId(projects.data[0].id)
  }, [projects.data, projectId])

  const refreshProject = async () => {
    if (projectId === null) return
    const p = await api.project(projectId)
    setProject(p)
    void projects.reload()
    return p
  }

  // When a project opens, land on the first step that is not done yet.
  useEffect(() => {
    void (async () => {
      const p = await refreshProject()
      if (!p) return
      const status = stepStatus(p)
      setView(STEPS.find(s => !status[s.id].done)?.id ?? 'board')
    })()
  }, [projectId]) // eslint-disable-line react-hooks/exhaustive-deps

  return (
    <div className="shell">
      <aside className={`sidebar ${menuOpen ? 'open' : ''}`}>
        <div className="sidebar-top">
          <div className="brand">
            <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="var(--accent)" strokeWidth="2" strokeLinecap="round" aria-hidden="true">
              <path d="M4 20h16M6 16l6-12 6 12M9 11h6" />
            </svg>
            <div>Forge<small>AI Engineering Hub</small></div>
          </div>
          <button className="btn small menu-btn" aria-expanded={menuOpen} aria-controls="sidebar-body" onClick={() => setMenuOpen(!menuOpen)}>
            {menuOpen ? 'Close' : 'Menu'}
          </button>
        </div>

        <div className="sidebar-body" id="sidebar-body">

        <div>
          <div className="nav-label">Project</div>
          <select aria-label="Project" style={{ width: '100%' }} value={projectId ?? ''}
                  onChange={e => { setProjectId(Number(e.target.value)); setMenuOpen(false) }}>
            {projects.data?.length === 0 && <option value="">No projects yet</option>}
            {projects.data?.map(p => <option key={p.id} value={p.id}>{p.name}</option>)}
          </select>
          <button className="btn small" style={{ marginTop: 8, width: '100%' }} onClick={() => setAdding(!adding)}>
            {adding ? 'Cancel' : '+ Connect a repository'}
          </button>
          {adding && (
            <AddProject onCreated={id => { setAdding(false); setMenuOpen(false); void projects.reload(); setProjectId(id); setView('setup') }} />
          )}
        </div>

        <nav className="nav" aria-label="Tools">
          <div className="nav-label">Tools</div>
          {TOOLS.map(t => (
            <button key={t.id} className={view === t.id ? 'active' : ''} aria-current={view === t.id ? 'page' : undefined}
                    onClick={() => go(t.id)}>
              {t.label}<span className="hint">{t.hint}</span>
            </button>
          ))}
        </nav>

        <div style={{ marginTop: 'auto' }} className="stack">
          {project && (
            <div className="card" style={{ fontSize: 13, lineHeight: 1.6, padding: 14 }}>
              <div>Phase: <strong style={{ color: 'var(--accent-soft)' }}>{project.phase}</strong></div>
              <div>Mode: <strong style={{ color: 'var(--warm)' }}>{project.mode}</strong></div>
              <div className="faint">{project.ticketCount} tickets · {project.llmConfigured ? 'LLM connected' : 'no server LLM'}</div>
            </div>
          )}
          <div className="theme-toggle" role="group" aria-label="Theme">
            <button className={theme === 'light' ? 'active' : ''} aria-pressed={theme === 'light'} onClick={() => setTheme('light')}>Light</button>
            <button className={theme === 'dark' ? 'active' : ''} aria-pressed={theme === 'dark'} onClick={() => setTheme('dark')}>Dark</button>
          </div>
        </div>
        </div>
      </aside>

      <main className="main">
        <ErrorAlert message={projects.error} />
        {projects.data?.length === 0 && (
          <div className="empty">Connect your first repository with “+ Connect a repository” in the sidebar.</div>
        )}

        {project && (
          <>
            <div className="project-bar">
              <div style={{ minWidth: 0 }}>
                <div className="eyebrow">Project</div>
                <div className="p-name">{project.name}</div>
              </div>
              <button className="btn primary" onClick={() => setAutoOpen(true)} title="Run every step up to a planned sprint">
                Automatic setup
              </button>
            </div>
            <Stepper project={project} active={isStep(view) ? view : ('' as StepId)} onSelect={go} />
          </>
        )}

        {project && view === 'setup' && <Setup project={project} onChanged={refreshProject} />}
        {project && view === 'analysis' && <Analysis project={project} onChanged={refreshProject} />}
        {project && view === 'context' && <Context project={project} onChanged={refreshProject} />}
        {project && view === 'overview' && <Overview project={project} onChanged={refreshProject} />}
        {project && view === 'board' && <Board project={project} onChanged={refreshProject} />}
        {project && view === 'review' && <Review project={project} onChanged={refreshProject} />}
        {project && view === 'chat' && <Chat project={project} />}
        {project && view === 'team' && <Team project={project} />}
        {project && view === 'connect' && <Connect project={project} />}

        {project && isStep(view) && <StepFooter active={view} onSelect={go} />}

        {project && autoOpen && (
          <AutoSetup project={project} onClose={() => { setAutoOpen(false); void refreshProject() }}
                     onDone={reachedBuild => { setAutoOpen(false); void refreshProject(); go(reachedBuild ? 'board' : 'overview') }} />
        )}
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
      <label className="field">Local folder path<input value={path} placeholder="/Users/you/dev/my-repo" onChange={e => setPath(e.target.value)} /></label>
      <button className="btn primary small" onClick={create} disabled={action.busy || !name.trim() || !path.trim()}>Register</button>
    </div>
  )
}
