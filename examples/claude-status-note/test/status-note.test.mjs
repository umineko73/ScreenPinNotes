import assert from 'node:assert/strict'
import { spawn } from 'node:child_process'
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import test from 'node:test'
import { fileURLToPath } from 'node:url'
import { handle, next, placeOf, render, titleFrom } from '../status-note.mjs'
import { render as renderOrca } from '../../orca-status-note/src/note.ts'

const NOW = new Date(2026, 11, 26, 14, 40).getTime()
const script = fileURLToPath(new URL('../status-note.mjs', import.meta.url))
const temp = (t) => {
  const folder = mkdtempSync(join(tmpdir(), 'claude-status-'))
  t.after(() => rmSync(folder, { recursive: true, force: true }))
  return folder
}
/** 通知を順に当てて、最後の状態を返す。 */
const run = (...events) =>
  events.reduce((record, [name, extra], i) => next(record, { hook_event_name: name, ...extra }, i + 1), undefined)

test('状態の移り変わり', () => {
  const ask = ['PermissionRequest', { tool_name: 'Bash' }]
  const state = (...events) => run(['UserPromptSubmit'], ...events)?.state
  assert.equal(state(), 'working')
  assert.equal(state(ask), 'needsYou')
  assert.equal(state(['PreToolUse', { tool_name: 'AskUserQuestion' }]), 'needsYou')
  assert.equal(state(ask, ['PostToolUse', { tool_name: 'Bash' }]), 'working')
  assert.equal(state(ask, ['PostToolBatch']), 'working')
  assert.equal(state(['Stop', { background_tasks: [] }]), 'done')
  assert.equal(state(['Stop', { background_tasks: [{ id: 'x' }] }]), 'working')
  assert.equal(state(['StopFailure']), 'stopped')
  assert.equal(state(ask, ['Interrupt']), 'stopped')
  assert.equal(state(['SessionEnd']), undefined)
  // 同時に動く別のツールやサブエージェントが終わっても、返事待ちは消えない
  assert.equal(state(ask, ['PostToolUse', { tool_name: 'Read' }]), 'needsYou')
  assert.equal(state(ask, ['PostToolUse', { tool_name: 'Bash', agent_id: 'sub' }]), 'needsYou')
  assert.equal(state(ask, ['PostToolBatch', { agent_id: 'sub' }]), 'needsYou')
  // 同じ状態が続く間は、始まった時刻を変えない
  assert.equal(run(['UserPromptSubmit'], ask, ['Notification']).since, 2)
})

test('Orca 版と同じ形で書く', () => {
  const rows = [
    ['a', 'done', '応答終了 [x](y)'], ['b', 'working', '作業 == 1'], ['c', 'needsYou', '長い名前'.repeat(20)], ['d', 'done', '']
  ].map(([id, state, title], i) => ({ id, state, title, place: 'my-app/main', since: NOW - i * 60_000 }))
  const orcaState = { done: 'done', working: 'working', needsYou: 'waiting' }
  for (const language of ['ja', 'en']) {
    const list = (text) => text.split('\n').slice(0, -2)
    const orca = renderOrca(
      rows.map((r) => ({ ...r, state: orcaState[r.state], agent: 'claude', workspace: r.place })), NOW, 12, language)
    assert.deepEqual(list(render(rows, NOW, language)), list(orca.text))
  }
  assert.ok(render([{ id: 's', state: 'stopped', title: 'x', since: NOW }], NOW, 'ja').includes('🔴 ==**x**==｜停止｜Claude｜14:40\n'))
  assert.ok(render([], NOW, 'ja').startsWith('AIの作業なし\n\n['))
})

test('会話の名前と場所', (t) => {
  const folder = temp(t)
  const file = join(folder, 't.jsonl')
  writeFileSync(file, '{"type":"ai-title","aiTitle":"古い"}\n{"type":"ai-title","aiTitle":"新しい"}\n{"type":"user"}\n')
  assert.equal(titleFrom(file), '新しい')
  assert.equal(titleFrom(join(folder, 'none')), '')
  const app = join(folder, 'my-app')
  mkdirSync(join(app, '.git'), { recursive: true })
  writeFileSync(join(app, '.git', 'HEAD'), 'ref: refs/heads/feature/x\n')
  assert.equal(placeOf(app), 'my-app/feature/x')
  assert.equal(placeOf(join(folder, 'plain')), 'plain')
})

test('人のファイルは上書きせず、終わった会話と消えたプロセスは外す', (t) => {
  const folder = temp(t)
  const path = join(folder, 'claude.md')
  const send = (id, name, pid) =>
    handle({ session_id: id, hook_event_name: name }, { path, language: 'ja', pid, project: 'C:/my-app', now: NOW })
  writeFileSync(path, '人のメモ')
  send('a', 'UserPromptSubmit', process.pid)
  assert.equal(readFileSync(path, 'utf8'), '人のメモ')
  rmSync(path)

  send('dead', 'UserPromptSubmit', 2 ** 30)
  send('a', 'UserPromptSubmit', process.pid)
  assert.ok(readFileSync(path, 'utf8').startsWith('🟢\n---\n🟢 **my-app**｜Claude\n'))
  send('a', 'SessionEnd', process.pid)
  assert.ok(readFileSync(path, 'utf8').startsWith('AIの作業なし\n'))
  send('../x', 'UserPromptSubmit', process.pid)
  assert.deepEqual(readdirSync(join(folder, '.claude-sessions')), [])
})

function fire(input, env) {
  return new Promise((done) => {
    const { ORCA_PANE_KEY, CLAUDE_PID, CLAUDE_PROJECT_DIR, ...rest } = process.env
    const child = spawn(process.execPath, [script], {
      env: { ...rest, CLAUDE_PID: String(process.pid), CLAUDE_STATUS_NOTE_LANGUAGE: 'ja', ...env }
    })
    let output = ''
    child.stdout.on('data', (d) => { output += d })
    child.stderr.on('data', (d) => { output += d })
    child.on('close', (code) => done({ code, output }))
    child.stdin.end(typeof input === 'string' ? input : JSON.stringify(input))
  })
}

test('同時に動いても取りこぼさず、何も出力しない', async (t) => {
  const folder = temp(t)
  const path = join(folder, 'claude.md')
  const env = { CLAUDE_STATUS_NOTE_FILE: path }
  const results = await Promise.all(Array.from({ length: 12 }, (_, i) =>
    fire({ session_id: `s${i}`, hook_event_name: 'UserPromptSubmit', cwd: folder }, env)))
  assert.ok(results.every((r) => r.code === 0 && r.output === ''))
  assert.equal(readFileSync(path, 'utf8').split('\n')[0], '🟢'.repeat(12))
  assert.deepEqual(await fire('壊れた入力', env), { code: 0, output: '' })
  assert.ok(readdirSync(folder).every((name) => !name.endsWith('.tmp')))
})

test('Orca の中では何もしない', async (t) => {
  const path = join(temp(t), 'claude.md')
  await fire({ session_id: 'a', hook_event_name: 'UserPromptSubmit' }, { CLAUDE_STATUS_NOTE_FILE: path, ORCA_PANE_KEY: 'x' })
  assert.ok(!existsSync(path))
})
