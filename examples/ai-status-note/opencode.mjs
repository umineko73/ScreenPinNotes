// OpenCode plugin. Passes the state of each session to the records in status-note.mjs.
// OpenCode calls every exported function as a plugin, so export only one from here.
import { handle, settings } from './status-note.mjs'

export const AiStatusNote = async ({ client, directory }) => {
  const chosen = settings()
  if (!chosen) return {}

  const sessions = new Map() // session id → { parent, title }
  const waiting = new Map() // root session id → ids of the requests waiting for an answer
  const failed = new Set() // stopped sessions, so that the idle event right after does not mark them as done
  const listed = new Set() // sessions shown in the note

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
    // Skip the placeholder used before a session gets its name.
    title: /^(New|Child) session - \d{4}-/.test(info.title ?? '') ? '' : info.title
  })

  /** Work handed to another agent counts as part of the session that handed it over. */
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
      // Keep the state and rewrite only the name.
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

  // Keep events in order, even if the next one arrives while a name is being looked up.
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
