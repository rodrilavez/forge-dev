import { api } from '../api'
import { ErrorAlert, PageHead, useAction, useLoad } from '../components/ui'
import { PHASES, type ProjectDetail } from '../types'

export function Overview({ project, onChanged }: { project: ProjectDetail; onChanged: () => void }) {
  const lifecycle = useLoad(() => api.lifecycle(project.id), [project.id, project.phase])
  const next = useLoad(() => api.nextTask(project.id), [project.id, project.phase, lifecycle.data])
  const action = useAction()

  const toggle = async (gateId: number, isDone: boolean) => {
    const updated = await action.run(() => api.setGate(project.id, gateId, isDone))
    if (updated) lifecycle.setData(updated)
  }

  const advance = async () => {
    const updated = await action.run(() => api.advance(project.id))
    if (updated) { lifecycle.setData(updated); onChanged() }
  }

  const current = PHASES.indexOf(project.phase)
  const gates = lifecycle.data?.gates.filter(g => g.phase === project.phase) ?? []

  return (
    <>
      <PageHead eyebrow="Lifecycle" title="Gates">
        Each phase advances only when its checklist is done. Repo: <span className="mono">{project.repoPath}</span>
      </PageHead>

      <div className="phases" aria-label="Lifecycle phases">
        {PHASES.map((p, i) => (
          <span key={p} className={`phase ${i < current ? 'past' : i === current ? 'current' : ''}`}
                aria-current={i === current ? 'step' : undefined}>
            {i < current ? '✓ ' : ''}{p}
          </span>
        ))}
      </div>

      <ErrorAlert message={lifecycle.error ?? action.error} />

      <div className="grid">
        <div className="card stack">
          <h2>Gate: {project.phase}</h2>
          <p className="faint" style={{ margin: 0 }}>
            The phase can only advance when every item is done. Automatic items are completed by Forge events.
          </p>
          <div>
            {gates.length === 0 && <div className="faint">Final phase: no gate.</div>}
            {gates.map(g => (
              <label key={g.id} className="gate">
                <input type="checkbox" checked={g.isDone} disabled={g.isAutomatic || action.busy}
                       onChange={e => toggle(g.id, e.target.checked)} />
                <span style={{ flex: 1 }}>{g.description}</span>
                {g.isAutomatic && <span className="badge">automatic</span>}
              </label>
            ))}
          </div>
          <div>
            <button className="btn primary" onClick={advance} disabled={!lifecycle.data?.canAdvance || action.busy}>
              Advance to next phase
            </button>
          </div>
        </div>

        <div className="card stack">
          <h2>What should I do next?</h2>
          <span className="faint">Same answer an AI agent gets from the <code>get_next_task</code> MCP tool.</span>
          {next.data?.ticket && (
            <div className="row">
              <span className="badge">{next.data.ticket.key}</span>
              <strong>{next.data.ticket.title}</strong>
            </div>
          )}
          <pre className="mono" style={{ whiteSpace: 'pre-wrap', margin: 0, color: 'var(--muted)', lineHeight: 1.55 }}>
            {next.data?.guidance ?? 'Loading…'}
          </pre>
          <span className="badge" style={{ alignSelf: 'flex-start' }}>Mode: {project.mode}</span>
        </div>
      </div>
    </>
  )
}
