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
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using ScreenPinNotes.Models;
using ScreenPinNotes.Services;
using ScreenPinNotes.ViewModels;
using ScreenPinNotes.Views;

namespace ScreenPinNotes.Tests;

public class NoteHistoryTests
{
    private static readonly DateTime At = new(2026, 12, 28, 9, 30, 0);

    [Fact]
    public void Keep_NamesByTimeAndSkipsEmptyAndUnchangedText()
    {
        using var temp = new Temp();
        var history = new NoteHistory(temp.Path);
        Assert.Empty(history.Entries());
        Assert.Null(history.Keep(" \n", At));
        Assert.Equal("2026-12-28_093000.md", Path.GetFileName(history.Keep("a", At)));
        Assert.Null(history.Keep("a", At.AddMinutes(1)));
        // 同じ秒でも上書きせず、順番も保つ（-10 は -9 より新しい）。
        for (var i = 2; i <= 11; i++) history.Keep("v" + i, At);
        history.Keep("later", At.AddSeconds(1));
        Assert.Equal(["later", "v11", "v10", "v9"], history.Entries().Take(4).Select(NoteHistory.Read));
        Assert.Equal(At, history.Entries()[1].KeptAt);
    }

    [Fact]
    public void Prune_KeepsTheNewestAndLeavesOtherFilesAlone()
    {
        using var temp = new Temp();
        var history = new NoteHistory(temp.Path);
        for (var i = 0; i < 5; i++) history.Keep("v" + i, At.AddMinutes(i));
        var own = Path.Combine(temp.Path, NoteHistory.FolderName, "memo.md");
        File.WriteAllText(own, "mine");
        history.Prune(3);
        Assert.Equal(["v4", "v3", "v2"], history.Entries().Select(NoteHistory.Read));
        Assert.True(File.Exists(own));
    }

    // 同じ秒に消した番号を使い回したり、時計が戻ったりしても、新しいものを古いと取り違えない。
    [Fact]
    public void Keep_AlwaysAddsTheNewest()
    {
        using var temp = new Temp();
        var history = new NoteHistory(temp.Path);
        for (var i = 0; i < 6; i++)
        {
            history.Keep("v" + i, At);
            history.Prune(2);
        }
        Assert.Equal(["v5", "v4"], history.Entries().Select(NoteHistory.Read));
        history.Keep("clock went back", At.AddHours(-1));
        history.Prune(2);
        Assert.Equal(["clock went back", "v5"], history.Entries().Select(NoteHistory.Read));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(99, 10)]
    public void Count_StaysInRange(int value, int expected)
    {
        Assert.Equal(3, new AppSettings().NoteHistoryCount);
        var settings = new AppSettings { NoteHistoryCount = value };
        settings.Normalize();
        Assert.Equal(expected, settings.NoteHistoryCount);
    }

    [Theory]
    [InlineData("ja", "以前の内容に戻す")]
    [InlineData("en", "Restore earlier text")]
    public void Texts_AreLocalized(string language, string expected)
    {
        Assert.Equal(expected, LocalizationService.T("RestoreHistory", language));
        foreach (var key in new[] { "RestoreHistoryTooltip", "RestoreHistoryFailed", "SettingsNoteHistoryCount", "SettingsNoteHistoryCountHint" })
            Assert.NotEqual(key, LocalizationService.T(key, language));
    }

    // 1回の編集で何度変えても（自動保存が何度走っても）、残すのは始める前の1つだけ。
    [WpfFact]
    public void Editing_KeepsTheTextBeforeEachEditOnce()
    {
        using var note = new OpenNote("v0", count: 3);
        for (var i = 1; i <= 5; i++)
        {
            note.Edit("typing", "typing more", "v" + i);
            Assert.Equal("v" + (i - 1), note.Kept[0]);
        }
        Assert.Equal(["v4", "v3", "v2"], note.Kept);
    }

    [WpfFact]
    public void Editing_KeepsNothingWhenTheTextEndsUpUnchanged()
    {
        using var note = new OpenNote("v0", count: 1);
        note.Edit("v1");
        note.Edit();
        note.Edit("oops", "v1");
        Assert.Equal(["v0"], note.Kept);
    }

