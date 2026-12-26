# Status Note for Claude Code (prototype)

[日本語](README.ja.md)

A prototype of the [Orca version](../orca-status-note/README.md) that works without Orca. Claude Code hooks write the status of your running conversations to one Markdown file, which you pin with ScreenPinNotes.

```text
🔴🟢
---
🔴 ==**Update the user guide**== | Needs you | Claude | 14:32
🟢 **my-app/main** | Claude
```

The dots mean: 🔴 needs you or stopped, 🟡 finished, 🟢 working. "Stopped" means an API error or an interrupt ended the turn.

It uses no AI tokens. Hooks are ordinary programs that Claude Code runs, and these add nothing to the conversation.

## Try it

You need Node.js. Your Claude Code settings are not changed.

1. Start Claude Code with this folder. The plugin is active for that run only.

   ```sh
   claude --plugin-dir <absolute path of this folder>
   ```

2. Send a prompt. `ai-status/claude.md` appears in your home folder.
3. In the ScreenPinNotes tray menu, choose to open an external file as a note, and pick that file.

| Environment variable | Meaning |
|---|---|
| `CLAUDE_STATUS_NOTE_FILE` | Output file (absolute `.md` path) |
| `CLAUDE_STATUS_NOTE_LANGUAGE` | `ja` or `en`; the system language by default |
| `CLAUDE_STATUS_NOTE_DEBUG` | Set to `1` to write failures to the hook's error output |

## Behavior

- Does nothing inside Orca, so a conversation is not listed twice.
- A conversation's line disappears when the conversation ends.
- Never overwrites a file it did not write.
- Keeps the state of each conversation in `ai-status/.claude-sessions`. It never writes what was said.
- One hook run takes about 0.06 seconds, and hooks run on every tool call.

## Limits

- After you approve a tool, the dot stays 🔴 until that tool finishes. No hook reports the approval itself.
- Nothing stays running, so the line of a killed conversation remains until another conversation does something.
- Conversation names are read from an undocumented transcript format. If that fails, the note shows `project/branch`.
- "Finished" cannot tell completed work from a question asked in plain text.

## Development

The tests compare the output with the Orca version, so keep the whole `examples` folder.

```sh
node --test
claude plugin validate .
```
