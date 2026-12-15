import { useState } from 'react'
import { api } from '../api'
import type { AutoSetupResult, ProjectDetail } from '../types'
import { ErrorAlert, useAction } from './ui'

/** Automatic mode: one click from a connected repo to a planned sprint, stopping at human review gates unless approved. */
export function AutoSetup({ project, onDone, onClose }: { project: ProjectDetail; onDone: (reachedBuild: boolean) => void; onClose: () => void }) {
  const [approve, setApprove] = useState(false)
  const [result, setResult] = useState<AutoSetupResult | null>(null)
  const action = useAction()

  const run = async () => {
    const r = await action.run(() => api.autoSetup(project.id, approve))
    if (r) setResult(r)
  }

  return (
    <div className="modal-bg" onClick={onClose}>
      <div className="modal" role="dialog" aria-modal="true" aria-label="Automatic setup" onClick={e => e.stopPropagation()}>
        <div className="row" style={{ justifyContent: 'space-between' }}>
          <h2 style={{ margin: 0 }}>Automatic setup</h2>
          <button className="btn small" onClick={onClose}>Close</button>
        </div>

        {!result && (
          <>
            <p className="muted" style={{ margin: 0, lineHeight: 1.6 }}>
              Forge will run every step for <strong>{project.name}</strong>: analyze the repository,
              {project.hasIntake ? ' keep your intake,' : ` suggest the intake ${project.llmConfigured ? 'with the AI' : 'from the README and manifests'},`} write the context files and the agent team into the repo,
              create the backlog, plan Sprint 1 and advance the lifecycle as far as the gates allow.
            </p>
            <div className="alert info">Forge writes <code>CLAUDE.md</code>, <code>docs/</code> and <code>.claude/agents/</code> into the repository. Commit or create a branch first.</div>
            <label className="gate" style={{ borderTop: 0, alignItems: 'flex-start' }}>
              <input type="checkbox" checked={approve} onChange={e => setApprove(e.target.checked)} style={{ marginTop: 3 }} />
              <span>
                <strong>Approve the review gates for me</strong>
                <span className="faint" style={{ display: 'block' }}>
                  Ticks “Spec reviewed”, “Architecture reviewed” and “API contract defined” so the project reaches Build.
                  Leave it off to stop at the first review and read the generated spec yourself.
                </span>
              </span>
            </label>
            <ErrorAlert message={action.error} />
            <div><button className="btn primary" onClick={run} disabled={action.busy}>{action.busy ? 'Running all steps…' : 'Run automatic setup'}</button></div>
          </>
        )}

        {result && (
          <>
            <div>
              {result.steps.map(s => (
                <div key={s.name} className="finding">
                  <span className={`badge ${s.status === 'done' ? 'good' : s.status === 'waiting' ? 'warn' : ''}`}>
                    {s.status === 'done' ? '✓ done' : s.status === 'waiting' ? 'needs you' : 'skipped'}
                  </span>
                  <div><div className="title">{s.name}</div><div className="detail">{s.detail}</div></div>
                </div>
              ))}
            </div>
            <div><button className="btn primary" onClick={() => onDone(result.phase === 'Build')}>
              {result.phase === 'Build' ? 'Open the sprint board' : 'Review the pending gate'}
            </button></div>
          </>
        )}
      </div>
    </div>
  )
}
