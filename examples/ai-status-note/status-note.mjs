// Called by the hooks of Claude Code, Codex and Copilot CLI, and by the OpenCode plugin (opencode.mjs), to sum up the running sessions in one Markdown file.
// Prints nothing and always exits with 0, so it never affects the session, its tokens, or a permission decision.
import {
  closeSync, existsSync, fstatSync, mkdirSync, openSync, readFileSync, readSync, readdirSync,
  renameSync, rmSync, statSync, writeFileSync
} from 'node:fs'
import { homedir } from 'node:os'
import { basename, dirname, isAbsolute, join, resolve } from 'node:path'
import { pathToFileURL } from 'node:url'

const ABOUT = 'https://github.com/umineko73/ScreenPinNotes/tree/main/examples/ai-status-note'
const HIDE_DONE_AFTER_MS = 12 * 3_600_000
const FORGET_AFTER_MS = 24 * 3_600_000

export const WORDS = {
  en: {
    // marker identifies files written by this script. Changing it means files from earlier versions are no longer recognized.
    marker: 'This file is rewritten automatically by AI Status Note.',
    needsYou: 'Needs you', stopped: 'Stopped', none: 'No agents', untitled: 'Untitled', bar: ' | '
  },
  ja: {
    marker: 'この内容は AI Status Note が自動で書き換えます。',
    needsYou: '返事待ち', stopped: '停止', none: 'AIの作業なし', untitled: '名前なし', bar: '｜'
  }
}

const NAMES = { claude: 'Claude', codex: 'Codex', copilot: 'Copilot', opencode: 'OpenCode' }

const GROUPS = {
  needsYou: { order: 0, mark: '🔴' },
  stopped: { order: 0, mark: '🔴' },
  done: { order: 1, mark: '🟡' },
  working: { order: 2, mark: '🟢' }
}

// ─── State ──────────────────────────────────────────

/**
 * How one hook event changes the record of a session. null removes the record; returning the same object means no change.
 * waitingFor is who asked for a reply. It is kept so that another agent or tool finishing does not clear the request.
 */
export function next(record, input, now) {
  const event = input.hook_event_name
  const to = (state, waitingFor) =>
    record?.state === state && JSON.stringify(record.waitingFor) === JSON.stringify(waitingFor)
      ? record
      : { ...record, state, waitingFor, since: record?.state === state ? record.since : now }
  const who = input.agent_id ?? 'main'

  switch (event) {
    case 'UserPromptSubmit':
      return to('working')
    case 'PermissionRequest':
    case 'PreToolUse':
      return to('needsYou', { who, tool: input.tool_name })
    case 'Elicitation':
      return to('needsYou', { who, tool: 'elicitation' })
    case 'Notification':
      // Tool permissions have already sent PermissionRequest. This only catches the prompts that do not send one.
      return record?.state === 'needsYou' ? record : to('needsYou', { who })
    case 'ElicitationResult':
    case 'PostToolUse':
    case 'PostToolUseFailure': {
      if (record?.state !== 'needsYou') return record ?? to('working')
      const waiting = record.waitingFor ?? {}
      const tool = event === 'ElicitationResult' ? 'elicitation' : input.tool_name
      return waiting.who === who && (!waiting.tool || waiting.tool === tool) ? to('working') : record
    }
    case 'PostToolBatch':
      // A tool that was denied never runs, so the end of the batch is what tells us.
      return record?.state === 'needsYou' && record.waitingFor?.who === who ? to('working') : record ?? to('working')
    case 'Stop':
      // If background work is still running, the session resumes by itself when that work ends.
      return to(input.background_tasks?.length ? 'working' : 'done')
    case 'ErrorOccurred':
      return input.recoverable === false ? to('stopped') : record
    case 'StopFailure':
    case 'Interrupt':
      return to('stopped')
    case 'SessionEnd':
      return null
    default:
      return record
  }
}

// ─── Output (follows the shared status note format) ───

