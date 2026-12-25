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
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using ScreenPinNotes.Models;
using ScreenPinNotes.Services;
using ScreenPinNotes.ViewModels;
using ScreenPinNotes.Views;

namespace ScreenPinNotes.Tests;

public class EmojiTextTests
{
    [WpfTheory]
    [InlineData("plain text", "")]
    [InlineData("🔴1｜🟢2", "🔴🟢")]
    [InlineData("🟢🟢", "🟢🟢")]
    [InlineData("⚠️ 注意 ⚠", "⚠⚠")]
    [InlineData("❤︎", "")]             // 文字として表示する指定
    [InlineData("👍🏽", "")]            // 肌の色の付いたもの
    [InlineData("❤️‍🔥", "")]           // つながって別の絵になるもの
    [InlineData("☐ 😀 🎵", "")]        // 黒い線だけの絵と、焼いていない絵文字
    public void Find_PicksOnlyWholeBakedEmoji(string text, string expected)
    {
        Assert.Equal(expected, string.Concat(EmojiText.Find(text).Select(s => s.Icon)));
        Assert.Equal(text, string.Concat(EmojiText.Split(text).Select(r => r.Text)));
        Assert.Equal(EmojiText.Find(text).Count, EmojiText.Split(text).Count(IsColored));
    }

    [WpfFact]
    public void Markdown_ColorsEmojiButKeepsTheTextAndInlineCode()
    {
        var blocks = MarkdownRenderer.Render("- 🔴 **返事🟢** `🔥`", 13,
            (label, _) => new Hyperlink(new Run(label))).ToArray();
        var runs = Runs(blocks).ToArray();
        Assert.Equal(new[] { "🔴", "🟢" }, runs.Where(IsColored).Select(r => r.Text));
        Assert.Contains(runs, r => r.Text == "🔥" && !IsColored(r));
    }

    [WpfTheory]
    [InlineData(true, true, "FoldedPreviewText")]
    [InlineData(false, true, "TitleText")]
    [InlineData(false, false, "TitleText")]
    public void NoteWindow_ColorsOneLineTextAndFollowsChanges(bool hideTitleBar, bool folded, string element)
    {
        WpfApplicationFixture.Ensure();
        using var temp = new TempFolder();
        var note = new StickyNote { Content = "🔴1｜🟢2\n\nbody", IsTitleBarHidden = hideTitleBar, IsFolded = folded };
        var window = new StickyNoteWindow(new StickyNoteViewModel(note, new AppSettings()), new StorageService(temp.Path));
        try
        {
            window.Show();
            window.UpdateLayout();
            var block = (TextBlock)window.FindName(element);
            Assert.Equal("🔴1｜🟢2", block.Text);
            Assert.Equal(2, block.Inlines.OfType<Run>().Count(IsColored));

            foreach (var (content, count) in new[] { ("🟡3", 1), ("no color", 0), ("🔴1", 1) })
            {
                window.ViewModel.Content = content;
                typeof(StickyNoteWindow).GetMethod("LoadContent", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(window, [content]);
                window.UpdateLayout();
                Assert.Equal(content, block.Text);
                Assert.Equal(count, block.Inlines.OfType<Run>().Count(IsColored));
            }
        }
        finally { window.Close(); }
    }

    // 枠の太さを数え忘れると、幅が足りず末尾の件数が「…」になる。
    [WpfTheory]
    [InlineData("🔴1｜🟡1｜🟢2｜⚪1")]
    [InlineData("plain text here for width")]
    public void FoldedNote_IsWideEnoughForItsLine(string text)
    {
        WpfApplicationFixture.Ensure();
        using var temp = new TempFolder();
        var note = new StickyNote { Content = text, IsTitleBarHidden = true, IsFolded = true, Width = 460 };
        var window = new StickyNoteWindow(new StickyNoteViewModel(note, new AppSettings()), new StorageService(temp.Path));
        try
        {
            window.Show();
            window.UpdateLayout();
            var line = (TextBlock)window.FindName("FoldedPreviewText");
            var full = new TextBlock { FontFamily = line.FontFamily, FontSize = line.FontSize };
            EmojiText.SetText(full, text);
            full.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.True(line.ActualWidth >= full.DesiredSize.Width, $"{line.ActualWidth} < {full.DesiredSize.Width}");
        }
        finally { window.Close(); }
    }

    // コピー先で読めるよう、文字が残り、白い文字にならないこと。
    [WpfFact]
    public void SelectedEmoji_SurviveAsReadableText()
    {
        var paragraph = new Paragraph();
        paragraph.Inlines.AddRange(EmojiText.Split("a🔴b"));
        var range = new TextRange(paragraph.ContentStart, paragraph.ContentEnd);
        Assert.Equal("a🔴b", range.Text);
        using var stream = new MemoryStream();
        range.Save(stream, DataFormats.Rtf);
        var rtf = Encoding.ASCII.GetString(stream.ToArray());
        Assert.Contains(@"\u-10179", rtf);
        Assert.DoesNotContain(@"\cf1", rtf);
    }

    [WpfFact]
    public void ViewModeCopy_LeavesOutTheXamlFormatsOnlyWhenEmojiAreSelected()
    {
        WpfApplicationFixture.Ensure();
        using var temp = new TempFolder();
        var window = new StickyNoteWindow(
            new StickyNoteViewModel(new StickyNote { Content = "🔴 a" }, new AppSettings()), new StorageService(temp.Path));
        try
        {
            window.Show();
            var box = (RichTextBox)window.FindName("ContentBox");
            bool Cancelled(string format)
            {
                var args = new DataObjectSettingDataEventArgs(new DataObject(), format);
                typeof(StickyNoteWindow).GetMethod("OnCopyFormat", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(window, [box, args]);
                return args.CommandCancelled;
            }
            box.SelectAll();
            Assert.True(Cancelled(DataFormats.Xaml));
            Assert.True(Cancelled(DataFormats.XamlPackage));
            Assert.False(Cancelled(DataFormats.Rtf));
            Assert.False(Cancelled(DataFormats.UnicodeText));
            box.Selection.Select(box.Document.ContentEnd, box.Document.ContentEnd);
            Assert.False(Cancelled(DataFormats.Xaml));
        }
        finally { window.Close(); }
    }

    private static bool IsColored(Run run) => run.Background is ImageBrush;

    private static IEnumerable<Run> Runs(IEnumerable<Block> blocks)
    {
        foreach (var block in blocks)
            for (var p = block.ContentStart; p != null && p.CompareTo(block.ContentEnd) < 0; p = p.GetNextContextPosition(LogicalDirection.Forward))
                if (p.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.ElementStart &&
                    p.GetAdjacentElement(LogicalDirection.Forward) is Run run)
                    yield return run;
    }

    private sealed class TempFolder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("spn-emoji-").FullName;
        public void Dispose() => Directory.Delete(Path, true);
    }
}
