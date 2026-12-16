import { useState } from 'react'
import { api } from '../api'
import { ErrorAlert, PageHead, useAction, useLoad } from '../components/ui'
import { STATUSES, type ProjectDetail, type ReviewFinding, type TicketStatus } from '../types'

const STATUS_COLOR: Record<TicketStatus, string> = {
  Todo: 'var(--border-strong)',
  InProgress: 'var(--warm)',
  InReview: 'var(--accent)',
  Done: 'var(--good)',
}

export function Review({ project, onChanged }: { project: ProjectDetail; onChanged: () => void }) {
  const review = useLoad(() => api.projectReview(project.id), [project.id])
  const [written, setWritten] = useState(false)
  const action = useAction()

  // A fresh analysis is the "after" picture compared against the first one.
  const reanalyze = () => action.run(async () => {
    let job = await api.queueAnalysis(project.id)
    while (job.status === 'Queued' || job.status === 'Running') {
      await new Promise(r => setTimeout(r, 400))
      job = await api.job(job.id)
    }
    if (job.status === 'Failed') throw new Error(job.error ?? 'Analysis failed')
    await review.reload()
    onChanged()
  })

  const write = async () => {
    if (await action.run(() => api.writeProjectReview(project.id))) setWritten(true)
  }

  const r = review.data
  const total = r ? Object.values(r.ticketsByStatus).reduce((a, b) => a + b, 0) : 0

  return (
    <>
      <PageHead eyebrow="Release" title="Project review">
        The last stage: what changed since the first analysis, how the tickets ended, and whether the project is ready to ship.
      </PageHead>

      <div className="row">
        <button className="btn primary" onClick={reanalyze} disabled={action.busy}>{action.busy ? 'Working…' : 'Run final analysis'}</button>
        <button className="btn" onClick={write} disabled={action.busy || !r}>Write docs/review.md</button>
        {written && <span className="badge good">✓ Written to the repository</span>}
      </div>
      <ErrorAlert message={action.error ?? review.error} />

      {r && (
        <>
          <div className="card verdict">
            <div className={`ring ${r.ready ? 'ok' : 'no'}`} aria-hidden="true">{r.checksPassed}/{r.checks.length}</div>
            <div style={{ flex: 1, minWidth: 220 }}>
              <div style={{ fontSize: 20, fontWeight: 700 }}>{r.verdict}</div>
              <div className="faint">
                {r.analysesRun} analyses · phase {r.phase} · mode {r.mode}
                {r.analysesRun < 2 && ' · run a final analysis to compare against the first one'}
              </div>
            </div>
          </div>

          <div className="card">
            <h2>Release checks</h2>
            {r.checks.map(c => (
              <div key={c.name} className="finding">
                <span className={`badge ${c.passed ? 'good' : 'warn'}`}>{c.passed ? '✓ pass' : '✗ pending'}</span>
                <div><div className="title">{c.name}</div><div className="detail">{c.detail}</div></div>
              </div>
            ))}
          </div>

          <div className="compare">
            <FindingList title="Resolved" tone="good" items={r.resolved} empty="Nothing resolved yet." />
            <FindingList title="Still open" tone="warn" items={r.remaining} empty="Nothing left from the first analysis." />
            <FindingList title="New since the start" tone="High" items={r.introduced} empty="No new problems." />
          </div>

          <div className="card stack">
            <h2 style={{ margin: 0 }}>Tickets ({total})</h2>
            {total > 0 && (
              <div className="status-bar" aria-hidden="true">
                {STATUSES.map(s => <span key={s} style={{ width: `${(r.ticketsByStatus[s] / total) * 100}%`, background: STATUS_COLOR[s] }} />)}
              </div>
            )}
            <div className="row" style={{ gap: 14 }}>
              {STATUSES.map(s => (
                <span key={s} className="faint" style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
                  <span style={{ width: 10, height: 10, borderRadius: 3, background: STATUS_COLOR[s] }} aria-hidden="true" />
                  {s}: <strong style={{ color: 'var(--text)' }}>{r.ticketsByStatus[s]}</strong>
                </span>
              ))}
            </div>
            <div>
              {r.tickets.map(t => (
                <div key={t.key} className="finding" style={{ alignItems: 'center' }}>
                  <span className="badge">{t.key}</span>
                  <div style={{ flex: 1, minWidth: 0 }}><div className="title">{t.title}</div>
                    <div className="detail">{t.status}{t.reviewer ? ` · reviewed by ${t.reviewer}` : ''}</div></div>
                </div>
              ))}
            </div>
          </div>

          <span className="faint">LLM tokens used by Forge on this project: {r.totalTokens.toLocaleString()}</span>
        </>
      )}
    </>
  )
}

function FindingList({ title, tone, items, empty }: { title: string; tone: string; items: ReviewFinding[]; empty: string }) {
  return (
    <div className="card">
      <h2 className="row" style={{ justifyContent: 'space-between' }}>{title}<span className={`badge ${tone}`}>{items.length}</span></h2>
      {items.length === 0 && <div className="faint">{empty}</div>}
      {items.map((f, i) => (
        <div key={i} className="finding">
          <span className={`badge ${f.severity}`}>{f.severity}</span>
          <div style={{ minWidth: 0 }}><div className="title">{f.title}</div>{f.filePath && <div className="detail mono" style={{ overflowWrap: 'anywhere' }}>{f.filePath}</div>}</div>
        </div>
      ))}
    </div>
  )
}
