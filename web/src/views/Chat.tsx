import { useEffect, useRef, useState } from 'react'
import { api } from '../api'
import { ErrorAlert, PageHead, useAction, useLoad } from '../components/ui'
import type { ChatMessage, ProjectDetail } from '../types'

const STARTERS = [
  'What should I fix first and why?',
  'Explain the architecture of this repo in simple terms.',
  'Which tickets are risky and who reviews them?',
  'What is missing to reach the next phase?',
]

export function Chat({ project }: { project: ProjectDetail }) {
  const history = useLoad(() => api.chatHistory(project.id), [project.id])
  const [messages, setMessages] = useState<ChatMessage[]>([])
  const [text, setText] = useState('')
  const [notice, setNotice] = useState<string | null>(null)
  const action = useAction()
  const logRef = useRef<HTMLDivElement>(null)

  useEffect(() => { if (history.data) setMessages(history.data) }, [history.data])
  useEffect(() => { logRef.current?.scrollTo({ top: logRef.current.scrollHeight }) }, [messages, action.busy])

  const send = async (message: string) => {
    if (!message.trim()) return
    setText('')
    setNotice(null)
    const optimistic: ChatMessage = { id: -Date.now(), role: 'user', content: message, createdAt: new Date().toISOString() }
    setMessages(m => [...m, optimistic])
    const reply = await action.run(() => api.chatSend(project.id, message))
    if (!reply || !reply.user || !reply.assistant) {
      setMessages(m => m.filter(x => x.id !== optimistic.id))
      if (reply?.notice) setNotice(reply.notice)
      setText(message)
      return
    }
    setMessages(m => [...m.filter(x => x.id !== optimistic.id), reply.user!, reply.assistant!])
  }

  const clear = async () => {
    await action.run(() => api.chatClear(project.id))
    setMessages([])
  }

  return (
    <>
      <PageHead eyebrow="Assistant" title="Project chat">
        Ask about <strong>{project.name}</strong>. Answers use Forge’s facts about the project — intake, phase, findings, central files and tickets — not the whole repository.
      </PageHead>

      {!project.llmConfigured && (
        <div className="alert info">
          The chat needs a server-side LLM. Set <code>Llm:Provider</code>, <code>Llm:Model</code> and <code>Llm:ApiKey</code> with <code>dotnet user-secrets</code> and restart Forge. You can also chat about the project in Claude Code through the Forge MCP server.
        </div>
      )}

      <div className="chat">
        <div className="card chat-log" ref={logRef} aria-live="polite">
          {messages.length === 0 && !action.busy && (
            <div className="stack" style={{ margin: 'auto', alignItems: 'center', textAlign: 'center' }}>
              <span className="faint">Try one of these:</span>
              <div className="row" style={{ justifyContent: 'center' }}>
                {STARTERS.map(s => <button key={s} className="btn small" onClick={() => send(s)} disabled={action.busy}>{s}</button>)}
              </div>
            </div>
          )}
          {messages.map(m => <div key={m.id} className={`bubble ${m.role}`}>{m.content}</div>)}
          {action.busy && <div className="bubble assistant faint">Thinking…</div>}
        </div>

        <ErrorAlert message={action.error ?? notice} />

        <form className="chat-input" onSubmit={e => { e.preventDefault(); void send(text) }}>
          <label htmlFor="chat-text" style={{ position: 'absolute', left: -9999 }}>Message</label>
          <textarea id="chat-text" value={text} placeholder="Ask about your project…  (Enter to send, Shift+Enter for a new line)"
                    onChange={e => setText(e.target.value)}
                    onKeyDown={e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); void send(text) } }} />
          <div className="stack" style={{ gap: 6 }}>
            <button className="btn primary" type="submit" disabled={action.busy || !text.trim()}>Send</button>
            {messages.length > 0 && <button className="btn small" type="button" onClick={clear} disabled={action.busy}>Clear</button>}
          </div>
        </form>
      </div>
    </>
  )
}
