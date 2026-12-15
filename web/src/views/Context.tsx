import { useState } from 'react'
import { api } from '../api'
import { ErrorAlert, PageHead, useAction } from '../components/ui'
import type { ContextResult, ProjectDetail } from '../types'

export function Context({ project, onChanged }: { project: ProjectDetail; onChanged: () => void }) {
  const [result, setResult] = useState<ContextResult | null>(null)
  const [tab, setTab] = useState(0)
  const action = useAction()

  const preview = async () => {
    const r = await action.run(() => api.previewContext(project.id))
    if (r) { setResult(r); setTab(0) }
  }

  const apply = async () => {
    const r = await action.run(() => api.applyContext(project.id))
    if (r) { setResult(r); onChanged() }
  }

  return (
    <>
      <PageHead eyebrow="Spec" title="Context for AI agents">
        Generates the files every agent reads before touching the repo. Preview writes nothing; Apply writes them into the repository and creates the backlog from the findings.
      </PageHead>

      {!project.hasAnalysis && <div className="alert info">Tip: run the analysis and answer the intake first, so the files describe the real project.</div>}

      <div className="row">
        <button className="btn" onClick={preview} disabled={action.busy}>Preview</button>
        <button className="btn primary" onClick={apply} disabled={action.busy}>Apply to repository</button>
      </div>
      <ErrorAlert message={action.error} />

      {result?.applied && (
        <div className="alert success" role="status">
          Wrote {result.files.length} files into <span className="mono">{project.repoPath}</span>
          {result.ticketsCreated > 0 ? ` and created ${result.ticketsCreated} backlog tickets.` : '. The backlog already existed, so no tickets were added.'}
        </div>
      )}

      {result && (
        <div>
          <div className="row" style={{ marginBottom: 8 }}>
            <span className={`badge ${result.usedLlm ? 'good' : ''}`}>
              {result.usedLlm ? 'Spec drafted by the LLM' : 'Spec from template (no LLM configured)'}
            </span>
          </div>
          <div className="card" style={{ padding: 0 }}>
            <div className="tabs" role="tablist">
              {result.files.map((f, i) => (
                <button key={f.path} role="tab" aria-selected={tab === i} className={tab === i ? 'active' : ''} onClick={() => setTab(i)}>
                  {f.path}
                </button>
              ))}
            </div>
            <pre className="file">{result.files[tab]?.content}</pre>
          </div>
        </div>
      )}
    </>
  )
}
