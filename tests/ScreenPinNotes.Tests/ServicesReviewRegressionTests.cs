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

using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows.Documents;
using ScreenPinNotes.Models;
using ScreenPinNotes.Services;

namespace ScreenPinNotes.Tests;

/// <summary>
/// Regressions for defects found by the 2026-11-24 review of src/Services and src/Models
/// (storage, export/import, Markdown parsing, external tail reading).
/// </summary>
public sealed class ServicesReviewRegressionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ScreenPinNotesTests", Guid.NewGuid().ToString("N"));
    private readonly StorageService _storage;

    public ServicesReviewRegressionTests()
    {
        Directory.CreateDirectory(_root);
        _storage = new StorageService(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string NotePath(string id, string file) => Path.Combine(_root, "notes", id, file);

    [Fact]
    public void ExportMissingNotesFolderDoesNotOverwriteBackup()
    {
        var backup = Path.Combine(_root, "backup.zip");
        File.WriteAllText(backup, "previous backup");
        var storage = new StorageService(Path.Combine(_root, "missing"));
        Assert.Throws<DirectoryNotFoundException>(() => storage.ExportNotesToZip(backup));
        Assert.Equal("previous backup", File.ReadAllText(backup));
    }

    // ─── Storage: export / import ───────────────────────────────

    [Fact]
    public void Export_WhenANoteCannotBeRead_KeepsThePreviousBackup()
    {
        var note = new StickyNote { Content = "body" };
        _storage.Save([note]);
        var zip = Path.Combine(_root, "out", "backup.zip");
        _storage.ExportNotesToZip(zip);

        using (new FileStream(NotePath(note.Id, "content.md"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsAny<IOException>(() => _storage.ExportNotesToZip(zip));

        using var archive = ZipFile.OpenRead(zip);
        Assert.Contains(archive.Entries, entry => entry.FullName == $"notes/{note.Id}/content.md");
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(zip)!, "*.tmp"));
    }

    [Fact]
    public void Export_LeavesOutLeftoverImportWorkFolders()
    {
        var note = new StickyNote { Content = "current" };
        _storage.Save([note]);
        var leftover = Path.Combine(_root, "notes", ".backup-abc");
        Directory.CreateDirectory(leftover);
        File.WriteAllText(Path.Combine(leftover, "content.md"), "stale");
        var zip = Path.Combine(_root, "export.zip");

        _storage.ExportNotesToZip(zip);

        using var archive = ZipFile.OpenRead(zip);
        Assert.DoesNotContain(archive.Entries, entry => entry.FullName.Contains(".backup-", StringComparison.Ordinal));
        Assert.Contains(archive.Entries, entry => entry.FullName == $"notes/{note.Id}/content.md");
    }

    [Fact]
    public void Import_NoteWithoutBody_DoesNotOverwriteAnExistingNote()
    {
        var existing = new StickyNote { Id = "a", Content = "keep" };
        _storage.Save([existing]);
        var zip = Path.Combine(_root, "partial.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(archive.CreateEntry("notes/a/meta.json").Open()))
            writer.Write("{\"Id\":\"a\",\"Title\":\"incoming\"}");

        var result = _storage.ImportNotesFromZip(zip, _ => StorageService.ImportConflictAction.Overwrite);

        Assert.Equal(0, result.ImportedCount);
        Assert.Equal(1, result.SkippedCount);
        Assert.Equal("keep", Assert.Single(new StorageService(_root).Load()).Content);
    }

    [Fact]
    public void Import_CountsUnreadableNotesAsSkipped()
    {
        var zip = Path.Combine(_root, "broken.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            void Add(string name, string text)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                writer.Write(text);
            }
            Add("notes/good/meta.json", "{\"Id\":\"good\"}");
            Add("notes/good/content.md", "ok");
            Add("notes/bad/meta.json", "{");
            Add("notes/bad/content.md", "lost");
        }

        var result = _storage.ImportNotesFromZip(zip);

        Assert.Equal(1, result.ImportedCount);
        Assert.Equal(1, result.SkippedCount);
    }

    // ─── Storage: saving ────────────────────────────────────────

    [Fact]
    public void SaveNote_WithOnlyMetadataChanged_DoesNotRewriteTheBody()
    {
        var note = new StickyNote { Content = "old" };
        _storage.SaveNote(note);
        File.WriteAllText(NotePath(note.Id, "content.md"), "synced", Encoding.UTF8);

        note.X = 200;
        _storage.SaveNote(note);

        Assert.Equal("synced", File.ReadAllText(NotePath(note.Id, "content.md")));
        Assert.Contains("200", File.ReadAllText(NotePath(note.Id, "meta.json")));
    }

    [Fact]
    public void SaveNote_AfterAPartlyFailedWrite_WritesTheDiskBackInStep()
    {
        var note = new StickyNote { Title = "old", Content = "body" };
        _storage.SaveNote(note);

        note.Title = "new";
        note.Content = "body 2";
        using (new FileStream(NotePath(note.Id, "content.md"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<Exception>(() => _storage.SaveNote(note));

        note.Title = "old";
        note.Content = "body";
        _storage.SaveNote(note);

        var loaded = Assert.Single(new StorageService(_root).Load());
        Assert.Equal("old", loaded.Title);
        Assert.Equal("body", loaded.Content);
    }

    [Fact]
    public void Load_RepairsValuesTheWindowCannotUse()
    {
        var dir = Path.Combine(_root, "notes", "n1");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "meta.json"),
            "{\"Width\":-1,\"Height\":0,\"FontSize\":0,\"OpacityPercent\":500,\"OtherLayoutPositions\":null," +
            "\"ExternalImageWidthOverrides\":null,\"Reminder\":{\"WeekDays\":[7,1],\"MonthWeeks\":[0,2,9]}}");
        File.WriteAllText(Path.Combine(dir, "content.md"), "");

        var loaded = _storage.LoadWithDiagnostics();

        Assert.Empty(loaded.Issues);
        var note = Assert.Single(loaded.Value);
        Assert.True(note.Width > 0);
        Assert.True(note.Height > 0);
        Assert.True(note.FontSize > 0);
        Assert.InRange(note.OpacityPercent, 1, 100);
        Assert.NotNull(note.OtherLayoutPositions);
        Assert.NotNull(note.ExternalImageWidthOverrides);
        Assert.Equal([DayOfWeek.Monday], note.Reminder!.WeekDays);
        Assert.Equal([2], note.Reminder.MonthWeeks);
        _ = ReminderSummary.Describe(note.Reminder, "en");
    }

    [Theory]
    [InlineData("notes\\")]
    [InlineData("notes/")]
    [InlineData("notes")]
    public void LegacyNotesRoot_WithTrailingSeparator_MapsToItsParent(string suffix)
    {
        var parent = Path.Combine(_root, "data");
        Assert.Equal(parent, StorageService.GetStorageRootFromLegacyNotesRoot(Path.Combine(parent, suffix)));
    }

    [Fact]
    public void StorageFolderPicked_WithTrailingSeparator_IsNotNestedAgain()
    {
        var storage = Path.Combine(_root, "ScreenPinNotes");
        Assert.Equal(storage, StorageService.GetStorageRootFromSelectedFolder(storage + "\\"));
        Assert.Equal(_root, StorageService.GetSelectableFolderFromStorageRoot(storage + "\\"));
    }

    // ─── External content ───────────────────────────────────────

    [Fact]
    public async Task Session_ShowsResultsWhileChangesKeepArriving()
    {
        var applied = new List<string>();
        var reads = 0;
        ExternalContentSession? session = null;
        session = new ExternalContentSession(_ =>
        {
            var n = ++reads;
            // A busy log: the next change arrives while every read is still running.
            if (n < 5) session!.Request();
            return Task.FromResult(new ExternalContentReadResult(true, "v" + n));
        }, action => { action(); return Task.CompletedTask; }, applied.Add, () => 0, () => 200);
        using (session)
        {
            session.Request();
            await session.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        }

        Assert.Equal(5, reads);
        Assert.Contains("v1", applied);
        Assert.Equal("v5", applied[^1]);
    }

    [Fact]
    public void AppendedText_FindsANewErrorBetweenRepeatedLines()
    {
        var appended = LogLevelHighlighter.GetAppendedText(
            "old\njob\nheartbeat", "heartbeat\nERROR disk full\nheartbeat");

        Assert.True(LogLevelHighlighter.ContainsError(appended));
        Assert.DoesNotContain("old", appended);
    }

    [Fact]
    public void AppendedText_WindowShiftReturnsOnlyTheNewLines()
    {
        Assert.Equal("d\ne", LogLevelHighlighter.GetAppendedText("a\nb\nc", "c\nd\ne"));
        Assert.Equal("c", LogLevelHighlighter.GetAppendedText("a\nb", "a\nb\nc").TrimStart('\n'));
        Assert.Equal("x\ny", LogLevelHighlighter.GetAppendedText("a\nb", "x\ny"));
    }

    [Theory]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    public void TailRead_DecodesUtf16Logs(string encodingName)
    {
        var path = Path.Combine(_root, "u16.log");
        File.WriteAllText(path, "one\r\ntwo\r\nthree\r\n", Encoding.GetEncoding(encodingName));
        var note = new StickyNote { ExternalContentPath = path, ExternalTailMode = true };

        Assert.Equal("three\r\n", StorageService.ReadExternalContent(note, 1));
        Assert.Equal("two\r\nthree\r\n", StorageService.ReadExternalContent(note, 2));
        Assert.Equal("one\r\ntwo\r\nthree\r\n", StorageService.ReadExternalContent(note, 10));
    }

    // ─── Markdown ───────────────────────────────────────────────

    private static Hyperlink CreateHyperlink(string text, string target) => new(new Run(text));

    [WpfFact]
    public void HeadingWithExtraSpaces_ReportsTheImageAtItsRealColumn()
    {
        const string source = "#  ![x](p.png)";
        MarkdownRenderer.MarkdownImage? image = null;
        MarkdownRenderer.Render(source, 13, CreateHyperlink, i => { image = i; return new Run(""); }).ToList();

        Assert.NotNull(image);
        Assert.Equal("![x](p.png)", source.Substring(image.Start, image.Length));
    }

    [WpfTheory]
    [InlineData("A | B\n: | ---\nNote")]
    [InlineData("A | B\n:: | ---\nNote")]
    public void TableSeparatorOfOnlyColons_IsNotATableAndDoesNotThrow(string source)
    {
        var blocks = MarkdownRenderer.Render(source, 13, CreateHyperlink).ToList();
        Assert.DoesNotContain(blocks, block => block is Table);
    }

    [WpfFact]
    public void UncPathInText_BecomesALinkWithBothBackslashes()
    {
        var targets = new List<string>();
        MarkdownRenderer.Render(@"see \\server\share\file.txt now", 13,
            (text, target) => { targets.Add(target); return new Hyperlink(new Run(text)); }).ToList();

        Assert.Equal([@"\\server\share\file.txt"], targets);
    }

    [WpfFact]
    public void PastedTableLocalPathIsNotAnUncLink()
    {
        Assert.True(MarkdownTableClipboard.TryTabularTextToMarkdownTable("id\tpath\n1\tC:\\folder\\file.txt", true, out var markdown));
        var links = new List<string>();
        var table = Assert.IsType<Table>(Assert.Single(MarkdownRenderer.Render(markdown, 13,
            (text, target) => { links.Add(target); return new Hyperlink(new Run(text)); })));
        var cell = table.RowGroups[0].Rows[1].Cells[1];
        Assert.Equal(@"C:\folder\file.txt", new TextRange(cell.ContentStart, cell.ContentEnd).Text.Trim());
        Assert.Empty(links);
    }

    [WpfFact]
    public void MultilineTableCellRendersLineBreak()
    {
        var table = Assert.IsType<Table>(Assert.Single(MarkdownRenderer.Render("A | B\n--- | ---\n1 | first<br>second", 13, CreateHyperlink)));
        var text = new TextRange(table.RowGroups[0].Rows[1].Cells[1].ContentStart, table.RowGroups[0].Rows[1].Cells[1].ContentEnd).Text;
        Assert.Contains("first\r\nsecond", text);
    }

    [Fact]
    public void PartialErrorLineIsDetectedWhenCompleted()
        => Assert.True(LogLevelHighlighter.ContainsError(LogLevelHighlighter.GetAppendedText("INFO\n[ER", "INFO\n[ERROR] disk full\n")));

    [Fact]
    public void RepeatedLogLinesFinishQuicklyAndKeepNewError()
    {
        var common = string.Concat(Enumerable.Repeat("ping\n", 99_999));
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var appended = LogLevelHighlighter.GetAppendedText(common + "done\n", common + "[ERROR] disk\n");
        timer.Stop();
        Assert.True(LogLevelHighlighter.ContainsError(appended));
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(3), $"Elapsed {timer.Elapsed}");
    }

    [Fact]
    public void MissingMetadataDoesNotOverwriteExternallyChangedBody()
    {
        var note = new StickyNote { Content = "old" };
        _storage.SaveNote(note);
        File.WriteAllText(NotePath(note.Id, "content.md"), "external");
        File.Delete(NotePath(note.Id, "meta.json"));
        note.X++;
        _storage.SaveNote(note);
        Assert.Equal("external", File.ReadAllText(NotePath(note.Id, "content.md")));
    }

    [WpfFact]
    public void EscapedBackslashBeforeText_StaysAnEscape()
    {
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(
            MarkdownRenderer.Render(@"a \\*b*", 13, CreateHyperlink)));
        Assert.Equal(@"a \b", new TextRange(paragraph.ContentStart, paragraph.ContentEnd).Text);
    }

    [WpfFact]
    public void TableCellEndingInAnEscapedPipe_KeepsThePipe()
    {
        var table = Assert.IsType<Table>(Assert.Single(
            MarkdownRenderer.Render("A | B\n--- | ---\none | literal\\|", 13, CreateHyperlink)));
        var cell = table.RowGroups[0].Rows[1].Cells[1];
        Assert.Equal("literal|", new TextRange(cell.ContentStart, cell.ContentEnd).Text.Trim());
    }

    [Fact]
    public void CopyTable_CellEndingInAnEscapedPipe_KeepsThePipe()
    {
        Assert.True(MarkdownTableClipboard.TryMarkdownTableToTabularText("A | B\n--- | ---\none | literal\\|", out var tsv));
        Assert.Equal("A\tB\r\none\tliteral|", tsv);
    }

    [Fact]
    public void PasteTable_KeepsExcelCellsThatContainLineBreaksAndQuotes()
    {
        var rows = MarkdownTableClipboard.ParseTabularText(
            "id\tvalue\r\n1\t\"first\nsecond\"\r\n2\t\"say \"\"hi\"\"\tthere\"\r\n3\t\"plain\" text\r\n");

        Assert.Equal(4, rows.Count);
        Assert.Equal(["1", "first<br>second"], rows[1]);
        Assert.Equal(["2", "say \"hi\"\tthere"], rows[2]);
        Assert.Equal(["3", "\"plain\" text"], rows[3]);
    }

    [Theory]
    [InlineData("１. test")]
    [InlineData("１２) test")]
    public void EnterAfterFullWidthNumber_IsNotAList(string line)
        => Assert.Null(MarkdownIndentation.ContinueList(line, line.Length, "\n"));

    [Fact]
    public void ClearFormatting_RemovesALinkWhoseAddressHasParentheses()
    {
        var text = MarkdownLinkFormatter.Build("site", "https://example.com/a(b)");
        var edit = MarkdownFormatting.Clear(text, 0, text.Length);
        Assert.Equal("site", text.Remove(edit.Start, edit.Length).Insert(edit.Start, edit.Replacement));
    }

    [Theory]
    [InlineData("[site](<read https://example.org>)")]
    [InlineData("[site](<calc.exe C:\\x>)")]
    public void LinkWhoseTargetOnlyContainsAnAddress_IsNotALink(string text)
        => Assert.Null(MarkdownSyntax.ParseLink(text, 0));

    [Theory]
    [InlineData("[site](https://example.org/a)", "https://example.org/a")]
    [InlineData("[doc](<C:\\My Docs\\a.txt>)", "C:\\My Docs\\a.txt")]
    [InlineData("[share](<\\\\server\\share\\a b.txt>)", "\\\\server\\share\\a b.txt")]
    public void LinkWhoseTargetIsAnAddress_IsStillALink(string text, string target)
        => Assert.Equal(target, MarkdownSyntax.ParseLink(text, 0)?.Target);

    [Theory]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("42")]
    public void ObsidianConfigThatIsNotAnObject_StillFindsAttachments(string json)
    {
        var vault = Path.Combine(_root, "vault");
        Directory.CreateDirectory(Path.Combine(vault, ".obsidian"));
        Directory.CreateDirectory(Path.Combine(vault, "attach"));
        File.WriteAllText(Path.Combine(vault, ".obsidian", "app.json"), json);
        var image = Path.Combine(vault, "attach", "fig.png");
        File.WriteAllText(image, "x");

        var resolver = new ObsidianAttachments(Path.Combine(vault, "note.md"));

        Assert.Equal(image, resolver.Resolve("fig.png"));
    }
}
