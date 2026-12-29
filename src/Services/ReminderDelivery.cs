// ScreenPinNotes - a desktop sticky notes app for Windows 11
// Copyright (C) 2026 umineko73
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, version 3 of the License.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System.Text.RegularExpressions;
using ScreenPinNotes.Models;

namespace ScreenPinNotes.Services;

/// <summary>通知対象の選択、繰り返し日時の更新、モーダル表示中の再入を管理する。</summary>
public sealed partial class ReminderDelivery
{
    private readonly HashSet<string> _activeNoteIds = [];

    public bool IsDue(StickyNote note, DateTime now) =>
        note.Reminder?.NextAt is DateTime nextAt && nextAt <= now && !_activeNoteIds.Contains(note.Id);

    public void Deliver(StickyNote note, DateTime dueAt, DateTime now, Action<ReminderSettings> present)
    {
        if (!_activeNoteIds.Add(note.Id)) return;
        try
        {
            var reminder = note.Reminder ??= new ReminderSettings();
            reminder.LastTriggeredAt = now;
            note.UpdatedAt = now;
            reminder.TimeOfDay ??= dueAt.TimeOfDay;
            reminder.NextAt = ReminderSchedule.Next(reminder, now);
            present(reminder);
        }
        finally
        {
            _activeNoteIds.Remove(note.Id);
        }
    }

    public static string FormatNotification(IEnumerable<(DateTime? NextAt, string Title)> reminders)
        => Shorten(string.Join("\n", reminders.Select(r => $"{r.NextAt:HH:mm}  {r.Title}")), MaxTextLength);

    // Windows の通知（NOTIFYICONDATA）は見出し63文字、本文255文字まで。
    private const int MaxTitleLength = 60, MaxTextLength = 240;
    /// <summary>通知に出るのは最初の数行だけなので、長い本文は先頭だけを見る。</summary>
    private const int BodyCharsRead = 1000;
    private const int LogLines = 4;

    /// <summary>1件のリマインダーの通知。見出しは付箋のタイトル、本文は時刻と付箋の本文の先頭。</summary>
    public static (string Title, string Text) FormatNotificationWithBody(StickyNote note, string displayTitle)
    {
        var title = PlainText(displayTitle);
        IEnumerable<string> lines;
        if (note.ExternalTailMode)
            lines = note.Content.TrimEnd().Split('\n').TakeLast(LogLines).Select(l => l.Trim());   // ログは新しい行が大事
        else
        {
            var body = note.Content.Length > BodyCharsRead ? note.Content[..BodyCharsRead] : note.Content;
            lines = PlainText(body).Split('\n');
            // タイトルが空の付箋は本文の1行目が見出しになる。同じ行を2度出さない。
            if (lines.First() == title) lines = lines.Skip(1);
        }
        var text = string.Join("\n", lines.Where(l => l.Length > 0).Prepend($"{note.Reminder?.NextAt:HH:mm}"));
        return (Shorten(title.Replace('\n', ' '), MaxTitleLength), Shorten(text, MaxTextLength));
    }

    /// <summary>通知は Markdown を描けないので、印を外して読める文字だけにする。空行と区切りは除く。</summary>
    internal static string PlainText(string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n')
            .Select(line => ImagePattern().Replace(line, "$1$2").Trim())
            .Where(line => line.Length > 0 && !DecorationPattern().IsMatch(line))
            .Select(line =>
            {
                var task = TaskPattern().Match(line);
                if (task.Success) return (task.Groups[1].Value == " " ? "☐ " : "☑ ") + Clear(line[task.Length..]);
                if (line.Length > 1 && line[0] == '|' && line[^1] == '|')
                    return string.Join("  ", line[1..^1].Split('|').Select(cell => Clear(cell.Trim())));
                return Clear(line);
            });
        return string.Join("\n", lines);

        static string Clear(string line) => MarkdownFormatting.Clear(line, 0, line.Length).Replacement.Trim();
    }

    [GeneratedRegex(@"!\[\[([^\]|]*)[^\]]*\]\]|!\[([^\]]*)\]\((?:<[^>]*>|[^)]*)\)(?:\{[^}]*\})?")]
    private static partial Regex ImagePattern();

    /// <summary>コードの囲み・水平線・表の区切り。</summary>
    [GeneratedRegex(@"^(?:```.*|~~~.*|(?:[-*_]\s*){3,}|\|?[\s:|-]*-[\s:|-]*\|[\s:|-]*)$")]
    private static partial Regex DecorationPattern();

    [GeneratedRegex(@"^(?:[-*+]|\d+[.)])\s+\[([ xX])\]\s+")]
    private static partial Regex TaskPattern();

    private static string Shorten(string text, int max)
    {
        if (text.Length <= max) return text;
        var cut = max - 3;
        if (char.IsHighSurrogate(text[cut - 1])) cut--;
        return text[..cut] + "…";
    }
}
