# Status Note: AI agent status on a sticky note

[日本語](README.ja.md)

An example of what a ScreenPinNotes external-file note can do. This [Orca](https://github.com/stablyai/orca) plugin writes the status of every agent running in Orca to one Markdown file. Open that file as a note, fold it, and one line tells you whether an agent needs you:

![The status note in ScreenPinNotes: folded to one line of colored dots, and open with one line per conversation](status-note-en.png)

Folded at the top, open below. The file itself looks like this:

```text
🔴🟢🟢
---
🔴 ==**Update the user guide**== | Needs you | Claude | 14:32
🟢 **Fix the export test** | Codex
🟢 **Review the settings screen** | Claude
```

The dots mean: 🔴 needs you, 🟡 finished, 🟢 working, ⚪ unknown. Only conversations that need you are highlighted. The time is when a conversation started needing you or finished. They appear in color in ScreenPinNotes 0.2.20 and later, which color emoji in the note body; earlier versions show them in black and white.

ScreenPinNotes needs no special support for this: it shows any `.md` file and follows its changes. A build script or a backup job that writes a `.md` file works the same way.

## Set up

You need Orca with plugins turned on (Settings → Plugins).

1. In this folder, run `orca plugin dev load .`. Orca lists the access the plugin asks for and prints a command to approve it.
2. In the ScreenPinNotes tray menu, open `ai-status\orca.md` in your home folder as an external file.
3. Right-click the note, hide its title bar, and fold it.

## What it does

- Runs while Orca runs. It rewrites the file only when a status or a conversation name changes.
- Shows the same first line in Orca's status bar.
- Sends nothing to agents and makes no network requests.
- Never overwrites a file it did not write.
- `Finished` means the agent stopped talking. It may have completed the work or asked you a question in text.
- Conversation names appear in the note. A conversation with no name, or only a product name such as "Claude Code", shows its project and workspace instead (for example `my-app/main`). Mind this when sharing your screen or a screenshot.

The output file, the language, and how long finished agents stay listed can be changed in Orca's settings for the plugin.

## Access

The plugin runs its own code with your user account's access, which it uses to write the file. It also reads your workspaces and agent status, and its own settings. Read `src/` before approving it: it is short.

## Develop

```sh
orca plugin types .
orca plugin validate .
orca plugin test .
npx -p typescript tsc -p . --noEmit
```
