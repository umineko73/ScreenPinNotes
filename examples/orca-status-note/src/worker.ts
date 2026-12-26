import { existsSync, mkdirSync, readFileSync, renameSync, rmSync, writeFileSync } from 'node:fs'
import { homedir } from 'node:os'
import { dirname, isAbsolute, join } from 'node:path'
import type { OrcaWorkerApi } from 'orca/worker'
import { WORDS, isOurs, page, pickLanguage, render, workspaceLabel, type AgentRow, type Language } from './note'

const SETTLE_MS = 300
// 通知の来ない変化（端末を閉じた、時間で隠す）と、取りこぼしのため
const RECHECK_MS = 30_000
const FAILURES_BEFORE_NOTICE = 3

let stop: (() => void) | undefined

function messageOf(error: unknown): string {
  return error instanceof Error ? error.message : String(error)
}

/** 変わったときだけ書く。読む側に書きかけを見せないよう、別名で書いて置き換える。 */
function writeNote(path: string, text: string): void {
  if (existsSync(path)) {
    const current = readFileSync(path, 'utf8')
    if (current === text) return
    if (!isOurs(current)) throw new Error(`Not overwriting a file Status Note did not write: ${path}`)
  }
  mkdirSync(dirname(path), { recursive: true })
  const temp = `${path}.${process.pid}.tmp`
  try {
    writeFileSync(temp, text, 'utf8')
    renameSync(temp, path)
  } finally {
    rmSync(temp, { force: true })
  }
}

async function readAgents(orca: OrcaWorkerApi): Promise<AgentRow[]> {
  const { workspaces } = await orca.host.call('workspace.list')
  const rows = new Map<string, AgentRow>()
  for (const workspace of workspaces) {
    let agents
    try {
      agents = (await orca.host.call('agents.list', { workspaceId: workspace.id })).agents
    } catch (error) {
      // 一覧を読んだあとに消えたワークスペースだけを飛ばす。ほかの失敗は全体の失敗にする
      const code = (error as { code?: string }).code
      if (code === 'invalid_params' || code === 'not_found') continue
      throw error
    }
    agents.forEach((agent, index) => {
      const id = agent.sessionId ?? agent.terminalId ?? `${workspace.id}#${index}`
      rows.set(id, {
        id,
        agent: agent.agent,
        title: agent.title,
        workspace: workspaceLabel(workspace.name, workspace.project),
        state: agent.state,
        since: agent.stateStartedAt
      })
    })
  }
  return [...rows.values()]
}

export default async function activate(orca: OrcaWorkerApi): Promise<void> {
  let stopped = false
  let running = false
  let again = false
  let failures = 0
  let lastPath: string | undefined
  const locale = Intl.DateTimeFormat().resolvedOptions().locale
  let language: Language = pickLanguage('auto', locale)
  let lastError = ''
  let lastSummary = ''
  let timer: ReturnType<typeof setTimeout> | undefined

  async function notePath(): Promise<string> {
    const value = await orca.settings.get('path')
    const path = typeof value === 'string' ? value.trim() : ''
    if (!path) return join(homedir(), 'ai-status', 'orca.md')
    if (!isAbsolute(path) || !path.toLowerCase().endsWith('.md')) {
      throw new Error(`The output file must be an absolute .md path: ${path}`)
    }
    return path
  }

  async function showSummary(text: string, tone: 'neutral' | 'warning'): Promise<void> {
    if (text === lastSummary) return
    await orca.host.call('statusBar.update', { id: 'summary', text, tone })
    lastSummary = text
  }

  async function refreshOnce(): Promise<void> {
    try {
      language = pickLanguage(await orca.settings.get('language'), locale)
      const path = await notePath()
      const hours = Number(await orca.settings.get('hideDoneAfterHours')) || 12
      const agents = await readAgents(orca)
      if (stopped) return
      const { summary, text, needsYou } = render(agents, Date.now(), hours, language)
      writeNote(path, text)
      lastPath = path
      failures = 0
      lastError = ''
      await showSummary(summary, needsYou ? 'warning' : 'neutral')
    } catch (error) {
      if (stopped) return
      failures++
      const message = messageOf(error)
      if (message !== lastError) orca.log(`Could not write the note: ${message}`)
      lastError = message
      if (failures !== FAILURES_BEFORE_NOTICE) return
      // 続くときは、古い状態を今の状態に見せない
      try {
        await showSummary(WORDS[language].cannotWrite, 'warning')
        if (lastPath) writeNote(lastPath, page(WORDS[language].unreadable, '', language))
      } catch (second) {
        orca.log(`Could not show the failure: ${messageOf(second)}`)
      }
    }
  }

  async function refresh(): Promise<void> {
    if (running) {
      again = true
      return
    }
    running = true
    try {
      do {
        again = false
        await refreshOnce()
      } while (again && !stopped)
    } finally {
      running = false
    }
  }

  function soon(): void {
    if (stopped || timer) return
    timer = setTimeout(() => {
      timer = undefined
      void refresh()
    }, SETTLE_MS)
  }

  orca.events.on('agent.status.changed', soon)
  orca.events.on('workspace.changed', soon)
  orca.events.on('workspace.removed', soon)
  orca.settings.onDidChange(soon)
  const recheck = setInterval(soon, RECHECK_MS)

  stop = () => {
    stopped = true
    clearTimeout(timer)
    clearInterval(recheck)
    if (!lastPath) return
    try {
      writeNote(lastPath, page(WORDS[language].stopped, '', language))
    } catch (error) {
      orca.log(`Could not write the stop notice: ${messageOf(error)}`)
    }
  }

  await refresh()
}

export function deactivate(): void {
  stop?.()
  stop = undefined
}