/** Shortens a session name and keeps it from acting as a link, an image or formatting. */
export function plain(text) {
  const clean = text.replace(/[[\]<>`*|\\]/g, ' ').replace(/={2,}/g, '=').replace(/\s+/g, ' ').trim()
  const letters = Array.from(clean)
  return letters.length > 40 ? `${letters.slice(0, 39).join('')}…` : clean
}

function clock(at, now) {
  const time = new Date(at)
  const text = `${time.getHours()}:${String(time.getMinutes()).padStart(2, '0')}`
  const sameDay = time.toDateString() === new Date(now).toDateString()
  return sameDay ? text : `${time.getMonth() + 1}/${time.getDate()} ${text}`
}

export function render(records, now, language) {
  const words = WORDS[language]
  const rows = records
    .filter((r) => GROUPS[r.state] && (r.state !== 'done' || now - r.since < HIDE_DONE_AFTER_MS))
    .map((r) => ({ ...r, group: GROUPS[r.state] }))
    .sort((a, b) =>
      a.group.order - b.group.order ||
      (a.group.order <= 1 ? a.since - b.since : 0) ||
      (a.id < b.id ? -1 : a.id > b.id ? 1 : 0))
  const end = `\n[${words.marker}]: ${ABOUT}\n`
  if (rows.length === 0) return `${words.none}\n${end}`

  const lines = rows.map((row) => {
    const title = plain(row.title ?? '') || plain(row.place ?? '') || words.untitled
    const shown = row.group.order === 0 ? `==**${title}**==${words.bar}${words[row.state]}` : `**${title}**`
    const time = row.group.order <= 1 ? `${words.bar}${clock(row.since, now)}` : ''
    return `${row.group.mark} ${shown}${words.bar}${NAMES[row.agent] ?? 'AI'}${time}`
  })
  return `${rows.map((row) => row.group.mark).join('')}\n---\n${lines.join('  \n')}\n${end}`
}

// ─── Session names ──────────────────────────────────

// None of these tools document where names are stored or in what format. If a name cannot be read, the place is shown instead.

/** Returns the matching lines from the end of the file, newest first. */
function lastEntries(path, needle) {
  try {
    const file = openSync(path, 'r')
    try {
      const size = fstatSync(file).size
      const buffer = Buffer.alloc(Math.min(size, 512 * 1024))
      readSync(file, buffer, 0, buffer.length, size - buffer.length)
      return buffer.toString('utf8').split('\n').reverse().filter((line) => line.includes(needle)).flatMap((line) => {
        try {
          return [JSON.parse(line)]
        } catch {
          return [] // a line cut off partway
        }
      })
    } finally {
      closeSync(file)
    }
  } catch {
    return []
  }
}

export const TITLES = {
  claude({ transcript_path }) {
    const entries = lastEntries(transcript_path, '-title"')
    return entries.find((e) => e.type === 'custom-title')?.customTitle ||
      entries.find((e) => e.type === 'ai-title')?.aiTitle || ''
  },
  codex({ session_id }) {
    const home = process.env.CODEX_HOME || join(homedir(), '.codex')
    return lastEntries(join(home, 'session_index.jsonl'), session_id).find((e) => e.id === session_id)?.thread_name || ''
  },
  // The plugin passes the name in session_title.
  opencode: () => '',
  copilot({ session_id }) {
    const home = process.env.COPILOT_HOME || join(homedir(), '.copilot')
    try {
      const text = readFileSync(join(home, 'session-state', session_id, 'workspace.yaml'), 'utf8')
      const name = /^name: *(.+?) *$/m.exec(text)?.[1] ?? ''
      if (name.startsWith('"')) return JSON.parse(name)
      if (name.startsWith("'")) return name.slice(1, -1).replaceAll("''", "'")
      return /^[|>]/.test(name) ? '' : name
    } catch {
      return ''
    }
  }
}

/** "project/branch", or just the folder name outside Git. */
export function placeOf(folder) {
  const name = basename(folder)
  try {
    let git = join(folder, '.git')
    if (statSync(git).isFile()) git = resolve(folder, readFileSync(git, 'utf8').replace(/^gitdir:\s*/, '').trim())
    const branch = /^ref: refs\/heads\/(.+)$/m.exec(readFileSync(join(git, 'HEAD'), 'utf8'))?.[1]
    return branch && branch !== name ? `${name}/${branch}` : name
  } catch {
    return name
  }
}

// ─── Files ──────────────────────────────────────────

const pause = (ms) => Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms)

/** Writes to a temporary name and then replaces the file, so a half-written file is never seen. Replacing fails while the file is being read, so wait a little and retry. */
function replaceFile(path, text) {
  const temp = `${path}.${process.pid}.tmp`
  try {
    writeFileSync(temp, text, 'utf8')
    for (let i = 0; ; i++) {
      try {
        return renameSync(temp, path)
      } catch (error) {
        if (i === 20) throw error
        pause(20)
      }
    }
  } finally {
    rmSync(temp, { force: true })
  }
}

/** Runs one hook at a time, so that hooks of several sessions never overwrite the summary with an older one. */
function locked(path, work) {
  for (let i = 0; i < 100; i++) {
    try {
      mkdirSync(path)
      break
    } catch (error) {
      if (error.code !== 'EEXIST' && error.code !== 'EPERM') throw error
      try {
        // Left behind by a hook that was killed partway
        if (Date.now() - statSync(path).mtimeMs > 3000) rmSync(path, { recursive: true, force: true })
      } catch { /* the other hook has removed it */ }
      if (i === 99) return
      pause(10)
    }
  }
  try {
    work()
  } finally {
    rmSync(path, { recursive: true, force: true })
  }
}

function alive(pid) {
  try {
    process.kill(pid, 0)
    return true
  } catch (error) {
    return error.code === 'EPERM'
  }
}

export function handle(raw, { agent, path, language, pid, project, now = Date.now() }) {
  // Copilot may send sessionId instead, in notifications only.
  const input = { ...raw, session_id: String(raw.session_id ?? raw.sessionId ?? '') }
  if (!NAMES[agent] || !/^[\w-]+$/.test(input.session_id)) return
  const id = `${agent}-${input.session_id}`
  if (existsSync(path) && !Object.values(WORDS).some((w) => readFileSync(path, 'utf8').includes(w.marker))) return

  const store = join(dirname(path), '.sessions')
  const own = join(store, `${id}.json`)
  mkdirSync(store, { recursive: true })
  locked(join(store, '.lock'), () => {
    const records = new Map()
    for (const file of readdirSync(store).filter((name) => name.endsWith('.json'))) {
      try {
        const record = JSON.parse(readFileSync(join(store, file), 'utf8'))
        // A killed session sends no end event, so drop it once its process is gone. If the process is unknown, drop it after a day.
        const known = record.pid ? alive(record.pid) : now - statSync(join(store, file)).mtimeMs < FORGET_AFTER_MS
        if (file === `${id}.json` || known) records.set(record.id, record)
        else rmSync(join(store, file), { force: true })
      } catch { /* ignore a broken record */ }
    }

    const before = records.get(id)
    const after = next(before, input, now)
    if (after) {
      const record = {
        ...after, id, agent, pid,
        title: input.session_title || TITLES[agent](input) || after.title || '',
        place: after.place ?? placeOf(project || input.cwd || '')
      }
      if (JSON.stringify(record) !== JSON.stringify(before)) replaceFile(own, JSON.stringify(record))
      records.set(id, record)
    } else {
      rmSync(own, { force: true })
      records.delete(id)
    }

    const text = render([...records.values()], now, language)
    if (!existsSync(path) || readFileSync(path, 'utf8') !== text) replaceFile(path, text)
  })
}

/** The output file and language, or null when nothing should be written. */
export function settings() {
  // Inside Orca, the Orca plugin already shows the same sessions.
  if (process.env.ORCA_PANE_KEY) return null
  const chosen = process.env.AI_STATUS_NOTE_FILE
  // Never use agents.md or claude.md. On Windows those are the same names as the instruction files for AI tools, and would be read as instructions.
  const path = chosen || join(homedir(), 'ai-status', 'ai-status.md')
  if (!isAbsolute(path) || !path.toLowerCase().endsWith('.md')) return null
  const setting = process.env.AI_STATUS_NOTE_LANGUAGE
  const locale = Intl.DateTimeFormat().resolvedOptions().locale
  return { path, language: WORDS[setting] ? setting : locale.toLowerCase().startsWith('ja') ? 'ja' : 'en' }
}

function main() {
  const agent = process.argv[2]
  const chosen = settings()
  if (!chosen) return
  handle(JSON.parse(readFileSync(0, 'utf8')), {
    ...chosen,
    agent,
    // Codex runs hooks through a shell, so the parent is that short-lived shell, not Codex itself.
    pid: agent === 'codex' ? undefined : (agent === 'claude' && Number(process.env.CLAUDE_PID)) || process.ppid,
    project: agent === 'claude' ? process.env.CLAUDE_PROJECT_DIR : undefined
  })
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  try {
    main()
  } catch (error) {
    if (process.env.AI_STATUS_NOTE_DEBUG) console.error(error)
  }
}
