import type {
  AnalysisJob, AnalysisReport, AutoSetupResult, ChatMessage, ChatReply, IntakeSuggestion, Board, BuildMode, CodeGraphView, ContextResult, Intake, Lifecycle, NextTask,
  ProjectDetail, ProjectReview, ProjectSummary, ReviewResult, SkillArea, Sprint, TeamMember, Ticket, TicketStatus, Usage, Phase,
} from './types'

/** Error with the ProblemDetails "detail" from the API, so the UI can show the real reason. */
export class ApiError extends Error {
  status: number
  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

async function request<T>(method: string, url: string, body?: unknown): Promise<T> {
  const response = await fetch(`/api${url}`, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  if (!response.ok) {
    let message = `${response.status} ${response.statusText}`
    try {
      const problem = await response.json()
      message = problem.detail ?? problem.title ?? message
    } catch { /* body was not JSON */ }
    throw new ApiError(response.status, message)
  }
  return response.status === 204 ? (undefined as T) : ((await response.json()) as T)
}

const get = <T>(url: string) => request<T>('GET', url)
const post = <T>(url: string, body?: unknown) => request<T>('POST', url, body ?? {})
const put = <T>(url: string, body: unknown) => request<T>('PUT', url, body)
const patch = <T>(url: string, body: unknown) => request<T>('PATCH', url, body)

export const api = {
  projects: () => get<ProjectSummary[]>('/projects'),
  project: (id: number) => get<ProjectDetail>(`/projects/${id}`),
  createProject: (name: string, repoPath: string) => post<ProjectDetail>('/projects', { name, repoPath }),
  saveIntake: (id: number, intake: Intake) => put<ProjectDetail>(`/projects/${id}/intake`, intake),
  setMode: (id: number, mode: BuildMode) => put<ProjectDetail>(`/projects/${id}/mode`, { mode }),
  suggestIntake: (id: number) => post<IntakeSuggestion>(`/projects/${id}/intake/suggest`),
  autoSetup: (id: number, approveReviews: boolean) => post<AutoSetupResult>(`/projects/${id}/auto-setup?approveReviews=${approveReviews}`),
  chatHistory: (id: number) => get<ChatMessage[]>(`/projects/${id}/chat`),
  chatSend: (id: number, message: string) => post<ChatReply>(`/projects/${id}/chat`, { message }),
  chatClear: (id: number) => request<void>('DELETE', `/projects/${id}/chat`),

  queueAnalysis: (id: number) => post<AnalysisJob>(`/projects/${id}/analysis`),
  job: (jobId: string) => get<AnalysisJob>(`/analysis-jobs/${jobId}`),
  analysis: (id: number) => get<AnalysisReport>(`/projects/${id}/analysis`),
  graph: (id: number, path?: string) =>
    get<CodeGraphView>(`/projects/${id}/code-graph${path ? `?path=${encodeURIComponent(path)}` : '?top=12'}`),

  previewContext: (id: number) => post<ContextResult>(`/projects/${id}/context/preview`),
  applyContext: (id: number) => post<ContextResult>(`/projects/${id}/context/apply`),

  lifecycle: (id: number) => get<Lifecycle>(`/projects/${id}/lifecycle`),
  advance: (id: number) => post<Lifecycle>(`/projects/${id}/lifecycle/advance`),
  setGate: (id: number, gateId: number, isDone: boolean) => put<Lifecycle>(`/projects/${id}/gates/${gateId}`, { isDone }),

  tickets: (id: number) => get<Ticket[]>(`/projects/${id}/tickets`),
  createTicket: (id: number, t: { title: string; description: string; phase: Phase; requiredSkill: SkillArea; sprintId: number | null }) =>
    post<Ticket>(`/projects/${id}/tickets`, t),
  nextTask: (id: number) => get<NextTask>(`/projects/${id}/next-task`),
  moveTicket: (ticketId: number, status: TicketStatus) =>
    patch<{ ticket: Ticket; message: string }>(`/tickets/${ticketId}/status`, { status }),
  setSprint: (ticketId: number, sprintId: number | null) => put<Ticket>(`/tickets/${ticketId}/sprint`, { sprintId }),
  review: (ticketId: number, mode: 'host' | 'server') => post<ReviewResult>(`/tickets/${ticketId}/review?mode=${mode}`),

  team: (id: number) => get<TeamMember[]>(`/projects/${id}/team`),
  addMember: (id: number, name: string, email: string, skills: SkillArea[]) =>
    post<TeamMember>(`/projects/${id}/team`, { name, email, skills }),
  removeMember: (memberId: number) => request<void>('DELETE', `/team/${memberId}`),

  sprints: (id: number) => get<Sprint[]>(`/projects/${id}/sprints`),
  createSprint: (id: number, s: { name: string; goal: string; startDate: string; endDate: string }) =>
    post<Sprint>(`/projects/${id}/sprints`, s),
  board: (id: number, sprintId: number | null) =>
    get<Board>(`/projects/${id}/board${sprintId ? `?sprintId=${sprintId}` : ''}`),

  projectReview: (id: number) => get<ProjectReview>(`/projects/${id}/review`),
  writeProjectReview: (id: number) => post<ProjectReview>(`/projects/${id}/review/report`),
  usage: (id: number) => get<Usage>(`/projects/${id}/usage`),
  skills: () => get<{ name: string; title: string; content: string }[]>('/skills'),
}
