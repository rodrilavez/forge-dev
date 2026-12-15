import { useState } from 'react'
import { api } from '../api'
import { ErrorAlert, PageHead, useAction, useLoad } from '../components/ui'
import { PHASES, SKILLS, type Phase, type ProjectDetail, type ReviewResult, type SkillArea, type Ticket, type TicketStatus } from '../types'

const LABEL: Record<TicketStatus, string> = { Todo: 'To do', InProgress: 'In progress', InReview: 'In review', Done: 'Done' }

// Buttons shown on each card: the allowed transitions of the workflow.
const MOVES: Record<TicketStatus, { to: TicketStatus; label: string }[]> = {
  Todo: [{ to: 'InProgress', label: 'Start' }],
  InProgress: [{ to: 'InReview', label: 'Request review' }],
  InReview: [{ to: 'Done', label: 'Approve' }, { to: 'InProgress', label: 'Request changes' }],
  Done: [],
}

export function Board({ project, onChanged }: { project: ProjectDetail; onChanged: () => void }) {
  const sprints = useLoad(() => api.sprints(project.id), [project.id])
  const [sprintId, setSprintId] = useState<number | null>(null)
  const board = useLoad(() => api.board(project.id, sprintId), [project.id, sprintId, project.ticketCount])
  const [message, setMessage] = useState<string | null>(null)
  const [review, setReview] = useState<ReviewResult | null>(null)
  const [showNew, setShowNew] = useState(false)
  const action = useAction()

  const move = async (ticket: Ticket, to: TicketStatus) => {
    const r = await action.run(() => api.moveTicket(ticket.id, to))
    if (r) { setMessage(r.message); await board.reload(); onChanged() }
  }

  const assign = async (ticket: Ticket, value: string) => {
    if (await action.run(() => api.setSprint(ticket.id, value ? Number(value) : null))) await board.reload()
  }

  const runReview = async (ticket: Ticket, mode: 'host' | 'server') => {
    const r = await action.run(() => api.review(ticket.id, mode))
    if (r) setReview(r)
  }

  const allSprints = sprints.data ?? []

  return (
    <>
      <PageHead eyebrow="Build" title="Sprint board">
        Moving a ticket to review assigns the reviewer automatically: required skill, not the author, fewest open reviews.
      </PageHead>

      <div className="row">
        <label className="field" style={{ flexDirection: 'row', alignItems: 'center', gap: 10 }}>
          Sprint
          <select value={sprintId ?? ''} onChange={e => setSprintId(e.target.value ? Number(e.target.value) : null)}>
            <option value="">All tickets</option>
            {allSprints.map(s => <option key={s.id} value={s.id}>{s.name}</option>)}
          </select>
        </label>
        {sprintId && <span className="faint">{allSprints.find(s => s.id === sprintId)?.goal}</span>}
        <span style={{ flex: 1 }} />
        <button className="btn" onClick={() => setShowNew(!showNew)}>{showNew ? 'Close' : '+ New ticket'}</button>
        <NewSprint projectId={project.id} onCreated={id => { void sprints.reload(); setSprintId(id) }} />
      </div>

      {showNew && <NewTicket projectId={project.id} sprintId={sprintId} onCreated={() => { setShowNew(false); void board.reload(); onChanged() }} />}

      {message && <div className="alert info" role="status">{message}</div>}
      <ErrorAlert message={action.error ?? board.error} />

      {board.data && board.data.columns.every(c => c.tickets.length === 0) && (
        <div className="empty">No tickets yet. Generate the context (Spec) to create the backlog from the analysis, or add one.</div>
      )}

      <div className="board">
        {board.data?.columns.map(col => (
          <section key={col.status} className="column" aria-label={LABEL[col.status]}>
            <div className="column-head"><span>{LABEL[col.status]}</span><span>{col.tickets.length}</span></div>
            {col.tickets.map(t => (
              <article key={t.id} className="ticket">
                <div className="row" style={{ justifyContent: 'space-between' }}>
                  <span className="key">{t.key}</span>
                  <span className="badge">{t.requiredSkill}</span>
                </div>
                <div className="t-title">{t.title}</div>
                <div className="meta">
                  {t.phase}{t.reviewerName ? ` · reviewer ${t.reviewerName}` : t.status === 'InReview' ? ' · no reviewer available' : ''}
                </div>
                <select aria-label={`Sprint for ${t.key}`} value={t.sprintId ?? ''} onChange={e => assign(t, e.target.value)}
                        style={{ minHeight: 32, padding: '4px 8px', fontSize: 12 }}>
                  <option value="">Backlog</option>
                  {allSprints.map(s => <option key={s.id} value={s.id}>{s.name}</option>)}
                </select>
                <div className="row" style={{ gap: 6 }}>
                  {MOVES[t.status].map(m => (
                    <button key={m.to} className={`btn small ${m.to === 'Done' ? 'primary' : ''}`} disabled={action.busy} onClick={() => move(t, m.to)}>
                      {m.label}
                    </button>
                  ))}
                  {t.status === 'InReview' && (
                    <button className="btn small" disabled={action.busy} onClick={() => runReview(t, 'host')}>Checklist</button>
                  )}
                </div>
              </article>
            ))}
          </section>
        ))}
      </div>

      {review && (
        <div className="modal-bg" onClick={() => setReview(null)}>
          <div className="modal" role="dialog" aria-modal="true" aria-label="Review" onClick={e => e.stopPropagation()}>
            <div className="row" style={{ justifyContent: 'space-between' }}>
              <h2 style={{ margin: 0 }}>Review · {review.skill}</h2>
              <button className="btn small" onClick={() => setReview(null)}>Close</button>
            </div>
            <span className="faint">
              Host mode: this is what Claude/Cursor receives from <code>run_review</code> to do the review itself, spending no server tokens.
            </span>
            <h3>Context</h3>
            <pre>{review.context}</pre>
            <h3>Checklist</h3>
            <pre>{review.checklist}</pre>
            {review.findings && (<><h3>Findings</h3><pre>{review.findings}</pre></>)}
          </div>
        </div>
      )}
    </>
  )
}

