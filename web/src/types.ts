// Shapes returned by the Forge API (see docs/openapi.yaml).

export type Phase = 'Discovery' | 'Spec' | 'Design' | 'Build' | 'Test' | 'Deploy' | 'Operate'
export type BuildMode = 'Autopilot' | 'Guided' | 'Manual'
export type TicketStatus = 'Todo' | 'InProgress' | 'InReview' | 'Done'
export type SkillArea = 'Backend' | 'Frontend' | 'QA' | 'Security' | 'Design'
export type JobStatus = 'Queued' | 'Running' | 'Done' | 'Failed'

export const PHASES: Phase[] = ['Discovery', 'Spec', 'Design', 'Build', 'Test', 'Deploy', 'Operate']
export const SKILLS: SkillArea[] = ['Backend', 'Frontend', 'QA', 'Security', 'Design']
export const STATUSES: TicketStatus[] = ['Todo', 'InProgress', 'InReview', 'Done']

export interface ProjectSummary {
  id: number
  name: string
  repoPath: string
  phase: Phase
  mode: BuildMode
}

export interface Intake {
  audience: string | null
  coreJob: string | null
  outOfScope: string | null
  targetStack: string | null
}

export interface ProjectDetail extends ProjectSummary {
  intake: Intake
  hasAnalysis: boolean
  ticketCount: number
  hasIntake: boolean
  contextGenerated: boolean
  sprintCount: number
  llmConfigured: boolean
}

export interface IntakeSuggestion {
  intake: Intake
  source: 'llm' | 'rules'
  note: string
}

export interface AutoSetupResult {
  steps: { name: string; status: 'done' | 'skipped' | 'waiting'; detail: string }[]
  phase: Phase
  pending: string[]
}

export interface ChatMessage {
  id: number
  role: 'user' | 'assistant'
  content: string
  createdAt: string
}

export interface ChatReply {
  configured: boolean
  user: ChatMessage | null
  assistant: ChatMessage | null
  notice: string | null
}

export interface AnalysisJob {
  id: string
  projectId: number
  status: JobStatus
  error: string | null
}

export interface Finding {
  area: 'Structure' | 'Quality' | 'Security' | 'Docs'
  severity: 'Low' | 'Medium' | 'High'
  title: string
  detail: string
  filePath: string | null
}

export interface AnalysisReport {
  createdAt: string
  fileCount: number
  folderCount: number
  languages: Record<string, number>
  hasTests: boolean
  hasReadme: boolean
  hasCi: boolean
  hasGitignore: boolean
  findings: Finding[]
}

export interface CodeNode {
  path: string
  language: string
  fanIn: number
  fanOut: number
}

export interface CodeGraphView {
  focus: string | null
  nodes: CodeNode[]
  imports: string[]
  importedBy: string[]
  totalFiles: number
  totalEdges: number
}

export interface ContextResult {
  applied: boolean
  usedLlm: boolean
  files: { path: string; content: string }[]
  ticketsCreated: number
}

export interface GateItem {
  id: number
  phase: Phase
  code: string
  description: string
  isAutomatic: boolean
  isDone: boolean
}

export interface Lifecycle {
  phase: Phase
  canAdvance: boolean
  pending: string[]
  gates: GateItem[]
}

export interface Ticket {
  id: number
  key: string
  title: string
  description: string
  phase: Phase
  status: TicketStatus
  requiredSkill: SkillArea
  authorId: number | null
  authorName: string | null
  reviewerId: number | null
  reviewerName: string | null
  sprintId: number | null
}

export interface NextTask {
  ticket: Ticket | null
  mode: BuildMode
  phase: Phase
  guidance: string
}

export interface ReviewResult {
  mode: string
  skill: string
  checklist: string
  context: string
  findings: string | null
}

export interface TeamMember {
  id: number
  name: string
  email: string
  skills: SkillArea[]
  openReviews: number
}

export interface Sprint {
  id: number
  name: string
  goal: string
  startDate: string
  endDate: string
}

export interface Board {
  sprintId: number | null
  columns: { status: TicketStatus; tickets: Ticket[] }[]
}

export interface Usage {
  calls: number
  cacheHits: number
  inputTokens: number
  outputTokens: number
  byFeature: { feature: string; calls: number; tokens: number }[]
  llmConfigured: boolean
}

export interface ReviewFinding {
  severity: 'Low' | 'Medium' | 'High'
  title: string
  filePath: string | null
}

export interface ProjectReview {
  projectName: string
  phase: Phase
  mode: BuildMode
  generatedAt: string
  analysesRun: number
  firstAnalysisAt: string | null
  latestAnalysisAt: string | null
  resolved: ReviewFinding[]
  remaining: ReviewFinding[]
  introduced: ReviewFinding[]
  ticketsByStatus: Record<TicketStatus, number>
  tickets: { key: string; title: string; status: TicketStatus; reviewer: string | null }[]
  checks: { name: string; passed: boolean; detail: string }[]
  totalTokens: number
  checksPassed: number
  ready: boolean
  verdict: string
}
