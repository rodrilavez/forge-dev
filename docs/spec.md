# Forge — Product specification

Status: approved for MVP · Owner: Rodrigo Lara · Last update: 2026-12-15

## 1. Problem
Developers and students who start using AI coding assistants usually "vibe code": they prompt, accept whatever comes back, and end up with code they cannot explain. Old or unfinished projects are worse: there is no spec, no tests, no clear structure, so an AI agent has no context and burns tokens re-reading the whole repo.

Big tech teams avoid this with a professional lifecycle: written specs, design reviews, small tickets, code review by the right person, and quality gates. Individuals and small teams have no tool that sets that up for them.

## 2. Users
| Persona | Need |
|---|---|
| **Student / career changer** | Wants to finish an old project the professional way and learn while doing it. |
| **Developer on a small team** | Wants AI help without losing control: specs, reviews, gates. |
| **Team lead** | Wants reviews assigned to the right person automatically and a sprint view. |

## 3. Goals for the MVP
1. Turn any local repository into an "AI-ready" project in minutes: analysis + generated context files.
2. Guide work through a lifecycle where phases only advance when their gate passes.
3. Assign reviews automatically by skill and workload.
4. Make all of it usable from Claude or Cursor through MCP, spending as few tokens as possible.

## 4. User stories and acceptance criteria

### US-1 Register a project
As a developer, I register a repository by its local folder path.
- Given a path that exists, when I register it, then a project is created in phase **Discovery**, mode **Guided**, with the default gate checklist.
- Given a path that does not exist, then I get a validation error and nothing is created.

### US-2 Analyze a repository
As a developer, I run an analysis to know the state of my repo.
- When I request an analysis, then a job is queued and I get its id immediately (the request does not block).
- When the job finishes, the report contains: file and folder counts, files per language, whether tests, README, CI config and `.gitignore` exist, and findings with area, severity, title and detail.
- Given a file with a hard-coded password, API key, connection-string password, AWS access key or private key, then a **High** severity Security finding names that file.
- When the analysis completes, the gate item "Repository analyzed" is marked done.

