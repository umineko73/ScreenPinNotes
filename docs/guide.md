# User guide

[English](guide.md) | [日本語](guide.ja.md)

[← README](../README.md)

## Display modes

Title bar visibility and collapse/expand are independent settings.

| Title bar | Expanded | Collapsed |
| --- | --- | --- |
| Visible | Title and body | Title only |
| Hidden | Body; hover buttons appear at the top right when you point at the note | First body line without Markdown formatting |

- Toggle the title bar with **Hide title bar** in the context menu.
- Pointing at a note with a hidden title bar shows the **hover buttons** at its top right: new note, pin, collapse/expand, and a handle for moving the note. On a note with an icon, the icon is the handle. They work on collapsed notes too.
- The title bar buttons and the hover buttons appear after a short delay, so you do not press one by mistake when grabbing the note. Change it under **Settings → Behavior → Delay before hover buttons appear (ms)** (500 by default, 0-5000; 0 shows them right away).
- A note holding nothing but an image drops its body padding so the picture reaches the note edges. **On an image-only note** in settings decides what happens to the spine there: *Beside the image* keeps a strip for it, *Over the image* draws it on top so the picture runs edge to edge, and *Hide the spine* leaves the note bare.
- A note with a hidden title bar carries a spine down its left side. Collapsed, it looks like any note showing only its title bar, so the spine tells them apart. **Hidden title bar marker** in settings turns it off, changes its width (1-12px), and picks how it sits: *Off the edge* keeps an even line in the gap between the edge and the body, with the same gap above and below it and between it and the text (0-12px away, 8px by default), while *Against the edge* restores the older look that hugs the edge and tapers where the corners are rounded. The body text is indented to clear the spine, so the two never crowd each other. Either way the spine doubles as a grab handle: hovering it shows a dotted grip in its middle, and dragging moves the note the same as dragging a title bar.
- Use `⮝` / `⮟` or double-click the title bar to collapse or expand.
- Image-only notes show their image path in single-line mode. Narrow notes retain the end, such as `…/photos/image.png`.
- An empty title falls back to the body. A title you enter takes priority.
- Editing shows Markdown source and an *Editing* label. The label moves above the horizontal scrollbar when it appears. Edit width and height are remembered separately from view mode.
- Long lines wrap to the note width while editing. Wrapping is only visual; no line breaks are added to the text. For wide tables, turn off **Wrap long lines to the note width** under **Settings → Behavior → Editing** to scroll sideways instead.
- While editing, the area below the last line is shaded slightly darker so you can see where the text ends. Text that fills the box leaves nothing to shade.
- Expanding a note temporarily brings it above pinned notes while you work with it. Switching to another window or collapsing the note ends this temporary raise without changing its pin setting.

## Mouse actions

| Action | Result |
| --- | --- |
| Double-click the body | Start editing |
| Drag the title bar | Move; snap to screen edges and other notes |
| Drag the handle (or icon) in the hover buttons | Move the note |
| Double-click the title bar | Collapse/expand; configurable as a single click |
| Drag an edge | Resize; collapsed notes resize horizontally only |
| Click a note | Bring it to the front, where it stays until you touch another note. The configured stacking order is left as it is |
| Right-click the title or body | Open the menu for that area |
| Click a link | Open it |
| Click a checklist checkbox | Toggle completion |
| Right-drag a scrollable body | Scroll the body |

## Modifier keys and shortcuts

While the app is running, **Ctrl+Alt+N** creates a new note from other apps, and **Ctrl+Alt+Shift+N** creates one from the clipboard's text, image, or copied image files (changed under New note from clipboard shortcut). In Settings, focus the New note shortcut field and press a key combination; it takes effect right away. The buttons next to the field restore the default or disable the shortcut. If another app has registered the combination, the previous shortcut remains active.

