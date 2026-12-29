# ScreenPinNotes

English | [日本語](README.ja.md)

[![license](https://img.shields.io/github/license/umineko73/ScreenPinNotes)](LICENSE)
[![platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4)](#get-started)
[![.NET](https://img.shields.io/badge/.NET-8-512BD4)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![version](https://img.shields.io/github/v/release/umineko73/ScreenPinNotes?label=version&color=2ea043)](https://github.com/umineko73/ScreenPinNotes/releases/latest)

Keep schedules, checklists, and photos on your desktop. ScreenPinNotes is a Windows sticky notes app with Markdown and image support. Notes autosave as local files.

[Download](https://github.com/umineko73/ScreenPinNotes/releases) · [User guide](docs/guide.md) · [Examples](#external-file-examples) · [Changelog](CHANGELOG.md)

## Notes that fit your desktop

Use colors and icons to tell notes apart, and pin the ones you need on top. Hide title bars, collapse notes to a single line, or adjust their opacity to fit your workspace.

### Light mode

A Markdown note, a checklist with attached files, photos, a draw.io diagram, and a live log in the English interface. Each note picks from 11 light and 11 dark colors regardless of the app theme, or a custom background and accent color. Switching the app between light and dark mode swaps every note to the paired color in the same palette column (custom colors are left alone).

![English light mode with a Markdown note, a checklist with attached files, photos, a draw.io diagram, collapsed notes, translucent notes, and a live log](docs/note_light_en.png)

### Dark mode

A darker palette for your desktop, including notes that display only an image. Notes switch to their paired dark colors, and a draw.io diagram with a transparent background sits on a light plate so the drawing stays readable. Change the theme and interface language in Settings.

![English dark mode showing the same notes in dark colors with light text, with the draw.io diagram on a light plate](docs/note_dark_en.png)

## Features

| Feature | What you can do |
| --- | --- |
| Markdown | Display headings, bold, italic, strikethrough, lists, quotes, code, tables, and links |
| Checklists | Toggle completion with a click, even in view mode |
| Images | Paste images or drop image files to save them, resize them, fit a note to its images, and copy them out as a picture or as a file |
| draw.io | Right-click a diagram PNG or a `.drawio` file to edit it in draw.io; saving redraws the picture in the note |
| Files | Drop a file that is not an image to place it as a chip with Explorer's own icon; click to open it. Hold Shift to link to it where it is instead of copying |
| Program launch prompt | Links and chips that point to programs, scripts, or shortcuts ask before opening, showing the file name and full path |
| Excel tables | Paste tables from Excel and copy Markdown tables back to Excel |
| Appearance | Choose colors, fonts, icons, opacity, corners, borders, and title bar visibility |
| Favorite icons | The icon picker opens as a single row of favorites (10 by default). The chevron at the end expands the full list, with tabs to jump between categories; choose **Edit favorites** there and click icons to add or remove them |
| Placement | Pin notes on top, collapse them, snap to screen edges or other notes, and save stacking order |
| Multiple monitors | Notes that a resolution change or an unplugged monitor would leave off-screen move to a monitor that can show them, and return to their own place once that layout is back |
| Reminders | Schedule once, daily, weekly (including chosen weeks of the month), or monthly (including the last day); the next time is shown on the note. Get reminded by a highlighted note, a Windows notification with the note text, a sound, or an alert with snooze, and choose whether hidden notes are announced too |
| Note list | Search notes, show or hide them, and manage stacking order and reminders |
| External files | Open `.md` / `.txt` / `.log` files as read-only notes that follow file changes (including logs a program keeps open while appending), with a configurable minimum refresh interval and a periodic check for shares that send no change notifications; `.log` files default to tail mode, showing only the last N lines as plain text and auto-scrolling to the newest line |
| Local storage | Markdown bodies and JSON settings, with zip backup export and import |

## External file examples

Open a `.md`, `.txt`, or `.log` file as a note, and the note updates whenever the file changes. Here are some ways to use that.

### Turn a note into a small status board

Have a script write a `.md` file, and the note shows the latest status. For example, colored dots can tell you whether an AI tool is waiting for your reply.

![A note showing the status of AI tools: folded to one line of colored dots, and open with one line per conversation](examples/ai-status-note/status-note-en.png)

| Example | What it shows |
| --- | --- |
| [AI Status Note](examples/ai-status-note/README.md) (prototype) | Status of Claude Code, Codex, GitHub Copilot CLI, and OpenCode conversations |
| [Orca Status Note](examples/orca-status-note/README.md) | Status of every AI agent running in Orca |

Build results, backup results, and anything else you can write to a `.md` file work the same way.

### Watch a log

Open a `.log` file, and the note shows the last lines as plain text and keeps scrolling to the newest one. Log levels such as `INFO`, `WARN`, and `ERROR` are colored. When new lines contain `ERROR` or `FATAL`, the note flashes red.

![A note following a backup log, with INFO in green, WARN in orange, and ERROR in red](docs/log-note.png)

For a log with another extension, such as `.txt`, turn on tail mode from the note's right-click menu. See the [user guide](docs/guide.md#tray-settings-and-external-files) for details.

## Get started

Windows 10 or later, x64. No installation needed.

1. Download a zip from [Releases](https://github.com/umineko73/ScreenPinNotes/releases) and extract it.
2. Launch `ScreenPinNotes.exe`.
3. Press `Ctrl+Alt+N` or right-click the tray icon to create a note and start typing. `Ctrl+Alt+Shift+N` turns the clipboard's text or image into a note.

| Package | Requirements |
| --- | --- |
| `ScreenPinNotes-x.y.z-win-x64.zip` | Runtime included; the usual choice |
| `ScreenPinNotes-x.y.z-win-x64-runtime.zip` | Requires .NET 8 Desktop Runtime |

## Everyday controls

| Action | Result |
| --- | --- |
| Double-click the body | Edit the Markdown source |
| `Ctrl+Enter` / `Esc` / `✓` | Save changes and finish editing |
| Drag the title bar or left-hand strip | Move the note |
| Double-click the title bar, or use the chevron (up / down) | Collapse or expand |
| Pin | Toggle always-on-top |
| Right-click the title, body, or image | Open actions for that area |
| `Ctrl` + mouse wheel | Resize body text, title text, or the image under the pointer |
| Click a checkbox | Toggle task completion |
| Open **Search and list notes** from the tray or a note's title menu | Search notes and manage their visibility |

The body and title autosave while editing. `Esc` keeps your changes. **Hide** keeps a note; **Delete** removes it.

See the [user guide](docs/guide.md) for all shortcuts, display modes, reminders, and settings. The app must be running to deliver reminders.

## Storage and backups

The default data folder is `%AppData%\ScreenPinNotes`.

```text
ScreenPinNotes/
├─ settings.json
└─ notes/<note-id>/
   ├─ meta.json     # Position, colors, reminders, etc.
   ├─ content.md    # Body
   ├─ assets/       # Images and dropped files
   └─ history/      # Text from before each edit (right-click to restore)
```

Use Settings to change the storage location or export and import zip backups. If a note folder already exists, choose to overwrite it (including attachments), rename the imported folder automatically to keep both notes, or skip it. You can also set the `SCREENPINNOTES_DATA` environment variable to use a separate data folder.

## Development

Use Windows and the .NET 8 SDK.

```powershell
git clone https://github.com/umineko73/ScreenPinNotes.git
cd ScreenPinNotes
dotnet build
dotnet run --project src
dotnet test
```

Build release zips with `powershell -ExecutionPolicy Bypass -File scripts/publish.ps1` (output: `artifacts/`). See the [localization instructions](docs/localization.md) to add translations.

## License

[GNU General Public License v3.0](LICENSE) · Copyright (C) 2026 umineko73
