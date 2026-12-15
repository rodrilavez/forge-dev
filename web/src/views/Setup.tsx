import { useEffect, useState } from 'react'
import { api } from '../api'
import { ErrorAlert, PageHead, useAction } from '../components/ui'
import type { BuildMode, Intake, ProjectDetail } from '../types'

const QUESTIONS: { key: keyof Intake; label: string; hint: string }[] = [
  { key: 'audience', label: 'Who is this for?', hint: 'e.g. students and staff of the university library' },
  { key: 'coreJob', label: 'What is the one job it must do well?', hint: 'e.g. lend and return books' },
  { key: 'outOfScope', label: 'What is out of scope for now?', hint: 'e.g. payments, mobile app' },
  { key: 'targetStack', label: 'Target stack', hint: 'e.g. React + ASP.NET Core + SQL' },
]

const MODES: { mode: BuildMode; who: string; desc: string }[] = [
  { mode: 'Autopilot', who: 'Agents write the code', desc: 'You approve specs and review every diff. Fastest path; you stay the reviewer.' },
  { mode: 'Guided', who: 'You write, AI mentors', desc: 'Each ticket explains the concept first. You implement; agents review and test.' },
  { mode: 'Manual', who: 'You write everything', desc: 'AI only plans the lifecycle and runs the quality gates. For deliberate practice.' },
]

export function Setup({ project, onChanged }: { project: ProjectDetail; onChanged: () => void }) {
  const [intake, setIntake] = useState<Intake>(project.intake)
  const [saved, setSaved] = useState(false)
  const [suggestion, setSuggestion] = useState<{ source: string; note: string } | null>(null)
  const action = useAction()

  useEffect(() => setIntake(project.intake), [project.id, project.intake])

  const save = async () => {
    setSaved(false)
    if (await action.run(() => api.saveIntake(project.id, intake))) { setSaved(true); onChanged() }
  }

  // The AI (or rules, without an LLM) reads the repo and proposes answers; the human reviews and saves.
  const suggest = async () => {
    setSaved(false)
    const r = await action.run(() => api.suggestIntake(project.id))
    if (!r) return
    setIntake({
      audience: r.intake.audience ?? intake.audience,
      coreJob: r.intake.coreJob ?? intake.coreJob,
      outOfScope: r.intake.outOfScope ?? intake.outOfScope,
      targetStack: r.intake.targetStack ?? intake.targetStack,
    })
    setSuggestion({ source: r.source, note: r.note })
  }

  const setMode = async (mode: BuildMode) => {
    if (await action.run(() => api.setMode(project.id, mode))) onChanged()
  }

  return (
    <>
      <PageHead eyebrow="Discovery" title="Intake and build mode">
        The answers become the spec. Nobody writes code before these are clear.
      </PageHead>
      <ErrorAlert message={action.error} />

      <div className="card stack" style={{ maxWidth: 760 }}>
        <div className="row" style={{ justifyContent: 'space-between' }}>
          <h2 style={{ margin: 0 }}>Intake</h2>
          <button className="btn" onClick={suggest} disabled={action.busy}>
            {action.busy ? 'Reading the repository…' : project.llmConfigured ? 'Suggest with AI from the repo' : 'Suggest from the repo'}
          </button>
        </div>
        {suggestion && (
          <div className="alert info" role="status">
            <span className={`badge ${suggestion.source === 'llm' ? 'good' : ''}`} style={{ marginRight: 8 }}>{suggestion.source === 'llm' ? 'AI' : 'Rules'}</span>
            {suggestion.note}
          </div>
        )}
        {QUESTIONS.map(q => (
          <label key={q.key} className="field">
            {q.label}
            <input value={intake[q.key] ?? ''} placeholder={q.hint}
                   onChange={e => { setSaved(false); setIntake({ ...intake, [q.key]: e.target.value }) }} />
          </label>
        ))}
        <div className="row">
          <button className="btn primary" onClick={save} disabled={action.busy}>Save intake</button>
          {saved && <span className="badge good">✓ Saved — gate item “Intake answered” updated</span>}
        </div>
      </div>

      <div className="stack">
        <h2 style={{ margin: 0, fontSize: 18 }}>Build mode</h2>
        <div className="grid" role="radiogroup" aria-label="Build mode">
          {MODES.map(m => (
            <button key={m.mode} role="radio" aria-checked={project.mode === m.mode}
                    className={`mode-card ${project.mode === m.mode ? 'selected' : ''}`}
                    onClick={() => setMode(m.mode)} disabled={action.busy}>
              <strong>{m.mode}</strong>
              <span className="who">{m.who}</span>
              <span className="desc">{m.desc}</span>
            </button>
          ))}
        </div>
      </div>
    </>
  )
}
