# Changelog

## 0.2.23 (2026-12-29)

### What's new

- Reminders are calmer: a due note shifts to a deeper shade of its own color and keeps a light tint and a bell until you click it, instead of blinking orange.
- Notes show when their next reminder is due.
- Windows notifications include the beginning of the note's text, and clicking one opens that note. You can turn the text off under **Settings → Behavior**.
- **Notify for hidden notes too**: turn it off under **Settings → Behavior** to hold reminders of hidden notes until you show them.
- Open the note list and settings by right-clicking a note's title.
- The note list is now **Search and list notes...** in the menus, and you can type a search as soon as it opens.

### Fixes

- Earlier texts of a note are now tidied up when you exit while editing, and are kept if you set the number to 0 during an edit.

## 0.2.22 (2026-12-28)

### What's new

- **Restore earlier text**: right-click a note to go back to the text from before an edit. The newest three are kept per note; change the number (0 to 10) under **Settings → Behavior**.

### Fixes

- A note added with **+** from an external file note no longer gets the 🔗 icon.

## 0.2.21 (2026-12-28)

### What's new

- **Open with ScreenPinNotes** in the File Explorer right-click menu for `.md`, `.markdown`, `.txt`, and `.log` files. Turn it on under **Settings → Behavior** (off by default).
- The font picker shows each font in its own typeface and has a search box.
- A **Blend** note border color that matches the note.
- A cleaner look for Settings, the note list, dialogs, and menus. Right-click menus have icons and list only what you can use.
- Long lines wrap while editing. To scroll sideways instead, turn it off under **Settings → Behavior**.
- Checkboxes line up with the left edge of the text.
- Animations are smoother and turn off with the Windows **Animation effects** setting.

### Fixes

- Clicking again right after collapsing a note no longer hits a button by mistake.
- Dates are readable in the dark theme.

## 0.2.20 (2026-12-27)

### What's new

- Emoji in the note body, title, and single-line view now appear in color if they are among the icons you can pick for a note, such as 🔴🟡🟢, ✅, and 🔥. Other emoji, and emoji in inline code or while editing, stay black and white.
- Title bar buttons and hover buttons now appear after a short delay, so you are less likely to press one by mistake when grabbing a note. Change the delay under **Settings → Behavior → Delay before hover buttons appear (ms)**. The default is 500; set 0 to show them right away.

### Fixes

- Notes that show an external file no longer end with an extra blank line.
- Removed the empty line below horizontal rules (`---`).

### Examples

- Added a prototype [AI Status Note](examples/ai-status-note/README.md), which shows the status of Claude Code, Codex, GitHub Copilot CLI, and OpenCode conversations on a note.
- The [Orca status note](examples/orca-status-note/README.md) now leads with conversation names and shows statuses as colored dots.

## 0.2.19 (2026-12-23)

### What's new

- ScreenPinNotes now asks before opening programs, scripts, and shortcuts from note links and file chips. The prompt shows the file name and full path. **Cancel** is the default.
- Under **Settings → Behavior**, use **Register local file** and turn on **Skip prompts for registered files** to skip the prompt for specific files in your own notes. This option is off by default.
- Changed files require confirmation until you register them again. Shortcuts, network files, and links from external notes still prompt.

### Security

- Updated YamlDotNet to 18.1.2 to address [CVE-2026-142212](https://github.com/advisories/GHSA-r5w3-c3gf-w53h), which could cause the app to close unexpectedly when reading a malformed YAML header.

## Earlier versions

For 0.2.18 and earlier, see [Releases](https://github.com/umineko73/ScreenPinNotes/releases).
