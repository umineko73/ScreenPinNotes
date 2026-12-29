# Usage Help

This note has editing locked. The body text and title text are protected, but checkboxes, display sizes, position, color, and similar view settings can still be adjusted.

## New notes

Use `Ctrl+Alt+N`, the tray, or `＋` on a note to create a note ready for typing. Change or disable the shortcut in Settings.

## Basics

- Double-click the body: switch to edit mode
- `Esc`: return to view mode
- Double-click the title bar: collapsed view / expanded view
- Drag the title bar: move the note
- Click a link: open it
- In edit mode, use `Ctrl + click` to open a link
- Opening a program, script, or shortcut from a link or file asks first. Choose **Run** only if you trust the file
- To skip the prompt for specific files, use **Settings > Behavior > Skip prompts for registered files** (off by default) and **Register local file**. This works only in your own notes; register a file again if it changes
- Right-drag in a body pane with scrollbars: scroll the pane

## Toolbars

A mini toolbar appears above the context menu: "Text − +" changes the body text size, "Title − +" changes the title size, `Aa` opens fonts, the face button opens icons, and the palette button opens colors. There are no separate Change color / Change icon menu items.

During editing, the same toolbar appears below the note with a round `✓` to finish editing. `Ctrl+Enter` or `Esc` also returns to view mode; these actions do not discard edits. The toolbar follows movement and resizing and hides while the link editor is open.

## Editing size

The first edit uses the normal note size. Resizing during editing remembers a separate width and height for that note. Finishing restores the normal size; the next edit restores the editing size. Position is shared with normal view and adjusted if necessary to keep the window on screen. Collapsed width remains separate.

## Colors, icons, and fonts

- The palette has 11 light and 11 dark colors, and each keeps its look in either app mode. When you switch the app between light and dark mode, notes change to the paired color in the same palette column (light to dark, dark to light). Custom colors stay as they are.
- The icon picker opens as one row of favorite icons (10 by default). The chevron at its end expands every icon, grouped as below, with tabs to jump between groups; **Edit favorites** there adds or removes icons from that row.
- Icons are grouped into colors/shapes, urgency/priority, status/progress, notes/documents, ideas/research, schedule/communication, work/development, daily life, and animals. Choices include 🔥, colored circles/squares, and 19 animals. 🔗 is reserved for external-file status; use 🌐 for Web notes.
- Installed fonts use Japanese display names when available. Confirmed symbol-only fonts are excluded; unknown fonts remain available. Names load on first opening, with a retry action on failure.
- Up to five frequently used fonts appear at the top with `★`. Selection counts are shared across notes and survive restarts.

## Markdown input assistance

