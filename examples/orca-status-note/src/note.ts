// 付箋に出す文字を作る。ファイルにも Orca にも触れない
export type AgentRow = {
  id: string
  agent: string | null
  title: string | null
  workspace: string
  state: string
  since: number
}

export type Language = 'en' | 'ja'

type Words = {
  /** 自分が書いたファイルの目印を兼ねる。変えると、前の版のファイルを引き継げなくなる。 */
  marker: string
  needsYou: string
  none: string
  untitled: string
  stopped: string
  unreadable: string
  cannotWrite: string
}

export const WORDS: Record<Language, Words> = {
  en: {
    marker: 'This file is rewritten automatically by the Status Note plugin for Orca.',
    needsYou: 'Needs you',
    none: 'No agents',
    untitled: 'Untitled',
    stopped: 'Orca is not running',
    unreadable: 'Cannot read the status from Orca',
    cannotWrite: 'Note not updated'
  },
  ja: {
    marker: 'この内容は Orca の Status Note が自動で書き換えます。',
    needsYou: '返事待ち',
    none: 'AIの作業なし',
    untitled: '名前なし',
    stopped: 'Orcaは停止中',
    unreadable: 'Orcaの状態を読めません',
    cannotWrite: '付箋に書けません'
  }
}

export function pickLanguage(setting: unknown, locale: string): Language {
  if (setting === 'en' || setting === 'ja') return setting
  return locale.toLowerCase().startsWith('ja') ? 'ja' : 'en'
}

/** 言語を切り替えたあとのファイルも引き継ぐ。 */
const KNOWN_MARKERS = [WORDS.en.marker, WORDS.ja.marker]

export function isOurs(text: string): boolean {
  return KNOWN_MARKERS.some((marker) => text.includes(marker))
}

/** mark は信号の色。状態は色で示し、返事待ちだけは一覧の行に文字も添える。 */
type Group = { order: number; mark: string }
const GROUPS: Record<string, Group> = {
  blocked: { order: 0, mark: '🔴' },
  waiting: { order: 0, mark: '🔴' },
  done: { order: 1, mark: '🟡' },
  working: { order: 2, mark: '🟢' }
}
const UNKNOWN: Group = { order: 3, mark: '⚪' }

/** 会話名がリンクや画像、装飾として働かないようにして短くする。 */
export function plain(text: string): string {
  const clean = text.replace(/[[\]<>`*|\\]/g, ' ').replace(/={2,}/g, '=').replace(/\s+/g, ' ').trim()
  const letters = Array.from(clean)
  return letters.length > 40 ? `${letters.slice(0, 39).join('')}…` : clean
}

const wordsOf = (text: string): string[] => text.toLowerCase().match(/[\p{L}\p{N}]+/gu) ?? []

/** 「Claude Code」のように、AIの製品名だけで、どの会話か分からない名前か。 */
export function isDefaultTitle(title: string, agent: string | null): boolean {
  const names = wordsOf(agent ?? '')
  const words = wordsOf(title)
  const common = ['code', 'cli', 'github', 'google', 'openai']
  return (
    words.some((word) => names.includes(word)) &&
    words.every((word) => names.includes(word) || common.includes(word))
  )
}

/** ワークスペース名は「main」のことが多く、それだけではどこか分からないので、プロジェクト名を付ける。 */
export function workspaceLabel(name: string, project?: string | null): string {
  return project && project !== name ? (name ? `${project}/${name}` : project) : name
}

function clock(at: number, now: number): string {
  // 経過時間は毎分書き換わり、付箋の枠が光り続けるので使わない
  const time = new Date(at)
  const text = `${time.getHours()}:${String(time.getMinutes()).padStart(2, '0')}`
  const sameDay = time.toDateString() === new Date(now).toDateString()
  return sameDay ? text : `${time.getMonth() + 1}/${time.getDate()} ${text}`
}

// 目印はリンク先の定義の形で書く。ファイルには残り、付箋などの Markdown の表示には出ない
const ABOUT = 'https://github.com/umineko73/ScreenPinNotes/tree/main/examples/orca-status-note'

export function page(summary: string, body: string, language: Language): string {
  return `${summary}\n${body ? `---\n${body}\n` : ''}\n[${WORDS[language].marker}]: ${ABOUT}\n`
}

export function render(
  agents: readonly AgentRow[],
  now: number,
  hideDoneAfterHours: number,
  language: Language
): { summary: string; text: string; needsYou: boolean } {
  const words = WORDS[language]
  const rows = agents
    .filter((a) => a.state !== 'done' || now - a.since < hideDoneAfterHours * 3_600_000)
    .map((a) => ({ ...a, group: GROUPS[a.state] ?? UNKNOWN }))
    // 実行中の時刻は並びに使わない。更新のたびに行が入れ替わるのを避ける
    .sort(
      (a, b) =>
        a.group.order - b.group.order ||
        (a.group.order <= 1 ? a.since - b.since : 0) ||
        (a.id < b.id ? -1 : a.id > b.id ? 1 : 0)
    )
  if (rows.length === 0) {
    return { summary: words.none, text: page(words.none, '', language), needsYou: false }
  }

  const counts = new Map<string, number>()
  for (const { group } of rows) {
    counts.set(group.mark, (counts.get(group.mark) ?? 0) + 1)
  }
  const bar = language === 'ja' ? '｜' : ' | '
  const summary = [...counts].map(([mark, count]) => mark.repeat(count)).join('')
  // 色の丸が行頭の印を兼ねるのでリストにしない。行末の空白2つは Markdown の改行の印
  const lines = rows.map((row) => {
    const name = row.agent ? row.agent.charAt(0).toUpperCase() + row.agent.slice(1) : 'AI'
    const own = plain(row.title ?? '')
    const workspace = plain(row.workspace)
    const title = (isDefaultTitle(own, row.agent) ? workspace || own : own || workspace) || words.untitled
    const since = row.group.order <= 1 ? `${bar}${clock(row.since, now)}` : ''
    // 自分の番の行だけ、蛍光ペンと文字で目立たせる
    const shown = row.group.order === 0 ? `==**${title}**==${bar}${words.needsYou}` : `**${title}**`
    return `${row.group.mark} ${shown}${bar}${name}${since}`
  })
  return {
    summary,
    text: page(summary, lines.join('  \n'), language),
    needsYou: rows[0]!.group.order === 0
  }
}
