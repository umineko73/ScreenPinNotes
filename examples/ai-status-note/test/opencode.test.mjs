import assert from 'node:assert/strict'
import { mkdtempSync, readFileSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { test } from 'node:test'
import { AiStatusNote } from '../opencode.mjs'

async function start(t, known = {}) {
  const folder = mkdtempSync(join(tmpdir(), 'status-note-'))
  const names = ['AI_STATUS_NOTE_FILE', 'AI_STATUS_NOTE_LANGUAGE', 'ORCA_PANE_KEY']
  const saved = names.map((name) => [name, process.env[name]])
  delete process.env.ORCA_PANE_KEY
  process.env.AI_STATUS_NOTE_FILE = join(folder, 'note.md')
  process.env.AI_STATUS_NOTE_LANGUAGE = 'en'
  const plugin = await AiStatusNote({
    directory: join(folder, 'my-app'),
    client: { session: { get: async ({ path }) => ({ data: known[path.id] }) } }
  })
  t.after(async () => {
    await plugin.dispose()
    for (const [name, value] of saved) value === undefined ? delete process.env[name] : (process.env[name] = value)
    rmSync(folder, { recursive: true, force: true })
  })
  const send = (type, properties) => plugin.event({ event: { type, properties } })
  return {
    send,
    status: (sessionID, type) => send('session.status', { sessionID, status: { type } }),
    row: () => readFileSync(join(folder, 'note.md'), 'utf8').split('\n')[2].replace(/ \| \d+:\d+$/, ''),
    plugin
  }
}

test('OpenCode の会話の始めから終わりまで', async (t) => {
  const { send, status, row } = await start(t)
  await send('session.created', { info: { id: 'a', title: 'New session - 2026-12-26T00:00:00.000Z' } })
  await status('a', 'busy')
  assert.equal(row(), '🟢 **my-app** | OpenCode')
  await send('session.updated', { info: { id: 'a', title: 'Tidy the shed' } })
  assert.equal(row(), '🟢 **Tidy the shed** | OpenCode')
  await status('a', 'idle')
  await send('session.idle', { sessionID: 'a' })
  assert.equal(row(), '🟡 **Tidy the shed** | OpenCode')
})

test('すべての確認に答えるまで返事待ちのままにする', async (t) => {
  const { send, status, row } = await start(t, { a: { id: 'a', title: 'Main' }, sub: { id: 'sub', parentID: 'a' } })
  await status('a', 'busy')
  await send('permission.asked', { id: 'p1', sessionID: 'a' })
  await send('question.asked', { id: 'q1', sessionID: 'sub' })
  await send('permission.replied', { requestID: 'p1', sessionID: 'a' })
  await status('sub', 'idle')
  assert.equal(row(), '🔴 ==**Main**== | Needs you | OpenCode')
  await send('question.rejected', { requestID: 'q1', sessionID: 'sub' })
  assert.equal(row(), '🟢 **Main** | OpenCode')
})

test('止めた会話は、次の依頼まで停止のままにする', async (t) => {
  const { send, status, row, plugin } = await start(t, { a: { id: 'a', title: 'Main' } })
  await status('a', 'busy')
  await send('session.error', { sessionID: 'a', error: { name: 'MessageAbortedError' } })
  await status('a', 'idle')
  assert.equal(row(), '🔴 ==**Main**== | Stopped | OpenCode')
  await status('a', 'busy')
  assert.equal(row(), '🟢 **Main** | OpenCode')
  await plugin.dispose()
  assert.doesNotMatch(row() ?? '', /Main/)
})
