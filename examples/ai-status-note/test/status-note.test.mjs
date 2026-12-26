import assert from 'node:assert/strict'
import { spawn } from 'node:child_process'
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import test from 'node:test'
import { fileURLToPath } from 'node:url'
import { handle, next, placeOf, render, TITLES } from '../status-note.mjs'
import { render as renderOrca } from '../../orca-status-note/src/note.ts'

const NOW = new Date(2026, 11, 26, 14, 40).getTime()
const script = fileURLToPath(new URL('../status-note.mjs', import.meta.url))
const temp = (t) => {
  const folder = mkdtempSync(join(tmpdir(), 'claude-status-'))
  t.after(() => rmSync(folder, { recursive: true, force: true }))
  return folder
}
/** Applies events in order and returns the final state. */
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
  // Another tool or subagent finishing at the same time does not clear the request.
  assert.equal(state(ask, ['PostToolUse', { tool_name: 'Read' }]), 'needsYou')
  assert.equal(state(ask, ['PostToolUse', { tool_name: 'Bash', agent_id: 'sub' }]), 'needsYou')
  assert.equal(state(ask, ['PostToolBatch', { agent_id: 'sub' }]), 'needsYou')
  // The start time stays the same while the state does.
  assert.equal(run(['UserPromptSubmit'], ask, ['Notification']).since, 2)
})

test('Orca 版と同じ形で書く', () => {
  const rows = [
    ['a', 'done', '応答終了 [x](y)'], ['b', 'working', '作業 == 1'], ['c', 'needsYou', '長い名前'.repeat(20)], ['d', 'done', '']
  ].map(([id, state, title], i) => ({ id, state, title, agent: 'claude', place: 'my-app/main', since: NOW - i * 60_000 }))
  const orcaState = { done: 'done', working: 'working', needsYou: 'waiting' }
  for (const language of ['ja', 'en']) {
    const list = (text) => text.split('\n').slice(0, -2)
    const orca = renderOrca(
      rows.map((r) => ({ ...r, state: orcaState[r.state], agent: 'claude', workspace: r.place })), NOW, 12, language)
    assert.deepEqual(list(render(rows, NOW, language)), list(orca.text))
  }
  assert.ok(render([{ id: 's', agent: 'codex', state: 'stopped', title: 'x', since: NOW }], NOW, 'ja').includes('🔴 ==**x**==｜停止｜Codex｜14:40\n'))
  assert.ok(render([], NOW, 'ja').startsWith('AIの作業なし\n\n['))
})

test('会話の名前と場所', (t) => {
  const folder = temp(t)
  const file = join(folder, 't.jsonl')
  writeFileSync(file, '{"type":"ai-title","aiTitle":"古い"}\n{"type":"ai-title","aiTitle":"新しい"}\n{"type":"user"}\n')
  assert.equal(TITLES.claude({ transcript_path: file }), '新しい')
  assert.equal(TITLES.claude({ transcript_path: join(folder, 'none') }), '')

  const { CODEX_HOME, COPILOT_HOME } = process.env
  t.after(() => {
    for (const [key, value] of Object.entries({ CODEX_HOME, COPILOT_HOME })) {
      if (value === undefined) delete process.env[key]
      else process.env[key] = value
    }
  })
  process.env.CODEX_HOME = process.env.COPILOT_HOME = folder
  writeFileSync(join(folder, 'session_index.jsonl'),
    '{"id":"a","thread_name":"前"}\n{"id":"a","thread_name":"後"}\n{"id":"b","thread_name":"別"}\n')
  assert.equal(TITLES.codex({ session_id: 'a' }), '後')
  assert.equal(TITLES.codex({ session_id: 'c' }), '')
  const state = join(folder, 'session-state', 'a')
  mkdirSync(state, { recursive: true })
  for (const [written, expected] of [['設定: 見直し', '設定: 見直し'], ["'it''s'", "it's"], ['"a\\"b"', 'a"b'], ['|-', '']]) {
    writeFileSync(join(state, 'workspace.yaml'), `id: a\nname: ${written}\nuser_named: false\n`)
    assert.equal(TITLES.copilot({ session_id: 'a' }), expected)
  }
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
    handle({ session_id: id, hook_event_name: name }, { agent: 'claude', path, language: 'ja', pid, project: 'C:/my-app', now: NOW })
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
  assert.deepEqual(readdirSync(join(folder, '.sessions')), [])
})

function fire(input, env, agent = 'claude') {
  return new Promise((done) => {
    const { ORCA_PANE_KEY, CLAUDE_PID, CLAUDE_PROJECT_DIR, ...rest } = process.env
    const child = spawn(process.execPath, [script, agent], {
      env: { ...rest, CLAUDE_PID: String(process.pid), AI_STATUS_NOTE_LANGUAGE: 'ja', ...env }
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
  const env = { AI_STATUS_NOTE_FILE: path }
  const results = await Promise.all(Array.from({ length: 12 }, (_, i) =>
    fire({ session_id: `s${i}`, hook_event_name: 'UserPromptSubmit', cwd: folder }, env)))
  assert.ok(results.every((r) => r.code === 0 && r.output === ''))
  assert.equal(readFileSync(path, 'utf8').split('\n')[0], '🟢'.repeat(12))
  assert.deepEqual(await fire('壊れた入力', env), { code: 0, output: '' })
  assert.ok(readdirSync(folder).every((name) => !name.endsWith('.tmp')))
})

test('3つの AI を1枚にまとめる', async (t) => {
  const path = join(temp(t), 'ai-status.md')
  const env = { AI_STATUS_NOTE_FILE: path }
  const send = (agent, name, extra) =>
    fire({ session_id: 'same', hook_event_name: name, cwd: 'C:/my-app', ...extra }, env, agent)
  await send('claude', 'UserPromptSubmit')
  await send('codex', 'UserPromptSubmit')
  await send('codex', 'PermissionRequest', { tool_name: 'Bash' })
  await send('copilot', 'UserPromptSubmit')
  // Copilot notifications arrive with sessionId.
  await fire({ sessionId: 'same', hook_event_name: 'Notification', notification_type: 'permission_prompt' }, env, 'copilot')
  const text = readFileSync(path, 'utf8')
  assert.ok(text.startsWith('🔴🔴🟢\n---\n'), text)
  assert.ok(text.includes('｜返事待ち｜Codex｜') && text.includes('｜返事待ち｜Copilot｜') && text.includes('**｜Claude\n'), text)

  await send('copilot', 'PostToolUse', { tool_name: 'powershell' })
  await send('copilot', 'ErrorOccurred', { recoverable: true })
  assert.ok(readFileSync(path, 'utf8').startsWith('🔴🟢🟢\n'))
  await send('copilot', 'ErrorOccurred', { recoverable: false })
  assert.ok(readFileSync(path, 'utf8').includes('｜停止｜Copilot｜'))
})

test('Orca の中では何もしない', async (t) => {
  const path = join(temp(t), 'claude.md')
  await fire({ session_id: 'a', hook_event_name: 'UserPromptSubmit' }, { AI_STATUS_NOTE_FILE: path, ORCA_PANE_KEY: 'x' })
  assert.ok(!existsSync(path))
})
