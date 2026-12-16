import { useState } from 'react'
import { api } from '../api'
import { ErrorAlert, PageHead, useAction, useLoad } from '../components/ui'
import { SKILLS, type ProjectDetail, type SkillArea } from '../types'

export function Team({ project }: { project: ProjectDetail }) {
  const team = useLoad(() => api.team(project.id), [project.id])
  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  const [skills, setSkills] = useState<SkillArea[]>([])
  const action = useAction()

  const toggleSkill = (s: SkillArea) => setSkills(skills.includes(s) ? skills.filter(x => x !== s) : [...skills, s])

  const add = async () => {
    if (await action.run(() => api.addMember(project.id, name, email, skills))) {
      setName(''); setEmail(''); setSkills([])
      await team.reload()
    }
  }

  const remove = async (id: number) => {
    await action.run(() => api.removeMember(id))
    await team.reload()
  }

  return (
    <>
      <PageHead eyebrow="Team" title="Team and reviewers">
        Skills decide who can review what. A new member is eligible for review assignment immediately.
      </PageHead>
      <ErrorAlert message={action.error ?? team.error} />

      <div className="grid" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(min(300px, 100%), 1fr))', alignItems: 'start' }}>
        <div className="card">
          <h2>Members ({team.data?.length ?? 0})</h2>
          {team.data?.length === 0 && <div className="faint">No members yet.</div>}
          {team.data?.map(m => (
            <div key={m.id} className="finding" style={{ alignItems: 'center' }}>
              <div style={{ flex: 1, minWidth: 0 }}>
                <div className="title">{m.name}</div>
                <div className="detail">{m.email}</div>
                <div className="row" style={{ gap: 6, marginTop: 6 }}>
                  {m.skills.map(s => <span key={s} className="badge">{s}</span>)}
                </div>
              </div>
              <span className={`badge ${m.openReviews > 0 ? 'warn' : ''}`}>{m.openReviews} open review{m.openReviews === 1 ? '' : 's'}</span>
              <button className="btn small" aria-label={`Remove ${m.name}`} onClick={() => remove(m.id)}>Remove</button>
            </div>
          ))}
        </div>

        <div className="card stack">
          <h2>Add a member</h2>
          <label className="field">Name<input value={name} onChange={e => setName(e.target.value)} /></label>
          <label className="field">Email<input type="email" value={email} onChange={e => setEmail(e.target.value)} /></label>
          <fieldset style={{ border: 0, padding: 0, margin: 0 }}>
            <legend style={{ fontWeight: 600, fontSize: 14, marginBottom: 8 }}>Skills</legend>
            <div className="row" style={{ gap: 8 }}>
              {SKILLS.map(s => (
                <label key={s} className="badge" style={{ cursor: 'pointer', padding: '6px 10px', fontSize: 13 }}>
                  <input type="checkbox" checked={skills.includes(s)} onChange={() => toggleSkill(s)}
                         style={{ minHeight: 0, width: 14, height: 14, accentColor: 'var(--accent)' }} />
                  {s}
                </label>
              ))}
            </div>
          </fieldset>
          <div>
            <button className="btn primary" onClick={add} disabled={action.busy || !name.trim() || !email.trim() || skills.length === 0}>
              Add member
            </button>
          </div>
        </div>
      </div>
    </>
  )
}