    [WpfFact]
    public void Editing_KeepsNothingWhenTurnedOffOrNew()
    {
        using (var off = new OpenNote("v0", count: 0))
        {
            off.Edit("v1");
            Assert.Empty(off.Kept);
        }
        using var fresh = new OpenNote("", count: 3);
        fresh.Edit("first");
        Assert.Empty(fresh.Kept);
    }

    [WpfFact]
    public void Checkbox_DoesNotUseUpTheHistory()
    {
        using var note = new OpenNote("- [ ] a", count: 3);
        note.Call("TrySetNoteContent", "- [x] a");
        Assert.Equal("- [x] a", note.Content);
        Assert.Empty(note.Kept);
    }

    // いちばん古いものに戻しても、戻す前の本文が残り、Ctrl+Z でも戻れる。
    [WpfTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Restore_BringsBackTheTextAndKeepsTheCurrentOne(bool folded, bool whileEditing)
    {
        using var note = new OpenNote("v0_a", count: 3);
        note.Edit("v1");
        note.Edit("v2");
        note.Edit("v3");
        if (folded) note.Call("ToggleFold", [null]);
        if (whileEditing)
        {
            note.Call("EnterEditMode");
            note.Editor.Text = "half done";
        }
        var items = note.OpenHistoryMenu();
        Assert.True(items.Count >= 3);
        var oldest = items.Last(i => ((TextBlock)i.Header).Text.EndsWith(whileEditing ? "v1" : "v0_a"));
        oldest.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

        Assert.Equal(whileEditing ? "v1" : "v0_a", note.Content);
        Assert.Equal(whileEditing ? "half done" : "v3", note.Kept[0]);
        Assert.Equal(3, note.Kept.Count);
        Assert.Equal(note.Content, File.ReadAllText(Path.Combine(note.Folder, "content.md")));
        Assert.Equal(Visibility.Collapsed, note.Editor.Visibility);
        Assert.True((bool)note.Call("TryUndoLastContentChange", note.Window.FindName("ContentBox"))!);
        Assert.Equal(whileEditing ? "half done" : "v3", note.Content);
    }

    // 同期ソフトなどが1つをつかんでいても、残りは選べ、新しい分も残る。
    [WpfFact]
    public void AnUnreadableCopy_DoesNotHideOrStopTheOthers()
    {
        using var note = new OpenNote("v0", count: 3);
        note.Edit("v1");
        note.Edit("v2");
        var latest = new NoteHistory(note.Folder).Entries()[0].Path;
        using (File.Open(latest, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.EndsWith("v0", ((TextBlock)Assert.Single(note.OpenHistoryMenu()).Header).Text);
            note.Edit("v3");
        }
        Assert.Equal(["v2", "v1", "v0"], note.Kept);
    }

    // 消せないものがあっても、それより古いものは消す。
    [Fact]
    public void Prune_SkipsACopyThatCannotBeDeleted()
    {
        using var temp = new Temp();
        var history = new NoteHistory(temp.Path);
        for (var i = 0; i < 6; i++) history.Keep("v" + i, At.AddMinutes(i));
        using (File.Open(history.Entries()[3].Path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Throws<AggregateException>(() => history.Prune(2));
            Assert.Equal(["v5", "v4", "v2"], history.Entries().Select(NoteHistory.Read));
        }
        history.Prune(2);
        Assert.Equal(["v5", "v4"], history.Entries().Select(NoteHistory.Read));
    }

    // 編集したまま閉じても、増えたままにも、変えていない本文が残ったままにもしない。
    [WpfTheory]
    [InlineData("v4", new[] { "v3", "v2", "v1" })]
    [InlineData("v3", new[] { "v2", "v1", "v0" })]
    public void ClosingWhileEditing_TidiesTheHistory(string last, string[] expected)
    {
        using var note = new OpenNote("v0", count: 3);
        for (var i = 1; i <= 3; i++) note.Edit("v" + i);
        note.Call("EnterEditMode");
        note.Editor.Text = "typing";
        note.Editor.Text = last;
        note.Window.Close();
        Assert.Equal(expected, note.Kept);
        Assert.Equal(last, File.ReadAllText(Path.Combine(note.Folder, "content.md")));
    }

    // 編集中に0へ変更して終了しても、設定変更前の履歴を消さない。
    [WpfFact]
    public void ClosingWhileEditingAfterTurningHistoryOff_PreservesExistingCopies()
    {
        using var note = new OpenNote("v0", count: 3);
        var history = new NoteHistory(note.Folder);
        history.Keep("old2", At);
        history.Keep("old1", At.AddMinutes(1));
        note.Call("EnterEditMode");
        note.Editor.Text = "typing";
        note.Window.ViewModel.Settings.NoteHistoryCount = 0;
        note.Window.Close();
        Assert.Equal(["v0", "old1", "old2"], note.Kept);
    }

    // 取り込みはフォルダを入れ替えてからウィンドウを閉じる。取り込んだ履歴には触らない。
    [WpfFact]
    public void ClosingAfterAnImport_LeavesTheImportedHistoryAlone()
    {
        using var note = new OpenNote("v0", count: 1);
        note.Call("EnterEditMode");
        note.Editor.Text = "v1";
        note.Call("FlushPendingSave");
        note.Call("DisableSaving");
        var imported = new NoteHistory(note.Folder);
        for (var i = 1; i <= 3; i++) imported.Keep("imported" + i, DateTime.Now.AddMinutes(i));
        note.Window.Close();
        Assert.Equal(["imported3", "imported2", "imported1", "v0"], note.Kept);
    }

    [Theory]
    [InlineData("ja", "0 にしてもすでに残した分は消えません")]
    [InlineData("en", "0 leaves the existing ones")]
    public void CountHint_ExplainsWhatHappensToExistingCopies(string language, string expected)
        => Assert.Contains(expected, LocalizationService.T("SettingsNoteHistoryCountHint", language));

    [WpfFact]
    public void Menu_IsUnavailableWithoutHistoryOrWhenLocked()
    {
        using var note = new OpenNote("v0", count: 3);
        Assert.Empty(note.OpenHistoryMenu());
        note.Edit("v1");
        Assert.Single(note.OpenHistoryMenu());
        note.Window.ViewModel.IsReadOnly = true;
        Assert.Empty(note.OpenHistoryMenu());
    }

    private sealed class OpenNote : IDisposable
    {
        private readonly Temp _temp = new();
        public StickyNoteWindow Window { get; }
        public string Folder { get; }
        public TextBox Editor => (TextBox)Window.FindName("BodyEditBox");
        public string Content => Window.ViewModel.Content;
        public List<string> Kept => new NoteHistory(Folder).Entries().Select(NoteHistory.Read).ToList();

        public OpenNote(string content, int count)
        {
            WpfApplicationFixture.Ensure();
            var storage = new StorageService(_temp.Path);
            var note = new StickyNote { Content = content };
            storage.SaveNote(note);
            Folder = storage.GetNoteDirectoryPath(note.Id);
            Window = new StickyNoteWindow(new StickyNoteViewModel(note, new AppSettings { NoteHistoryCount = count }), storage);
            Window.Show();
        }

        public void Edit(params string[] texts)
        {
            Call("EnterEditMode");
            foreach (var text in texts)
            {
                Editor.Text = text;
                Call("FlushPendingSave");
            }
            Call("EnterViewMode");
        }

        public List<MenuItem> OpenHistoryMenu()
        {
            var menu = ((FrameworkElement)Window.FindName("ContentBox")).ContextMenu;
            menu.RaiseEvent(new RoutedEventArgs(ContextMenu.OpenedEvent));
            var item = menu.Items.OfType<MenuItem>().Single(i => Equals(i.Header, LocalizationService.T("RestoreHistory")));
            Assert.Equal(item.Items.Count > 0, item.IsEnabled);
            return item.Items.OfType<MenuItem>().ToList();
        }

        public object? Call(string name, params object?[] args)
            => typeof(StickyNoteWindow).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(Window, args);

        public void Dispose()
        {
            Window.Close();
            _temp.Dispose();
        }
    }

    private sealed class Temp : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ScreenPinNotes.Tests", Guid.NewGuid().ToString());
        public Temp() => Directory.CreateDirectory(Path);
        public void Dispose() { try { Directory.Delete(Path, true); } catch (IOException) { } }
    }
}