| Action | Result |
| --- | --- |
| `Ctrl` + drag | Move only the current display mode's position |
| `Alt` + drag | Move without snapping |
| `Ctrl+Alt` + drag | Move only the current mode, without snapping |
| `Ctrl` + wheel over the body | Change body font size |
| `Ctrl` + wheel over the title bar | Change title font size |
| `Ctrl` + wheel over an image | Resize the image |
| `Ctrl+Enter` / `Esc` / `✓` | Finish editing and keep changes |
| `Enter` while editing the title | Confirm the title |
| `Ctrl+Z` | Undo an edit |
| `Ctrl+Y` | Redo an undone edit |
| `Enter` on a list line while editing | Start the next item with the same marker (the next number, an unchecked box). On an empty item, outdent it or leave the list |
| `Tab` / `Shift+Tab` while editing | Indent / outdent a list line or all selected lines. On other lines, `Tab` types a tab character |
| `Ctrl+C` / `Ctrl+X` / `Ctrl+V` | Copy/cut/paste |
| `Alt+F4` / taskbar close | Hide the note |

Normal dragging links expanded and collapsed positions. Use **Align to collapsed position** to reconnect separated positions. While a note with separate positions is expanded, a gray placeholder marks where it collapses to: click it to collapse the note there, drag it to move only the collapsed position, or right-click it to align the positions. Hovering the placeholder outlines its note. Turn it off under **Settings → Collapsing**. Each mode remembers its own width. Snapping adjacent notes leaves a one-physical-pixel gap.

## Icons and toolbars

![A note in edit mode, showing the title bar buttons and the editing toolbar](toolbar-en.png)

| Symbol | Meaning or action |
| --- | --- |
| Plus | Create a note using this note's appearance |
| Pin | Toggle always-on-top |
| Chevron up / down | Collapse / expand |
| `🦊` and other icons | Identify a note |
| `🔗` | Linked to an external file |
| Padlock | Editing is locked |
| Link with a slash | Expanded and collapsed positions are separate |
| Clock and time | Reminder set, with its next time (only the clock when the note is narrow); hover anywhere on the note for its next time, repeat, and how it notifies |
| Text `−` / `＋` | Body font size (the number between shows the current size) |
| Title `−` / `＋` | Title and single-line font size |
| `Aa` / smiley / palette (mini toolbar) | Font / icon / color picker |
| Curved arrows left / right (editing toolbar) | Undo / redo |
| Round `✓` (bottom right of the note) | Finish editing; a round button outlined in the note's color. It stays in place while editing, opposite the "Editing" label, even when the toolbar hides |

The mini toolbar appears above context menus and below the note while editing. When there is no room below, such as near the taskbar, the editing toolbar appears above the note and stays within the screen's working area. The padlock, the slashed link and the clock are status indicators. Buttons and indicators are drawn as line icons; emoji are used only for the icons you choose for notes.

The editing toolbar's undo / redo buttons act on the body or title field you are editing. Autosaving preserves undo and redo history. Buttons are disabled when no corresponding history is available.

Icon and color palettes appear in front of notes. Click the same editing toolbar button again to close its palette. Clicking outside the palette or switching to another window also closes it.

## Context menus

![The body context menu, with the mini toolbar above it](context-menu-en.png)

| Location | Main actions |
| --- | --- |
| Title | Edit/copy title, stacking order, opacity, reconnect positions, open the note list or settings (in the body menu too while the title bar is hidden) |
| Body in view mode | Copy, go to or copy a link (on a link), copy Excel tables, fit the window to images |
| Body in edit mode | Cut/paste/select all, Markdown formatting, edit links, paste Excel tables |
| Image | The body menu gains image actions at the top (image size, fit the note to this image, detach or delete it). Everything else in the menu stays available |
| Shared by title and body | Hide title bar, opacity, reminders, edit lock, duplicate, hide, delete |

Use the mini toolbar for colors, fonts, and icons. The font list shows each name in its own typeface and can be filtered by name (`↑` `↓` to move, `Enter` to choose). Items you cannot use at the moment are not shown (for example, **Copy** with no text selected, or **Delete** while the note is locked).

**Duplicate note** creates a copy with the same body, appearance, and pasted images, slightly offset from the original. Reminders are not copied. **Hide** keeps the note; **Delete** removes it. After deleting, **Undo** appears at the bottom of the screen for 8 seconds and restores the note with its position, content, and images. Deleted notes stay in the `trash` folder of the storage folder for 7 days. Edit lock restricts body/title editing and deletion, while appearance, position, and checklist completion remain adjustable.

