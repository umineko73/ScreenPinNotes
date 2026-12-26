# AI Status Note (prototype)

[日本語](README.ja.md)

A prototype of the [Orca version](../orca-status-note/README.md) that works without Orca. Hooks in Claude Code, Codex, and GitHub Copilot CLI and a plugin for OpenCode write the status of your running conversations to one Markdown file, which you pin with ScreenPinNotes.

![The status note in ScreenPinNotes: folded to one line of colored dots, and open with one line per conversation](status-note-en.png)

Folded at the top, open below. The file itself looks like this:

```text
🔴🟡🟢
---
🔴 ==**Update the user guide**== | Needs you | Claude | 14:32
🟡 **Fix the export test** | Codex | 14:20
🟢 **my-app/main** | Copilot
```

The dots mean: 🔴 needs you or stopped, 🟡 finished, 🟢 working. "Stopped" means an error or an interrupt ended the turn. The dots appear in color in ScreenPinNotes 0.2.20 and later; earlier versions show them in black and white.

It uses no AI tokens. Hooks are ordinary programs that the AI tools run, and these add nothing to the conversation.

## Install

You need Node.js. Run the commands for the tools you use in an ordinary terminal. `<folder>` is the absolute path of this folder. Each takes effect in conversations you start afterward.

### Claude Code

```sh
claude plugin marketplace add <folder>
claude plugin install status-note@screenpinnotes
```

To try it without installing, start `claude --plugin-dir <folder>`.

### Codex

```sh
codex plugin marketplace add <folder>
codex plugin add status-note@screenpinnotes
```

Then start Codex, open `/hooks`, and review and trust these hooks. They do not run until you do.

### GitHub Copilot CLI

Copy [`hooks/copilot.example.json`](hooks/copilot.example.json) to `.copilot/hooks/status-note.json` in your home folder. Replace every `<FOLDER>` in it with the absolute path of this folder, written with `/`.

### OpenCode

Create `status-note.js` in `.config/opencode/plugins` in your home folder with this one line. Write the path with `/`.

```js
export { AiStatusNote } from 'file:///<folder>/opencode.mjs'
```

Restart OpenCode if it is open.

### Pin the note

Send a prompt to any of them. `ai-status/ai-status.md` appears in your home folder. Open it as an external file from the ScreenPinNotes tray menu.

## Remove

```sh
claude plugin uninstall status-note@screenpinnotes
claude plugin marketplace remove screenpinnotes
codex plugin remove status-note@screenpinnotes
codex plugin marketplace remove screenpinnotes
```

For Copilot, delete the `status-note.json` you copied. For OpenCode, delete the `status-note.js` you created.

## Settings

| Environment variable | Meaning |
|---|---|
| `AI_STATUS_NOTE_FILE` | Output file (absolute `.md` path) |
| `AI_STATUS_NOTE_LANGUAGE` | `ja` or `en`; the system language by default |
| `AI_STATUS_NOTE_DEBUG` | Set to `1` to write failures to the hook's error output |

## Behavior

- Does nothing inside Orca, so a conversation is not listed twice.
- A conversation's line disappears when the conversation ends.
- Never overwrites a file it did not write.
- Keeps the state of each conversation in `ai-status/.sessions`. It never writes what was said.
- Claude Code, Copilot, and OpenCode use this folder directly, so they stop working if you move or delete it. Codex uses a copy, so after an update install it again and trust the hooks again in `/hooks`.

## Limits

- After you approve a tool, the dot stays 🔴 until that tool finishes. In OpenCode it turns 🟢 as soon as you answer.
- Copilot has no hook for interrupts, so a conversation you stop can stay 🟢.
- Nothing stays running, so the line of a killed conversation remains until another conversation does something. For Codex it can remain for up to a day.
- Except in OpenCode, conversation names are read from undocumented formats. If that fails, the note shows `project/branch`.
- "Finished" cannot tell completed work from a question asked in plain text.

## Development

The tests compare the output with the Orca version, so keep the whole `examples` folder.

```sh
node --test
claude plugin validate .
```