While editing, selecting text shows a small toolbar above it: cut, copy, bold, italic, strikethrough, highlight, inline code, bulleted/numbered lists, checklist, link, and Tₓ to clear formatting (inline marks, links, and the line's heading/list/quote marker). Right-click **Markdown formatting** for the same plus headings 1–3 and quotes. Line formatting applies to whole affected lines. With no selection, inline formatting places the caret between markers. Reapplying the matching supported format removes it. Use `Ctrl+Z` to undo.

Place the caret inside an existing link and choose **Edit link...** to edit its display text and URL separately. The URL wraps and the dialog can be resized. **Markdown formatting > Insert / edit link...** also creates new links.

The helper does not validate or repair every possible Markdown combination. Rendering failures fall back to source text. Deep nesting (16 levels), long inline text (over 8,192 characters), and large documents (over 131,072 characters or 2,000 newline characters) limit parsing and display source text without deleting the content.

## Mouse Wheel

- **Body**: `Ctrl + wheel` changes the body font size
- **Title bar**: `Ctrl + wheel` changes the title font size
- **Image**: `Ctrl + wheel` changes the image display size

## Moving and Snapping

![Expanded view vs. collapsed view appearance](assets/window-position-guide.png)

Left: expanded view (body text visible). Right: collapsed view (only the title bar remains). Each view's position can be adjusted independently with the actions below.

- Normal drag: keep collapsed view and expanded view positions synchronized
- `Ctrl + drag`: adjust only the current view
- `Alt + drag`: disable snapping
- `Ctrl + Alt + drag`: adjust only the current view without snapping
- Notes with separated collapsed view and expanded view positions show `⛓️‍💥` in the title bar
- A setting can restore single-click switching

## Title Context Menu

- Edit title
- Change stacking order
- Change opacity
- Align to collapsed position
- Set / clear a reminder
- For external-file notes, open the file / open its folder / convert to an editable note
- Lock editing
- Hide
- Delete note (keep original file for external-file notes)

While editing is locked, the title text cannot be edited and the note cannot be deleted.

## Body Context Menu

- Cut / copy / paste
- Paste as Markdown link
- Paste / copy Excel tables
- Go to link / Copy link (when right-clicking a link)
- Convert to Markdown link
- Resize note to fit images
- Set / clear a reminder
- Restore earlier text (from before an edit; the current text is kept too)
- External-file actions for external-file notes
- Lock editing
- Hide
- Delete note (keep original file for external-file notes)

While editing is locked, text input, paste, link conversion, image insertion, and image removal are disabled.

## External-File Notes

- Use "Open external file as note..." from the tray menu to show a `.md` / `.txt` file as a read-only note
- Use "Search and list notes..." from the tray menu to search titles, body text, and external file paths
- External-file notes show `🔗` at the left of the title bar; hover the title or `🔗` to see the file path
- Notes reload when the external file changes
- Image size changes in external-file notes are saved as note-local display settings; the original file is not modified
- "Convert to editable note" keeps the content in the note and stops following the external file. The original file is kept
- "Delete note (keep original file)" deletes only the note, leaving the original file intact

## Note list

Choose **Search and list notes** from the tray. Columns show layer order, pin status, visibility, edit lock, title, body excerpt, reminder, update time, and external path.

- **Search**: choose plain text, wildcard (`*` for any sequence, `?` for one character), or regular expression. Searches ignore case. Invalid or excessively slow patterns show an error.
- **History**: Enter or leaving the search field saves the query. The latest 30 entries persist across restarts and can be selected from the field's dropdown. **Clear search** clears the query while keeping history.
- **Multiple selection**: Ctrl/Shift-click notes, then use **Show / Hide** for the entire selection. Deletion, reminders, and other individual actions operate on one note at a time.
- **Layers**: higher rows appear in front. Use **Bring to front, Move up, Move down, Send to back**. The order persists across restarts and includes hidden notes. Always-on-top notes form a separate group above normal notes.
- **Sorting**: click a column header, then click again to reverse direction (▲/▼). This sorts only the list, leaving the actual stacking order intact. Click **Z-order** to return to layer order. Layer movement is available in layer order with search cleared.

## Reminders

Configure a reminder from a note's context menu or the **Note list**. Choose a date from the calendar. The editor appears above pinned notes.

**+5 min, +10 min, +1 hour** add to the date and time entered, including repeated clicks and crossing midnight. If that time is already in the past they add from now, so **+10 min** alone means ten minutes from now. **Now** sets the current time and **Round to :00** keeps the date and hour. Choose a future time before saving.

- **Once**: Date and time
- **Daily**: Start date and daily time
- **Weekly**: Start date, time, one or more weekdays, and optionally the 1st–5th weeks (e.g. 1st and 3rd for every other week); a week is the weekday's occurrence in the month
- **Monthly**: Start date, time, and day 1–31 or **Last day**; shorter months use their last day

Once set, the next time appears beside the clock mark in the title bar (only the time for today). On a note too narrow to fit the title, only the mark is shown.

Combine any of these four ways to be reminded, or use just one.

- **Windows notification**: Shows the note's title, the time, and the beginning of its text. Click it to bring that note to the front. Simultaneous reminders are listed by time and title, and clicking opens the note list
- **Alert window**: Shown in the note's color and icon, with 5-, 15-, or 60-minute snooze, **Open note**, and **Done**. Snoozing preserves the recurring time
- **Highlight the note** (on by default): Softly shifts the background toward the note's own accent color three times, then leaves a light tint, a thin edge, and a bell with the time. It shows hidden notes. Clicking, typing, or hiding the note clears it
- **Sound** (on by default): Repeats a Windows sound for 30 seconds. Clicking the note stops it

Under **Settings → Behavior** you can change:

- **Notify for hidden notes too**: When off, a reminder that comes due while its note is hidden waits until you show the note
- **Show the note text in Windows notifications**: Turn it off to keep the text private
- Whether the reminder note comes in front of other apps, the reminder sound, and the sound length

The app must be running in the tray. Missed reminders are delivered once on restart or resume. Windows notification settings control banners and sound.


## Title Bar Buttons

- **+**: Add a note using this note's color, icon, and font
- **📌**: Always on top
- **Up / Down**: Collapsed view / Expanded view
- **🔒**: Shows that editing is locked
- **⛓️‍💥**: Shows that collapsed view and expanded view positions are separated
- **🔗**: Shows an external-file note
- Clock mark: Shows that a reminder is set, with the next time beside it
- Bell mark: Shows that a reminder was delivered. Click the note to clear it

The lock is only a status indicator. It is not clickable, so it does not interfere with dragging or switching collapsed/expanded view.

## Tray Icon

- Left-click: show / hide all notes, or create a note (configurable in Settings)
- Right-click: show hidden notes, create a note, open an external-file note, open the note list, open settings, exit
- Settings: storage folder, export, import, language, dark mode, and more

## Storage and Backup

- Data folder: `%APPDATA%\ScreenPinNotes`
- Each note is stored under `notes` with `meta.json`, `content.md`, and `assets`
- "Export notes..." creates a zip backup
- "Import notes..." lets you overwrite an existing folder, automatically rename the imported folder to keep both notes, or skip it
