// Claude Code・Codex・Copilot CLI のフックと、OpenCode のプラグイン（opencode.mjs）から呼ばれ、動いている会話の状態を Markdown 1枚にまとめる。
// 何も出力せず、必ず 0 で終わる。会話にもトークンにも、許可の判断にも影響させないため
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
    // marker は自分が書いたファイルの目印。変えると、前の版のファイルを引き継げなくなる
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

// ─── 状態 ─────────────────────────────────────────

/**
 * フックの通知1件で、会話の記録をどう変えるか。null は記録を消す、同じ物を返せば変化なし。
 * waitingFor は返事待ちにした相手。別の AI やツールの完了で、返事待ちを消さないために覚える。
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
      // ツールの許可では先に PermissionRequest が来ている。ここで拾うのは、それが来ない確認だけ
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
      // 断られて実行されなかったツールは、まとめの終わりで分かる
      return record?.state === 'needsYou' && record.waitingFor?.who === who ? to('working') : record ?? to('working')
    case 'Stop':
      // 裏で動いている作業が残っていれば、終われば自分で再開する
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

// ─── 表示（書き方の約束に合わせる） ───────────────────

/** 会話名がリンクや画像、装飾として働かないようにして短くする。 */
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

// ─── 会話の名前 ─────────────────────────────────────

// どの AI も、名前の置き場所や形式は公開していない。読めなければ場所の名前にする

/** ファイルの終わりから、条件に合う行を新しい順に返す。 */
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
          return [] // 途中で切れた行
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
  // プラグインが session_title で渡す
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

/** 「プロジェクト名/ブランチ名」。Git でなければフォルダ名だけ。 */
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

// ─── ファイル ───────────────────────────────────────

const pause = (ms) => Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms)

/** 書きかけを見せないよう、別名で書いて置き換える。読まれている間は置き換えに失敗するので、少し待つ。 */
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

/** 複数の会話のフックが同時に動いても、古いまとめで上書きしないよう1つずつにする。 */
function locked(path, work) {
  for (let i = 0; i < 100; i++) {
    try {
      mkdirSync(path)
      break
    } catch (error) {
      if (error.code !== 'EEXIST' && error.code !== 'EPERM') throw error
      try {
        // 途中で強制終了したフックの残り
        if (Date.now() - statSync(path).mtimeMs > 3000) rmSync(path, { recursive: true, force: true })
      } catch { /* 相手が片付けた */ }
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
  // Copilot は、通知だけ sessionId の形で送ることがある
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
        // 強制終了した会話は終わりの通知が来ないので、プロセスの有無で外す。分からないものは1日で外す
        const known = record.pid ? alive(record.pid) : now - statSync(join(store, file)).mtimeMs < FORGET_AFTER_MS
        if (file === `${id}.json` || known) records.set(record.id, record)
        else rmSync(join(store, file), { force: true })
      } catch { /* 壊れた記録は無視する */ }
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

/** 書き出し先と言語。書かないときは null。 */
export function settings() {
  // Orca の中では、Orca のプラグインが同じ会話を出している
  if (process.env.ORCA_PANE_KEY) return null
  const chosen = process.env.AI_STATUS_NOTE_FILE
  // agents.md や claude.md にしない。Windows では AI への指示ファイルと同じ名前になり、指示として読まれる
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
    // Codex はシェル越しに呼ぶので、親は Codex 自身ではなく、すぐ消える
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
