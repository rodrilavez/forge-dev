import { api } from '../api'
import { ErrorAlert, PageHead, Stat, useLoad } from '../components/ui'
import type { ProjectDetail } from '../types'

const TOOLS: [string, string][] = [
  ['list_projects', 'Projects with id, phase and mode'],
  ['analyze_repo', 'Run the analysis and wait for the report'],
  ['get_analysis', 'Latest report without re-running'],
  ['query_code_graph', 'Central files, or one file’s neighbors (token saver)'],
  ['generate_context', 'Preview or write CLAUDE.md, spec, architecture, tasks'],
  ['suggest_intake', 'Read the repo and propose intake answers'],
  ['save_intake', 'Save the intake answers the human gives'],
  ['auto_setup', 'Automatic mode up to a planned sprint'],
  ['advance_phase', 'Advance the lifecycle if the gate passes'],
  ['get_next_task', 'Next ticket with mode-aware guidance'],
  ['list_tickets', 'All tickets with status and reviewer'],
  ['update_task_status', 'Move a ticket; InReview assigns a reviewer'],
  ['get_lifecycle_status', 'Phase, gate and pending items'],
  ['run_review', 'Skill checklist + context (host) or LLM findings (server)'],
]

export function Connect({ project }: { project: ProjectDetail }) {
  const usage = useLoad(() => api.usage(project.id), [project.id])
  const skills = useLoad(() => api.skills(), [])
  const endpoint = `${window.location.protocol}//${window.location.hostname}:5080/mcp`
  const cursorConfig = JSON.stringify({ mcpServers: { forge: { url: endpoint } } }, null, 2)

  return (
    <>
      <PageHead eyebrow="MCP" title="Connect Claude or Cursor">
        Forge is also an MCP server. Any MCP client can call the same services the web app uses.
      </PageHead>

      <div className="grid" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(min(320px, 100%), 1fr))', alignItems: 'start' }}>
        <div className="card stack">
          <h2>Endpoint</h2>
          <code className="mono" style={{ color: 'var(--accent-soft)' }}>{endpoint}</code>
          <span className="faint">Cursor: add this to <code>.cursor/mcp.json</code> (or Settings → MCP). Claude Code: <code>claude mcp add --transport http forge {endpoint}</code></span>
          <pre className="file" style={{ borderRadius: 10 }}>{cursorConfig}</pre>
          <h3>Prompts</h3>
          <div className="faint"><code>run_agent_team</code> — runs the next ticket through the agent team (architect → developer → QA → security → code review). <code>load_skill</code> — loads a skill checklist. <code>start_ticket</code> — solo workflow for the next ticket.</div>
          <h3>Agent team</h3>
          <div className="faint">Applying the context files writes 6 subagents to <code>.claude/agents/</code> in your repo (read by Cursor and Claude Code): product-manager, architect, developer, qa-engineer, security-reviewer, code-reviewer. The developer writes code only in Autopilot; in Guided it mentors. Re-apply after changing the mode. Only a human moves a ticket to Done.</div>
          <div className="row" style={{ gap: 6 }}>{skills.data?.map(s => <span key={s.name} className="badge">{s.name}</span>)}</div>
        </div>

        <div className="card">
          <h2>Tools ({TOOLS.length})</h2>
          {TOOLS.map(([name, desc]) => (
            <div key={name} className="finding">
              <div><code className="mono" style={{ color: 'var(--accent-soft)' }}>{name}</code><div className="detail">{desc}</div></div>
            </div>
          ))}
        </div>
      </div>

      <h2 style={{ margin: '8px 0 0', fontSize: 18 }}>LLM token usage</h2>
      <ErrorAlert message={usage.error} />
      {usage.data && !usage.data.llmConfigured && (
        <div className="alert info">
          No server-side LLM configured. Forge still works: analysis is deterministic and reviews run in host mode (Claude/Cursor does the reasoning).
          Set <code>Llm__Provider</code>, <code>Llm__Model</code> and <code>Llm__ApiKey</code> to enable spec drafting and server reviews.
        </div>
      )}
      {usage.data && (
        <div className="grid">
          <Stat value={usage.data.calls} label="LLM calls" />
          <Stat value={usage.data.cacheHits} label="Answered from cache" />
          <Stat value={usage.data.inputTokens.toLocaleString()} label="Input tokens" />
          <Stat value={usage.data.outputTokens.toLocaleString()} label="Output tokens" />
        </div>
      )}
    </>
  )
}