### US-3 Code graph
As a developer (or an AI agent), I query how files depend on each other without reading them all.
- The analysis builds a graph: one node per source file, one edge per resolved import (C#, TypeScript/JavaScript, Python, Java).
- Each node has fan-in (files that import it) and fan-out (files it imports).
- Querying without a file returns the most central files; querying with a file returns only its direct neighbors.

### US-4 Intake
As a developer, I answer four questions: who it is for, the one core job, what is out of scope, target stack.
- When I save the answers, then the gate item "Intake answered" is marked done.

### US-5 Build mode
As a developer, I choose **Autopilot** (agents write code, I review), **Guided** (I write code, AI explains first and reviews) or **Manual** (I write everything, AI only runs gates).
- The next-task response changes its instructions according to the mode.

### US-6 Generate context
As a developer, I generate `CLAUDE.md`, `docs/spec.md`, `docs/architecture.md` and `docs/tasks.md` for my repo.
- Preview returns the content of the four files and writes nothing.
- Apply writes the files into the repo, creates backlog tickets from the analysis findings (if the project has none) and marks "Context files generated" done.
- If an LLM is configured, the spec draft is written by the LLM; if not, or if the call fails, a template is used. The user never gets an error because the LLM is down.

### US-7 Lifecycle and gates
Phases: Discovery → Spec → Design → Build → Test → Deploy → Operate.
- Each phase has a checklist of gate items. Some are completed automatically by events, the rest manually.
- Advancing is allowed only when every gate item of the current phase is done; otherwise the response lists the pending items.

### US-8 Tickets
- A ticket has a key (T-1, T-2…), title, description, phase, status, required review skill, author and reviewer.
- Allowed status flow: Todo → InProgress → InReview → Done, and InReview → InProgress (changes requested). Any other transition is rejected.

### US-9 Team and automatic reviewer assignment
As a team lead, I add members with their skills (Backend, Frontend, QA, Security, Design).
- When a ticket moves to InReview, the reviewer is the member who has the required skill, is not the author, and has the fewest open reviews; ties go alphabetically by name.
- If nobody qualifies, the ticket still moves and the response says no reviewer was found.
- A member added later is immediately eligible.

### US-10 Sprints
- I create sprints with name, goal, start and end dates, and assign tickets to a sprint.
- The board shows the sprint's tickets grouped by status, with reviewer names.

### US-11 Reviews with skills
- Skills are markdown checklists stored in `skills/` (security, qa, design, backend, architecture).
- A review in **host** mode returns the checklist plus ticket context so Claude/Cursor performs the review.
- A review in **server** mode sends them to the configured LLM and returns its findings.

### US-12 Token usage
- Every LLM call is logged with feature, model, input and output tokens, duration and whether it came from cache.
- An identical prompt (same SHA-256 of model + prompt) is answered from the cache without calling the API.
- The UI shows totals per project.

### US-13 MCP access
From Claude or Cursor connected to `http://localhost:5080/mcp`, a user can: list projects, analyze, read the analysis, query the code graph, preview/apply context, get the next task, change a ticket's status, check the lifecycle, run a review, and load any skill as a prompt.

### US-14 Agent team
As a developer, I want a team of AI agents with clear roles that follows the lifecycle.
- Applying the context writes six subagent files to `.claude/agents/` (product-manager, architect, developer, qa-engineer, security-reviewer, code-reviewer), readable by Cursor and Claude Code.
- In Autopilot the developer agent may edit files; in Guided and Manual it cannot (it mentors or only answers questions). Reviewer agents never edit code.
- The `run_agent_team` MCP prompt runs one ticket: plan → implement/guide → test → security review → InReview. Agents never move a ticket to Done.

### US-15 Guided flow and theme
- The web app shows the workflow as steps (Intake, Analysis, Context, Gates, Sprint) with the active step's screen below and Back/Next buttons; a project opens on its first unfinished step.
- The user can switch between light and dark themes; the choice is remembered in the browser.

### US-16 AI-assisted intake
- "Suggest from the repo" reads the README, manifests, languages, central files and findings and fills the intake form for review; nothing is saved until the user saves.
- With an LLM configured the suggestion comes from the model (JSON answer); if it is missing or unusable, rules are used and the source is shown.

### US-17 Automatic setup
- One action runs analysis, intake (suggested if empty), context + agent team + backlog, Sprint 1 with the Build tickets, and advances phases while gates pass.
- Manual review gates are ticked only when the user explicitly approves them in that action; otherwise the run stops and lists the pending reviews.

### US-18 Project chat
- Each project has a chat with the AI. Answers are grounded in Forge's facts about the project; history is stored per project and can be cleared.
- Without a server LLM, the chat explains how to configure it and stores nothing.

### US-19 Final review
- The last step of the flow shows a release review: findings resolved, still open and new since the first analysis (matched by title and file), tickets by status with their reviewers, and release checks (all Build tickets done, every done ticket reviewed, no High findings, tests, CI, README) with a verdict.
- "Run final analysis" refreshes the comparison; "Write docs/review.md" saves the review as Markdown in the repository.

### US-20 Responsive UI
- At phone width the sidebar collapses into a menu, the stepper and the board scroll horizontally, and no page scrolls sideways.

## 5. Out of scope (MVP)
Cloud deployment, authentication, real Jira sync, server-side autonomous agents (Forge executing agents itself), multi-provider model routing, cloning from URL.

## 6. Demo success criteria
In 5 minutes: register an old unfinished repo → analysis shows real problems (no tests, a leaked password) → code graph shows the central file → context files are written → tickets appear on the sprint board with automatic reviewers → Claude/Cursor asks Forge "what should I do next?" through MCP and gets a mode-aware answer.
