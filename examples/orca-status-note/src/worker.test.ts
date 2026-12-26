import { existsSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { assert, hostError, mockHost, mountWorker, test } from 'orca/testing'
import { WORDS, isDefaultTitle, page, pickLanguage, plain, render, workspaceLabel, type AgentRow } from './note'
import * as main from './worker'

const NOW = new Date(2026, 11, 22, 23, 30).getTime()
const row = (id: string, state: string, extra: Partial<AgentRow> = {}): AgentRow => ({
  id, state, agent: 'claude', title: id, workspace: 'ws', since: NOW - 60_000, ...extra
})
const agent = (state: string, title: string, sessionId = title) => ({
  terminalId: `t-${sessionId}`, title, agent: 'claude', state, stateStartedAt: Date.now(), sessionId
})
const wait = (ms: number) => new Promise<void>((done) => setTimeout(done, ms))
const changed = {
  workspaceId: 'w1', paneKey: 'p', state: 'done' as const, receivedAt: Date.now()
}

function setup() {
  const folder = mkdtempSync(join(tmpdir(), 'status-note-'))
  const path = join(folder, 'orca.md')
  const live: Record<string, unknown[]> = { w1: [agent('working', 'A')], w2: [agent('waiting', 'B')] }
  const workspace = (id: string) => ({
    id, kind: 'folder', name: id, path: `C:\\${id}`, branch: null, hostId: 'local'
  })
  let broken = false
  const host = mockHost({
    settings: { path, hideDoneAfterHours: 12, language: 'ja' },
    results: {
      'workspace.list': () => {
        if (broken) throw hostError('unavailable', 'x')
        return { workspaces: ['w1', 'w2', 'gone'].map(workspace), truncated: false }
      },
      'agents.list': (params: { workspaceId: string }) => {
        if (params.workspaceId === 'gone') throw hostError('invalid_params', 'no workspace')
        return { agents: live[params.workspaceId] }
      },
      'statusBar.update': { ok: true }
    }
  })
  return {
    folder, path, live, host,
    read: () => readFileSync(path, 'utf8'),
    breakHost: (value: boolean) => { broken = value }
  }
}

test('並び、件数、古い応答終了、状態不明', () => {
  const { summary, text } = render(
    [
      row('w', 'working'), row('d', 'done'), row('b', 'blocked'), row('a', 'waiting'),
      row('old', 'done', { since: NOW - 13 * 3_600_000 }), row('x', 'new-state')
    ],
    NOW, 12, 'ja'
  )
  assert.equal(summary, '🔴🔴🟡🟢⚪')
  assert.ok(text.startsWith(`${summary}\n---\n🔴 ==**a**==｜返事待ち｜Claude｜23:29  \n`))
  assert.ok(!text.includes('old'))
  assert.match(text, /\n\n\[この内容は[^\]]*\]: https:\/\/\S+\n$/)
})

test('前日の時刻には日付を付け、会話名は文字だけにする', () => {
  const { text } = render([row('d', 'done', { since: NOW - 10 * 3_600_000 - 14 * 3_600_000 })], NOW, 48, 'ja')
  assert.match(text, /12\/21 23:30/)
  assert.equal(plain('![絵](http://e/x.png) `a`\n改行'), '! 絵 (http://e/x.png) a 改行')
  assert.equal(plain('a == b === c'), 'a = b = c')
  assert.equal(Array.from(plain('😀'.repeat(60))).length, 40)
  assert.equal(render([], NOW, 12, 'ja').summary, 'AIの作業なし')
})

test('会話名が製品名だけならワークスペース名を出す', () => {
  for (const [title, agent] of [
    ['Claude Code', 'claude'], ['✳ Claude Code', 'claude'], ['claude', 'claude'],
    ['Codex CLI', 'codex'], ['GitHub Copilot', 'copilot']
  ] as const) assert.ok(isDefaultTitle(title, agent), title)
  for (const [title, agent] of [
    ['Claude Code の設定', 'claude'], ['Evening Coding Session - GitHub Copilot', 'copilot'],
    ['Code', 'claude'], ['', 'claude'], ['Claude Code', null]
  ] as const) assert.ok(!isDefaultTitle(title, agent), title)

  const show = (title: string | null, workspace: string) =>
    render([row('x', 'working', { title, workspace })], NOW, 12, 'ja').text.split('\n')[2]
  assert.equal(show('Claude Code', 'my-app'), '🟢 **my-app**｜Claude')
  assert.equal(show('Claude Code', ''), '🟢 **Claude Code**｜Claude')
  assert.equal(show(null, 'my-app'), '🟢 **my-app**｜Claude')
  assert.equal(show('修正', 'my-app'), '🟢 **修正**｜Claude')
})