## Markdown, images, and Excel

| Type | Syntax or action |
| --- | --- |
| Headings | `# Heading` through `###### Heading` |
| Formatting | `**bold**`, `*italic*`, `~~strike~~`, `==highlight==` |
| Code | Enclose inline code with one backtick; blocks with three |
| Lists | `- item`, `1. item` (or `1) item`; numbering starts at the number you write), `- [ ] task`. Indent by two or more spaces or a tab to nest |
| Quotes and rules | `> quote` (consecutive lines form one quote, `>>` nests, and quotes can hold lists and headings), `---` |
| Indentation | Leading spaces, tabs, and full-width spaces indent the line, and wrapped lines stay aligned with the indent |
| Line breaks and paragraphs | Each line is shown on its own by default. Turn on **Join consecutive lines into one paragraph** under **Settings → Appearance → Markdown** to wrap lines up to the next blank line as one paragraph (Japanese text joins directly, words join with a space; end a line with two spaces or `\` to break it) |
| Tables | Pipe-separated Markdown tables, with column alignment |
| Links | `[label](URL)`, `[label][1]` with a separate `[1]: URL` line, or a plain URL |
| Images | `![alt](assets/image.png)`; append `{width=240}` to set width |

- Emoji in the body, the title, and the single-line view appear in color if they are among the icons you can pick for a note (🔴🟡🟢, ✅, 🔥 and so on). ☐ and 🎵, which are plain black drawings, other emoji, text being edited, and inline code stay monochrome.
- Selecting text while editing shows a formatting toolbar above it (cut, copy, bold, italic, strikethrough, highlight, inline code, bulleted and numbered lists, checklist, link, and clear formatting, which also removes the line's heading/list/quote marker). Right-click **Markdown formatting** offers the same plus headings and quotes. **Edit link** changes a link's label and URL.
- Pasted images are saved as PNGs in the note's `assets` folder. Local images render inline; web image URLs do not.
- Dropping files onto a note, or pasting files copied in Explorer, copies them into the note's `assets` folder in their original format. The original files stay where they were.
- Opening an executable, script, or shortcut from a link or file chip prompts you every time by default. Check the file name and full path. Choose **Run** only if you trust the file. **Cancel** is the default.
- Under **Settings → Behavior**, use **Register local file** and turn on **Skip prompts for registered files** (off by default). This applies only to your own notes. Register the file again after changes, or choose **Remove** to revoke the exception. Shared notes, external notes, network files and shortcuts still prompt.
- Files that are not images sit in the text as a small chip with the same icon Explorer shows, plus the file name. **Click** one to open it in its associated app (like a link, it does not start editing the body). Right-click a chip for **Open** and **Open with...**, which lets you pick the app, at the top of the menu.
- Hold **Shift** while dropping to link to the file where it is instead of copying it — better for documents you keep editing and for large files. Folders are always linked. A chip that points at the file where it lives carries the same shortcut arrow Explorer puts on a shortcut. Point at a chip to see which it is and where the file lives.
- A chip whose file is gone is shown with a line through its name.
- Copy an image from its context menu. **Copy image** hands over the picture itself, ready to paste into Word or a chat (transparency included), while **Copy image file** hands over the file, ready to paste into Explorer or attach to mail.
- Resize images between 20% and 200% using their context menu or `Ctrl` + wheel.
- A diagram drawn in draw.io (a PNG with the diagram embedded in it) gets **Edit in draw.io** at the top of its context menu. Saving in draw.io redraws the picture in the note straight away, with the note left open. Other images and chips are not watched by default (the new picture appears the next time the note is shown); set `"WatchReferencedFiles": true` in `settings.json` to watch them too. A chip holding a `.drawio` file offers the same item. draw.io is located automatically; set `DrawioPath` in `settings.json` if it is somewhere unusual. On a dark note, a diagram exported with a transparent background sits on a light plate so its dark lines and text stay readable (the diagram's colors are unchanged).
- Use the context menu to paste/copy Excel tables. Pasting images is also supported.
- Very large documents or deeply nested formatting fall back to source text without discarding content.

## Note list

![The note list window](note-list-en.png)

Choose **Search and list notes** from the tray or from the menu shown by right-clicking a note's title, and start typing to search. Each row starts with the note's color and icon, and the **Status** column shows marks for hidden, always on top, edit lock, reminder, and external file (hidden notes are drawn dimmed). Title, body excerpt, reminder, update time, and layer order are also listed. Hover a row to see an external file's path. The body column stretches with the window, and the reminder column is put away when the window is narrow (hover the status marks to read the time). The list updates on its own when notes change.

Above the list are **Show, Hide, layer moves, and Delete**. Reminder and external-file actions are in the **...** button and the row's context menu. **New note** and **Open external file** sit at the top right. Press Delete to delete the selected note and Enter to show it.

- **Search**: choose plain text, wildcard (`*` for any sequence, `?` for one character), or regular expression. Searches ignore case. Invalid or excessively slow patterns show an error.
- **History**: Enter or leaving the search field saves the query. The latest 30 entries persist across restarts and can be selected from the field's dropdown. The search box's × button or Esc clears the query while keeping history.
- **Multiple selection**: Ctrl/Shift-click notes, then use **Show / Hide** for the entire selection. Deletion, reminders, and other individual actions operate on one note at a time.
- **Layers**: higher rows appear in front. Use **Bring to front, Move up, Move down, Send to back**. The order persists across restarts and includes hidden notes. Always-on-top notes form a separate group above normal notes.
- **Sorting**: click a column header, then click again to reverse direction (▲/▼). This sorts only the list, leaving the actual stacking order intact. Click **Z-order** to return to layer order. Layer movement is available in layer order with search cleared (the buttons' tooltip says why when they are disabled).

## Reminders

![The reminder editor](reminder-en.png)

Configure a reminder from a note's context menu or the **Note list**. Choose a date from the calendar. The editor appears above pinned notes. **Current setting** at the top of the editor states whether the note has a reminder right now, and when it does, its next time, repeat, and how it notifies - the date and time fields start filled in, so they alone do not tell you.

**+5 min, +10 min, +1 hour** add to the date and time entered, including repeated clicks and crossing midnight. If that time is already in the past they add from now, so **+10 min** alone means ten minutes from now. **Now** sets the current time and **Round to :00** keeps the date and hour. Choose a future time before saving.

| Repeat | Schedule |
| --- | --- |
| Once | Date and time |
| Daily | Start date and daily time |
| Weekly | Start date, time, one or more weekdays, and optionally the 1st–5th weeks (e.g. 1st and 3rd for every other week); a week is the weekday's occurrence in the month |
| Monthly | Start date, time, and day 1–31 or **Last day**; shorter months use their last day |

A Windows notification shows the note's title, the time, and the beginning of its text. To keep the text private, turn off **Settings → Behavior → Show the note text in Windows notifications**. Simultaneous reminders share a notification that lists only times and titles. Optionally enable the alert window, shown in the note's color and icon, with 5-, 15-, or 60-minute snooze, **Open note**, and **Done**. Snoozing preserves the recurring time.

Reminders of hidden notes are delivered too. With **Settings → Behavior → Notify for hidden notes too** off, a reminder that comes due while its note is hidden waits until you show the note. Notes that are only out of sight after hiding all notes or starting without showing them are still announced.

**Highlight the note** is enabled by default. It shows hidden notes and softly shifts the background toward the note's own accent color three times, then stops moving and leaves a light tint, a thin edge, and a bell with the time. The reminder note comes in front of other apps' windows; turn this off under **Settings → Behavior → Reminders**. Other notes stay where they are. Clicking, typing, or hiding the note clears it. Windows notifications, snooze alerts, the highlight, and a sound can be combined, or used alone. Clicking the Windows notification brings that note to the front (or opens the note list when several are due at once).

**Repeat a sound for 30 seconds** is on by default for new reminders. Pick the sound under **Settings → Behavior → Reminder sound** from the Windows sounds (the .wav files in `C:\Windows\Media`), and use **Play** to hear it.

Change how long the sound lasts under **Settings → Behavior → Sound length (seconds)** (30 by default, 1-600). Clicking the note or pressing a key stops it right away and clears the highlight. When the alert window is shown, closing it does the same.

Turning off **Animation effects** in Windows (**Settings → Accessibility → Visual effects**) also turns off motion in the app, such as collapsing notes and opening menus. Reminders then start with the tint, edge, and bell, and update notices stay lit for the same length of time instead of flashing.

The app must be running in the tray. Missed reminders are delivered once on restart or resume. Windows notification settings control the notification banner and its own sound.

## Tray, settings, and external files

![The tray icon menu](tray-menu-en.png)

| Feature | Purpose |
| --- | --- |
| Tray left-click | Toggle all notes or create a new note, as selected in settings |
| Tray right-click | Create notes, search and list notes, hidden notes, settings, exit |
| Note list | Search titles, bodies, external paths, and more; manage visibility, reminders, and deletion |
| Hidden notes | Restore individually hidden notes; Show all does not restore them |
| Settings | New-note defaults, theme, language, note appearance, startup (including starting with notes hidden in the tray), taskbar/tray behavior, external file refresh/tail behavior, and storage |
| Open external file as note | Display `.md` / `.txt` / `.log` read-only and follow file changes (minimum refresh interval and periodic check interval configurable in Settings; the periodic check also catches changes on network shares that send no change notifications) |
| Open from File Explorer | Turn on **Show "Open with ScreenPinNotes" in the File Explorer menu** under **Settings > Behavior** (off by default) to open `.md` / `.markdown` / `.txt` / `.log` files as external notes from their right-click menu. If a note for the file already exists, it is brought to the front. On Windows 11 the item is under **Show more options**. Turn it off before deleting the app |
| New note from clipboard | Create a note from the clipboard's text, image, or copied image files (images are copied into the note) |

![The settings window](settings-en.png)

**Settings > Appearance** collects how notes look. **Color palette** picks the set of colors in the note color picker: *Sticky* (tinted paper), *Modern* (near-white with a vivid spine), or *Soft* (off-white with muted tones); notes already painted keep their colors. Also there: corner radius (0-16px, 8px by default), border color (none by default; gray, the note's own color and *Blend*, a faint translucent black that lets what is behind the note show through (buttons outlined on hover use it too), are also available), icon color (color or monochrome), and the hidden title bar marker. Changes reach open notes right away.

The default *None* leaves a pale note with almost no visible edge over a white background. Set the border color to gray, the note's own color or *Blend* to keep one.

Updating from 0.2.0 or earlier changes how notes look on first launch: rounded corners and a gray frame become square corners and no border. For the old look, set corner radius to 6 and border color to gray in **Settings > Appearance**.

Settings save immediately, including shortcuts, which switch as soon as you press the keys. Theme offers Light, Dark, and **Use system setting**, which follows the Windows color setting as it changes. New-note defaults apply to tray- and shortcut-created notes; `＋` on a note copies its appearance.

External notes show `🔗`, and their title bar shows the time the content was last refreshed so you can tell at a glance whether it's current. Hovering the icon or title shows that changes appear automatically, the file path, and the last update time. Their menu can open the file or folder, toggle tail mode, or convert the content into an editable note. Deleting the note or changing image display sizes does not modify the original file.

For ideas, see [External file examples](../README.md#external-file-examples), such as turning a note into a small status board or watching a log.

Outside of tail mode, an auto-refresh keeps your scroll position and text cursor in place as much as possible instead of jumping back to the top.

External references outside tail mode, including images and file chips, use FileSystemWatcher notifications only, without polling or checking which apps hold the file open. Referenced images refresh on save regardless of whether the editor was launched from the note. Consecutive image notifications are combined before redrawing.

In tail mode, Windows may not report changes while the writing program keeps the file open, as loggers usually do. The note therefore also checks the file's size and modification time every second. It stops checking after a minute without changes and starts again when Windows reports a change, or when you point at or click the note. Before it stops, though, it asks Windows whether a program still has that file open. If one does — which is exactly when change reports go missing — it keeps checking even while nothing changes, and goes back to stopping on time once the program closes the file. While it is checking, a small dot at the right end of the title fades with each check, and the tooltip says *Checking for changes*. The interval and the idle time can be changed with `ExternalFile.PollIntervalMs` and `ExternalFile.PollStopAfterMs` in `settings.json`. Set `ExternalFile.PollWhileWriterHoldsOpen` to `false` to stop on time even for a file a program keeps open.

In tail mode, log levels are colored (case-insensitive): green for `TRACE`, `DEBUG`, `INFO`, `VERBOSE` and `NOTICE`; orange for `WARN` and `WARNING`; red for `ERROR`, `FATAL`, `CRITICAL`, `SEVERE`, `PANIC`, `ALERT` and `EMERG`. Three-letter forms such as `TRC`, `DBG`, `INF`, `WRN`, `ERR` and `FTL` are recognized too, as are outputs like `trce`, `dbug`, `fail` and `crit` (single-letter markers are not, since they cannot be told apart from ordinary text). Only the first level word on each line is colored. Numbers are shown in blue so timestamps and counts are easy to pick out; values joined by separators, such as `2026-09-15`, `09:12:03.221` and `16/16`, stay in one piece.

When the file content actually changes, the note's border pulses light blue once. If the lines that just arrived contain `ERROR` or `FATAL`, the border turns red and the note's background pulses twice, shifting a quarter of the way from its own color toward red (the text itself is not covered). It stays quiet while you are working in that note, since you can already see the update, and a save that leaves the content identical triggers neither a reload nor a pulse.

Tail mode shows only the last lines of the file (line count configurable in Settings) as plain text, and always scrolls to the newest line as the file grows — useful for watching logs. `.log` files use tail mode by default; toggle it from the external file menu on any external note. While tailing, the title bar shows `⏬` on the right; hover it to see how many lines are displayed.

## Storage and backups

The body and title autosave during editing. By default, changes save about 0.8 seconds after typing pauses, or about every 5 seconds while typing continuously. Finishing editing also saves pending changes; `Esc` does not discard edits.

If you edit a note by mistake, right-click it, choose **Restore earlier text**, and pick the text from before an edit by its date and time.

- Each edit keeps one copy of the text from before it started. The newest three are kept per note; change the number under **Settings → Behavior → Earlier texts to keep per note** (0 to 10; 0 keeps no new ones). Lowering the number removes the extra copies after the next edit of each note; 0 leaves the existing ones, which you can still restore.
- The current text is kept before restoring, so you can go back if you picked the wrong one.
- Only the text is kept. Clicking a checkbox or resizing an image does not add a copy, and deleted image files do not come back.
- The copies are Markdown files in the note's `history` folder, so you can also open them directly.

Default location: `%AppData%\ScreenPinNotes`.

```text
ScreenPinNotes/
├─ settings.json
├─ logs/app.log
└─ notes/<note-id>/
   ├─ meta.json     # Position, color, reminders, etc.
   ├─ content.md    # Body
   ├─ assets/       # Images
   └─ history/      # Text from before each edit
```

Use **Settings** to change storage or export/import zip backups. Imports add notes without overwriting existing ones. The default body limit is 1 MB.

Set `SCREENPINNOTES_DATA` to run with a separate data directory. Close the app before manually editing `settings.json`.

To investigate a problem that only happens on one PC, set `"EnableDiagnosticTrace": true` in `settings.json` (or the environment variable `SCREENPINNOTES_TRACE=1`) and restart the app. Resizing, folding, and the related Windows messages are written to `logs\trace.log` in the data directory, together with display and mouse settings. Note titles and contents are not recorded. Turn it off again when done.

## Development and license

Use Windows and the .NET 8 SDK.

```powershell
git clone https://github.com/umineko73/ScreenPinNotes.git
cd ScreenPinNotes
dotnet build
dotnet run --project src
dotnet test
```

Build release zips with `powershell -ExecutionPolicy Bypass -File scripts/publish.ps1` (output: `artifacts/`). See [localization instructions](localization.md) for translations.

[GNU General Public License v3.0](../LICENSE) · Copyright (C) 2026 umineko73
