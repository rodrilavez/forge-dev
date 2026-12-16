import { useState } from 'react'
import { api } from '../api'
import { ErrorAlert, PageHead, Stat, useAction, useLoad, YesNo } from '../components/ui'
import type { JobStatus, ProjectDetail } from '../types'

export function Analysis({ project, onChanged }: { project: ProjectDetail; onChanged: () => void }) {
  const report = useLoad(() => project.hasAnalysis ? api.analysis(project.id) : Promise.resolve(null), [project.id, project.hasAnalysis])
  const [focus, setFocus] = useState<string | undefined>()
  const graph = useLoad(() => project.hasAnalysis ? api.graph(project.id, focus) : Promise.resolve(null), [project.id, project.hasAnalysis, focus, report.data])
  const [jobStatus, setJobStatus] = useState<JobStatus | null>(null)
  const action = useAction()

  // Queue → poll the job until it finishes (the API never blocks on the analysis).
  const run = () => action.run(async () => {
    let job = await api.queueAnalysis(project.id)
    setJobStatus(job.status)
    while (job.status === 'Queued' || job.status === 'Running') {
      await new Promise(r => setTimeout(r, 400))
      job = await api.job(job.id)
      setJobStatus(job.status)
    }
    if (job.status === 'Failed') throw new Error(job.error ?? 'Analysis failed')
    setFocus(undefined)
    await report.reload()
    onChanged()
  })

  const r = report.data
  const maxFanIn = Math.max(1, ...(graph.data?.nodes.map(n => n.fanIn) ?? [1]))

  return (
    <>
      <PageHead eyebrow="Discovery" title="Repository analysis">
        Deterministic scan: no LLM, no tokens. Findings feed the backlog; the code graph lets agents read a few files instead of the whole repo.
      </PageHead>

      <div className="row">
        <button className="btn primary" onClick={run} disabled={action.busy}>
          {action.busy ? `Analyzing… (${jobStatus ?? 'Queued'})` : r ? 'Run analysis again' : 'Analyze repository'}
        </button>
        {r && <span className="faint">Last run {new Date(r.createdAt + 'Z').toLocaleString()}</span>}
      </div>
      <ErrorAlert message={action.error ?? (project.hasAnalysis ? report.error : null)} />

      {!r && !report.loading && <div className="empty">No analysis yet. Run one to see the state of this repository.</div>}

      {r && (
        <>
          <div className="grid">
            <Stat value={r.fileCount} label="Files" />
            <Stat value={r.findings.filter(f => f.severity === 'High').length} label="High findings" />
            <Stat value={graph.data?.totalEdges ?? '–'} label="Import edges" />
            <div className="card stack">
              <span className="faint">Languages</span>
              <div className="row">
                {Object.entries(r.languages).map(([lang, n]) => <span key={lang} className="badge">{lang} · {n}</span>)}
              </div>
            </div>
          </div>

          <div className="row">
            <YesNo ok={r.hasTests} yes="Tests" no="No tests" />
            <YesNo ok={r.hasReadme} yes="README" no="No README" />
            <YesNo ok={r.hasCi} yes="CI" no="No CI" />
            <YesNo ok={r.hasGitignore} yes=".gitignore" no="No .gitignore" />
          </div>

          <div className="grid" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(min(340px, 100%), 1fr))', alignItems: 'start' }}>
            <div className="card">
              <h2>Findings ({r.findings.length})</h2>
              {r.findings.map((f, i) => (
                <div key={i} className="finding">
                  <span className={`badge ${f.severity}`}>{f.severity}</span>
                  <div style={{ minWidth: 0 }}>
                    <div className="title">{f.title} <span className="faint">· {f.area}</span></div>
                    <div className="detail">{f.detail}</div>
                    {f.filePath && (
                      <button className="btn small" style={{ marginTop: 6 }} onClick={() => setFocus(f.filePath!)}>
                        <span className="mono">{f.filePath}</span>
                      </button>
                    )}
                  </div>
                </div>
              ))}
            </div>

            <div className="card stack">
              <h2>Code graph</h2>
              <span className="faint">
                {focus ? 'Neighbors of the selected file — what query_code_graph returns to an agent.' : 'Most central files (most imported). Click one to see its neighbors.'}
              </span>
              <ErrorAlert message={graph.error} />
              {graph.data && !graph.data.focus && (
                <div className="graph-list">
                  {graph.data.nodes.map(n => (
                    <button key={n.path} className="graph-item" onClick={() => setFocus(n.path)}>
                      <span className="mono" style={{ overflow: 'hidden', textOverflow: 'ellipsis' }}>{n.path}</span>
                      <span style={{ display: 'flex', alignItems: 'center', gap: 8, flexShrink: 0 }}>
                        <span className="bar" style={{ width: Math.max(4, (n.fanIn / maxFanIn) * 60) }} aria-hidden="true" />
                        <span className="faint">in {n.fanIn} · out {n.fanOut}</span>
                      </span>
                    </button>
                  ))}
                </div>
              )}
              {graph.data?.focus && (
                <div className="stack">
                  <div className="graph-item active"><span className="mono">{graph.data.focus}</span></div>
                  <div>
                    <h3>Imported by ({graph.data.importedBy.length})</h3>
                    {graph.data.importedBy.length === 0 && <div className="faint">Nobody imports this file.</div>}
                    {graph.data.importedBy.map(p => <button key={p} className="graph-item" onClick={() => setFocus(p)}><span className="mono">← {p}</span></button>)}
                  </div>
                  <div>
                    <h3>Imports ({graph.data.imports.length})</h3>
                    {graph.data.imports.length === 0 && <div className="faint">No internal imports.</div>}
                    {graph.data.imports.map(p => <button key={p} className="graph-item" onClick={() => setFocus(p)}><span className="mono">→ {p}</span></button>)}
                  </div>
                  <button className="btn small" style={{ alignSelf: 'flex-start' }} onClick={() => setFocus(undefined)}>Back to central files</button>
                  <span className="faint">
                    {graph.data.imports.length + graph.data.importedBy.length + 1} of {graph.data.totalFiles} files sent to the agent.
                  </span>
                </div>
              )}
            </div>
          </div>
        </>
      )}
    </>
  )
}