test('ワークスペース名にはプロジェクト名を付ける', () => {
  assert.equal(workspaceLabel('main', 'my-app'), 'my-app/main')
  assert.equal(workspaceLabel('docs', 'docs'), 'docs')
  assert.equal(workspaceLabel('docs', null), 'docs')
  assert.equal(workspaceLabel('docs'), 'docs')
  assert.equal(workspaceLabel('', 'my-app'), 'my-app')
})

test('件数行と本文は水平線で区切り、水平線の下に余分な空行を入れない', () => {
  assert.ok(page('🔴🟢', 'A  \nB', 'en').startsWith(`🔴🟢\n---\nA  \nB\n\n[${WORDS.en.marker}]: https://`))
  // 一覧がないときは、線も引かない
  assert.ok(page('x', '', 'en').startsWith(`x\n\n[${WORDS.en.marker}]: https://`))
})

test('英語の表示と、言語の選び方', async () => {
  const { summary, text, needsYou } = render([row('b', 'blocked'), row('w', 'working')], NOW, 12, 'en')
  assert.equal(summary, '🔴🟢')
  assert.ok(text.includes('🔴 ==**b**== | Needs you | Claude | 23:29  \n🟢 **w** | Claude\n'))
  assert.equal(needsYou, true)
  assert.equal(pickLanguage('auto', 'ja-JP'), 'ja')
  assert.equal(pickLanguage('auto', 'de-DE'), 'en')
  assert.equal(pickLanguage('en', 'ja-JP'), 'en')

  // 日本語で書いたファイルを、英語に切り替えたあとも引き継ぐ
  const s = setup()
  writeFileSync(s.path, `x\n\n${WORDS.ja.marker}\n`, 'utf8')
  const host = mockHost({
    settings: { path: s.path, language: 'en' },
    results: { 'workspace.list': { workspaces: [], truncated: false }, 'statusBar.update': { ok: true } }
  })
  const worker = await mountWorker(main, { host })
  assert.ok(s.read().startsWith('No agents\n'))
  await worker.deactivate()
  assert.ok(s.read().startsWith('Orca is not running\n'))
  rmSync(s.folder, { recursive: true })
})

test('起動で書き、変化で書き直し、同じなら書かず、止まるときに知らせる', async () => {
  const s = setup()
  const worker = await mountWorker(main, { host: s.host })
  assert.ok(s.read().startsWith('🔴🟢\n'))
  assert.deepEqual(s.host.callsOf('statusBar.update'), [
    { id: 'summary', text: '🔴🟢', tone: 'warning' }
  ])

  s.live.w1 = [agent('done', 'A')]
  s.live.w2 = []
  await worker.emit('agent.status.changed', changed)
  await wait(500)
  assert.ok(s.read().startsWith('🟡\n'))

  const before = s.read()
  await worker.emit('agent.status.changed', changed)
  await wait(500)
  assert.equal(s.read(), before)
  assert.equal(s.host.callsOf('statusBar.update').length, 2)
  assert.deepEqual(readdirSync(s.folder), ['orca.md'])

  await worker.deactivate()
  assert.ok(s.read().startsWith('Orcaは停止中\n'))
  assert.deepEqual(worker.refusals, [])
  rmSync(s.folder, { recursive: true })
})

test('一度の失敗では表示を残し、続けば知らせ、直れば戻る', async () => {
  const s = setup()
  const worker = await mountWorker(main, { host: s.host })
  const poke = async () => { await worker.emit('agent.status.changed', changed); await wait(400) }
  s.breakHost(true)
  await poke()
  assert.ok(s.read().startsWith('🔴'))
  await poke()
  await poke()
  assert.ok(s.read().startsWith('Orcaの状態を読めません\n'))
  assert.equal(worker.logs.length, 1)
  s.breakHost(false)
  await poke()
  assert.ok(s.read().startsWith('🔴'))
  await worker.deactivate()
  rmSync(s.folder, { recursive: true })
})

test('ほかの用途のファイルは上書きせず、自分のファイルは引き継ぐ', async () => {
  const s = setup()
  writeFileSync(s.path, '人のメモ', 'utf8')
  const refused = await mountWorker(main, { host: s.host })
  await refused.deactivate()
  assert.equal(s.read(), '人のメモ')
  assert.match(refused.logs.join(), /Not overwriting/)

  writeFileSync(s.path, `Orcaは停止中\n\n${WORDS.ja.marker}\n`, 'utf8')
  const taken = await mountWorker(main, { host: s.host })
  assert.ok(s.read().startsWith('🔴'))
  await taken.deactivate()
  assert.ok(existsSync(s.path))
  rmSync(s.folder, { recursive: true })
})
