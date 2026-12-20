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

namespace ScreenPinNotes.Services;

// Excel などからコピーしたタブ区切りテキストと Markdown テーブルの相互変換。
// クリップボード I/O は呼び出し側（StickyNoteWindow）が担当し、ここでは
// 文字列変換のみを行う。
public static class MarkdownTableClipboard
{
    public static bool TryTabularTextToMarkdownTable(
        string text,
        bool useFirstRowAsHeader,
        out string markdownTable)
    {
        markdownTable = "";
        var rows = ParseTabularText(text);
        if (rows.Count == 0 || rows.All(row => row.Count <= 1))
            return false;

        var columnCount = rows.Max(row => row.Count);
        if (columnCount < 2)
            return false;

        foreach (var row in rows)
        {
            while (row.Count < columnCount)
                row.Add("");
        }

        var lines = new List<string>
        {
            BuildMarkdownTableRow(useFirstRowAsHeader ? rows[0] : Enumerable.Repeat("", columnCount)),
            BuildMarkdownTableRow(Enumerable.Repeat("---", columnCount)),
        };
        lines.AddRange((useFirstRowAsHeader ? rows.Skip(1) : rows).Select(BuildMarkdownTableRow));

        markdownTable = string.Join('\n', lines);
        return true;
    }

    /// <summary>
    /// Splits tab-separated text (Excel's clipboard text) into rows of cells. Excel puts a cell that
    /// holds a line break or a tab in double quotes, doubling the quotes inside it, so a quoted
    /// cell is read up to its closing quote. A cell that only starts with a quote but is not
    /// closed right before a tab or a line end is taken as it is.
    /// </summary>
    public static List<List<string>> ParseTabularText(string text)
    {
        var normalized = text.Replace("\r\n", "\n").Replace("\r", "\n").TrimEnd('\n');
        var rows = new List<List<string>>();
        var cells = new List<string>();
        var pos = 0;
        while (true)
        {
            var cell = ReadTabularCell(normalized, ref pos);
            cells.Add(cell);
            if (pos < normalized.Length && normalized[pos] == '\t')
            {
                pos++;
                continue;
            }
            if (cells.Any(c => c.Length > 0))
                rows.Add(cells);
            cells = [];
            if (pos >= normalized.Length)
                break;
            pos++; // '\n'
        }
        return rows;
    }

    private static string ReadTabularCell(string text, ref int pos)
    {
        if (pos < text.Length && text[pos] == '"' && TryReadQuotedCell(text, pos, out var quoted, out var end))
        {
            pos = end;
            return quoted.Trim().Replace("\n", "<br>");
        }
        var stop = text.IndexOfAny(['\t', '\n'], pos);
        if (stop < 0) stop = text.Length;
        var cell = text[pos..stop];
        pos = stop;
        return cell.Trim();
    }

    private static bool TryReadQuotedCell(string text, int start, out string cell, out int end)
    {
        var builder = new System.Text.StringBuilder();
        for (var i = start + 1; i < text.Length; i++)
        {
            if (text[i] != '"')
            {
                builder.Append(text[i]);
                continue;
            }
            if (i + 1 < text.Length && text[i + 1] == '"')
            {
                builder.Append('"');
                i++;
                continue;
            }
            // The closing quote must end the cell; otherwise this was not a quoted cell.
            if (i + 1 == text.Length || text[i + 1] is '\t' or '\n')
            {
                cell = builder.ToString();
                end = i + 1;
                return true;
            }
            break;
        }
        cell = "";
        end = start;
        return false;
    }

    public static string BuildMarkdownTableRow(IEnumerable<string> cells)
        => "| " + string.Join(" | ", cells.Select(EscapeMarkdownTableCell)) + " |";

    public static string EscapeMarkdownTableCell(string text)
        => text.Replace("\\", "\\\\").Replace("|", "\\|").Replace("\r\n", "<br>").Replace("\r", "<br>").Replace("\n", "<br>");

