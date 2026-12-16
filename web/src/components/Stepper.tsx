import { PHASES, type ProjectDetail } from '../types'

export type StepId = 'setup' | 'analysis' | 'context' | 'overview' | 'board' | 'review'

export const STEPS: { id: StepId; label: string }[] = [
  { id: 'setup', label: 'Intake' },
  { id: 'analysis', label: 'Analysis' },
  { id: 'context', label: 'Context' },
  { id: 'overview', label: 'Gates' },
  { id: 'board', label: 'Sprint' },
  { id: 'review', label: 'Review' },
]

/** Whether each step is complete, derived from the project state the API returns. */
export function stepStatus(project: ProjectDetail): Record<StepId, { done: boolean; sub: string }> {
  const phaseIndex = PHASES.indexOf(project.phase)
  return {
    setup: { done: project.hasIntake, sub: project.hasIntake ? 'Answered' : 'Who & what' },
    analysis: { done: project.hasAnalysis, sub: project.hasAnalysis ? 'Analyzed' : 'Scan the repo' },
    context: { done: project.contextGenerated, sub: project.contextGenerated ? 'Files + agents' : 'Spec & agents' },
    overview: { done: phaseIndex >= PHASES.indexOf('Build'), sub: `Phase: ${project.phase}` },
    board: { done: false, sub: `${project.ticketCount} tickets` },
    review: { done: false, sub: 'Release check' },
  }
}

export function Stepper({ project, active, onSelect }: { project: ProjectDetail; active: StepId; onSelect: (s: StepId) => void }) {
  const status = stepStatus(project)
  const done = STEPS.filter(s => status[s.id].done).length
  return (
    <div>
    <nav className="stepper" aria-label="Workflow steps">
      {STEPS.map((s, i) => (
        <span key={s.id} style={{ display: 'contents' }}>
          {i > 0 && <span className="step-arrow" aria-hidden="true">›</span>}
          <button
            className={`step ${status[s.id].done ? 'done' : ''} ${active === s.id ? 'active' : ''}`}
            aria-current={active === s.id ? 'step' : undefined}
            onClick={() => onSelect(s.id)}
          >
            <span className="dot">{status[s.id].done ? '✓' : i + 1}</span>
            <span>
              <span className="s-label" style={{ display: 'block' }}>{s.label}</span>
              <span className="s-sub">{status[s.id].sub}</span>
            </span>
          </button>
        </span>
      ))}
    </nav>
    <div className="progress" role="progressbar" aria-label="Setup progress" aria-valuemin={0} aria-valuemax={STEPS.length} aria-valuenow={done}>
      <span style={{ width: `${(done / STEPS.length) * 100}%` }} />
    </div>
    </div>
  )
}

export function StepFooter({ active, onSelect }: { active: StepId; onSelect: (s: StepId) => void }) {
  const i = STEPS.findIndex(s => s.id === active)
  const prev = STEPS[i - 1]
  const next = STEPS[i + 1]
  return (
    <div className="step-footer">
      {prev ? <button className="btn" onClick={() => onSelect(prev.id)}>← {prev.label}</button> : <span />}
      {next && <button className="btn primary" onClick={() => onSelect(next.id)}>Next: {next.label} →</button>}
    </div>
  )
}
