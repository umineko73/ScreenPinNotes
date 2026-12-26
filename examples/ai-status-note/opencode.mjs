// OpenCode のプラグイン。会話の状態を status-note.mjs の記録に渡す。
// OpenCode は公開した関数をすべてプラグインとして呼ぶので、ここから公開するのは1つだけにする
import { handle, settings } from './status-note.mjs'

export const AiStatusNote = async ({ client, directory }) => {
  const chosen = settings()
  if (!chosen) return {}

  const sessions = new Map() // 会話の id → { parent, title }
  const waiting = new Map() // 元の会話の id → 答えを待っている確認の id
  const failed = new Set() // 止まった会話。直後に来る idle で「終了」にしないため
  const listed = new Set() // 付箋に出した会話

  const write = (id, hook_event_name) => {
    if (hook_event_name === 'SessionEnd' ? !listed.delete(id) : !listed.add(id)) return
    try {
      handle(
        { session_id: id, hook_event_name, session_title: sessions.get(id)?.title, cwd: directory },
        { ...chosen, agent: 'opencode', pid: process.pid })
    } catch (error) {
      if (process.env.AI_STATUS_NOTE_DEBUG) console.error(error)
    }
  }

  const remember = (info) => sessions.set(info.id, {
    parent: info.parentID,
    // 名前が付く前の仮の名前は使わない
    title: /^(New|Child) session - \d{4}-/.test(info.title ?? '') ? '' : info.title
  })

  /** 別の AI に任せた分は、任せた元の会話として扱う。 */
  const rootOf = async (id) => {
    for (let depth = 0; depth < 10; depth++) {
      if (!sessions.has(id)) {
        const found = await client.session.get({ path: { id } }).catch(() => null)
        remember(found?.data ?? { id })
      }
      const { parent } = sessions.get(id)
      if (!parent) break
      id = parent
    }
    return id
  }

  const receive = async ({ type, properties }) => {
    const id = properties?.sessionID ?? properties?.info?.id
    if (!id) return

    if (type === 'session.created' || type === 'session.updated') {
      const before = sessions.get(id)?.title
      remember({ ...properties.info, id })
      // 状態は変えず、名前だけ書き直す
      if (listed.has(id) && sessions.get(id).title !== before) write(id, 'TitleChanged')
      return
    }
    if (type === 'session.deleted') {
      write(id, 'SessionEnd')
      for (const known of [sessions, waiting, failed]) known.delete(id)
      return
    }

    const root = await rootOf(id)
    const asked = waiting.get(root) ?? new Set()
    switch (type) {
      case 'permission.asked':
      case 'question.asked':
        waiting.set(root, asked.add(properties.id))
        return write(root, 'PermissionRequest')
      case 'permission.replied':
      case 'question.replied':
      case 'question.rejected':
        if (asked.delete(properties.requestID) && asked.size === 0) write(root, 'UserPromptSubmit')
        return
    }
    if (root !== id) return

    if (type === 'session.error') {
      failed.add(id)
      waiting.delete(id)
      write(id, 'StopFailure')
    } else if (type === 'session.status' && properties.status.type !== 'idle') {
      failed.delete(id)
      if (asked.size === 0) write(id, 'UserPromptSubmit')
    } else if (type === 'session.status' || type === 'session.idle') {
      waiting.delete(id)
      if (listed.has(id) && !failed.has(id)) write(id, 'Stop')
    }
  }

  const leave = () => {
    for (const id of [...listed]) write(id, 'SessionEnd')
  }
  process.once('exit', leave)

  // 名前を調べている間に次の通知が来ても、順番を入れ替えない
  let queue = Promise.resolve()
  return {
    event: ({ event }) => (queue = queue.then(() => receive(event)).catch(() => {})),
    dispose: async () => {
      process.off('exit', leave)
      await queue
      leave()
    }
  }
}