    public static bool TryMarkdownTableToTabularText(string text, out string tabularText)
    {
        tabularText = "";
        var lines = text.Replace("\r\n", "\n").Replace("\r", "\n")
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();

        if (lines.Count < 2 ||
            !TrySplitMarkdownTableRow(lines[0], out var headers) ||
            !TrySplitMarkdownTableRow(lines[1], out var separator) ||
            !IsMarkdownTableSeparator(separator))
        {
            return false;
        }

        var rows = headers.All(cell => string.IsNullOrWhiteSpace(cell))
            ? new List<List<string>>()
            : new List<List<string>> { headers };
        foreach (var line in lines.Skip(2))
        {
            if (!TrySplitMarkdownTableRow(line, out var cells) || cells.Count != headers.Count)
                break;
            rows.Add(cells);
        }

        tabularText = string.Join("\r\n", rows.Select(row => string.Join("\t", row.Select(cell => QuoteTabularCell(UnescapeMarkdownTableCell(cell))))));
        return true;
    }

    public static bool TryCopyableTableTextToTabularText(string text, out string tabularText)
    {
        if (TryMarkdownTableToTabularText(text, out tabularText))
            return true;

        var rows = ParseTabularText(text);
        if (rows.Count == 0 || rows.All(row => row.Count <= 1))
        {
            tabularText = "";
            return false;
        }

        tabularText = string.Join("\r\n", rows.Select(row => string.Join("\t", row.Select(cell => QuoteTabularCell(cell.Replace("<br>", "\n", StringComparison.OrdinalIgnoreCase))))));
        return true;
    }

    private static string QuoteTabularCell(string cell)
        => cell.IndexOfAny(['\t', '\r', '\n', '"']) < 0
            ? cell : "\"" + cell.Replace("\"", "\"\"") + "\"";

    public static bool TrySplitMarkdownTableRow(string line, out List<string> cells)
    {
        cells = [];
        var trimmed = line.Trim();
        if (!trimmed.Contains('|'))
            return false;

        if (trimmed.StartsWith('|'))
            trimmed = trimmed[1..];
        if (EndsWithUnescapedPipe(trimmed))
            trimmed = trimmed[..^1];

        cells = SplitUnescapedPipes(trimmed).Select(cell => cell.Trim()).ToList();
        return cells.Count >= 2;
    }

    /// <summary>
    /// Whether the row ends in an outer "|" rather than an escaped "\|" belonging to the last cell
    /// (an odd number of backslashes before it escapes it).
    /// </summary>
    public static bool EndsWithUnescapedPipe(string text)
    {
        if (!text.EndsWith('|')) return false;
        var backslashes = 0;
        for (var i = text.Length - 2; i >= 0 && text[i] == '\\'; i--)
            backslashes++;
        return backslashes % 2 == 0;
    }

    public static List<string> SplitUnescapedPipes(string text)
    {
        var cells = new List<string>();
        var start = 0;
        var escaped = false;

        for (int i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (escaped)
            {
                escaped = false;
                continue;
            }

            if (ch == '\\')
            {
                escaped = true;
                continue;
            }

            if (ch == '|')
            {
                cells.Add(text[start..i]);
                start = i + 1;
            }
        }

        cells.Add(text[start..]);
        return cells;
    }

    public static bool IsMarkdownTableSeparator(IReadOnlyList<string> cells)
        => cells.Count >= 2 && cells.All(IsMarkdownTableSeparatorCell);

    public static bool IsMarkdownTableSeparatorCell(string cell)
    {
        var trimmed = cell.Trim();
        if (trimmed.StartsWith(":"))
            trimmed = trimmed[1..];
        if (trimmed.EndsWith(":"))
            trimmed = trimmed[..^1];

        return trimmed.Length >= 3 && trimmed.All(c => c == '-');
    }

    public static string UnescapeMarkdownTableCell(string text)
        => text.Replace("<br>", "\n", StringComparison.OrdinalIgnoreCase)
            .Replace("\\|", "|")
            .Replace("\\\\", "\\");
}