function NewTicket({ projectId, sprintId, onCreated }: { projectId: number; sprintId: number | null; onCreated: () => void }) {
  const [title, setTitle] = useState('')
  const [description, setDescription] = useState('')
  const [phase, setPhase] = useState<Phase>('Build')
  const [skill, setSkill] = useState<SkillArea>('Backend')
  const action = useAction()

  const create = async () => {
    if (await action.run(() => api.createTicket(projectId, { title, description, phase, requiredSkill: skill, sprintId }))) onCreated()
  }

  return (
    <div className="card stack" style={{ maxWidth: 760 }}>
      <h2>New ticket</h2>
      <ErrorAlert message={action.error} />
      <label className="field">Title<input value={title} onChange={e => setTitle(e.target.value)} /></label>
      <label className="field">Description<textarea value={description} onChange={e => setDescription(e.target.value)} /></label>
      <div className="row">
        <label className="field">Phase
          <select value={phase} onChange={e => setPhase(e.target.value as Phase)}>{PHASES.map(p => <option key={p}>{p}</option>)}</select>
        </label>
        <label className="field">Review skill
          <select value={skill} onChange={e => setSkill(e.target.value as SkillArea)}>{SKILLS.map(s => <option key={s}>{s}</option>)}</select>
        </label>
      </div>
      <div><button className="btn primary" onClick={create} disabled={action.busy || !title.trim()}>Create ticket</button></div>
    </div>
  )
}

function NewSprint({ projectId, onCreated }: { projectId: number; onCreated: (id: number) => void }) {
  const action = useAction()
  const create = async () => {
    const start = new Date()
    const end = new Date(start.getTime() + 13 * 86400000)
    const iso = (d: Date) => d.toISOString().slice(0, 10)
    const name = `Sprint ${start.toISOString().slice(5, 10)}`
    const s = await action.run(() => api.createSprint(projectId, { name, goal: '', startDate: iso(start), endDate: iso(end) }))
    if (s) onCreated(s.id)
  }
  return <button className="btn" onClick={create} disabled={action.busy} title={action.error ?? undefined}>+ New 2-week sprint</button>
}
