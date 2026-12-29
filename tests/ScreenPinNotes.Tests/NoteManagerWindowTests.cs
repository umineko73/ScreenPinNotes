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

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ScreenPinNotes.Views;

namespace ScreenPinNotes.Tests;

public class NoteManagerWindowTests
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr window, uint command);

    [WpfFact]
    public void ShowNoteManager_PutsTheCaretInTheSearchBox_AlsoWhenAlreadyOpen()
    {
        var app = (App)WpfApplicationFixture.Ensure();
        var field = typeof(App).GetField("_noteManagerWindow", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        try
        {
            app.ShowNoteManager();
            var manager = (NoteManagerWindow)field.GetValue(app)!;
            manager.UpdateLayout();
            var root = (FrameworkElement)manager.Content;
            var input = Descendants(root).OfType<TextBox>().Single(t => t.Name == "PART_EditableTextBox" && !t.IsReadOnly && t.IsVisible);
            object Focused() => System.Windows.Input.FocusManager.GetFocusedElement(manager);
            Assert.Same(input, Focused());

            input.Text = "abc";
            Descendants(root).OfType<ListView>().Single().Focus();
            Assert.NotSame(input, Focused());
            app.ShowNoteManager();
            Assert.Same(manager, field.GetValue(app));
            Assert.Same(input, Focused());
            Assert.Equal("abc", input.SelectedText); // 打てば前の検索語と入れ替わる
            input.Text = "";
        }
        finally { (field.GetValue(app) as Window)?.Close(); }
    }

    [WpfFact]
    public void LayerOrderMatchesWindowsWhileTitleSortChangesOnlyList()
    {
        var app = (App)WpfApplicationFixture.Ensure();
        var field = typeof(App).GetField("_windows", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var windows = (List<StickyNoteWindow>)field.GetValue(app)!;
        var previous = windows.ToList();
        var tempRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ScreenPinNotes.Tests", Guid.NewGuid().ToString());
        var storage = new ScreenPinNotes.Services.StorageService(tempRoot);
        var front = new StickyNoteWindow(new ScreenPinNotes.ViewModels.StickyNoteViewModel(new ScreenPinNotes.Models.StickyNote { Title = "Z", LayerOrder = 0 }, app.Settings), storage);
        var back = new StickyNoteWindow(new ScreenPinNotes.ViewModels.StickyNoteViewModel(new ScreenPinNotes.Models.StickyNote { Title = "A", LayerOrder = 1 }, app.Settings), storage);
        NoteManagerWindow? manager = null;
        try
        {
            windows.Clear();
            windows.AddRange([front, back]);
            front.Show();
            back.Show();
            // Show() でも活性化は起きる。起動時と同じく、まだ何も触っていない
            // 状態にしてから重なり順を確かめる。
            app.ForgetLastActiveNote();
            manager = new NoteManagerWindow();
            manager.Show();
            manager.UpdateLayout();
            app.ApplyLayerOrder();
            var frontHandle = new System.Windows.Interop.WindowInteropHelper(front).Handle;
            var backHandle = new System.Windows.Interop.WindowInteropHelper(back).Handle;
            bool FrontIsAboveBack()
            {
                for (var h = GetWindow(backHandle, 3); h != IntPtr.Zero; h = GetWindow(h, 3))
                    if (h == frontHandle) return true;
                return false;
            }
            Assert.True(FrontIsAboveBack());
            var root = (FrameworkElement)manager.Content;
            var list = Descendants(root).OfType<ListView>().Single();
            string FirstTitle() => (string)list.Items[0].GetType().GetProperty("Title")!.GetValue(list.Items[0])!;
            Assert.Equal("Z", FirstTitle());
            var headers = ((GridView)list.View).Columns.Select(c => (GridViewColumnHeader)c.Header).ToList();
            var titleHeader = headers.Single(h => (string)h.Tag == "Title");
            list.SelectedItem = list.Items[0];
            var selected = list.SelectedItem;
            titleHeader.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.Equal("A", FirstTitle());
            Assert.Same(selected, list.SelectedItem);
            Assert.EndsWith("▲", titleHeader.Content.ToString());
            Assert.True(FrontIsAboveBack());
            titleHeader.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.Equal("Z", FirstTitle());
            Assert.EndsWith("▼", titleHeader.Content.ToString());
            headers.Single(h => (string)h.Tag == "Layer").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.Equal("Z", FirstTitle());
            Assert.DoesNotContain("▼", titleHeader.Content.ToString());
        }
        finally
        {
            manager?.Close();
            windows.Clear();
            front.Close();
            back.Close();
            windows.AddRange(previous);
            if (System.IO.Directory.Exists(tempRoot)) System.IO.Directory.Delete(tempRoot, true);
        }
    }

    [WpfTheory]
    [InlineData(920)]
    [InlineData(720)]
    public void ButtonsFitWindow(double width)
    {
        WpfApplicationFixture.Ensure();
        var window = new NoteManagerWindow { Width = width };
        try
        {
            window.Show();
            window.UpdateLayout();
            var root = (FrameworkElement)window.Content;
            foreach (var button in Descendants(root).OfType<Button>())
            {
                var bounds = button.TransformToAncestor(root).TransformBounds(new Rect(button.RenderSize));
                Assert.True(bounds.Right <= root.ActualWidth + 1);
                Assert.True(bounds.Bottom <= root.ActualHeight + 1);
            }
            Assert.Equal(SelectionMode.Extended, Descendants(root).OfType<ListView>().Single().SelectionMode);
            var search = Descendants(root).OfType<ComboBox>().Single(c => c.IsEditable);
            var editor = (TextBox)search.Template.FindName("PART_EditableTextBox", search);
            Assert.True(editor.IsVisible);
            editor.Text = "test search";
            Assert.Equal("test search", search.Text);
            search.Text = "";
        }
        finally { window.Close(); }
    }

    // 行の先頭に付箋の色とアイコン、状態はアイコンで出す。説明文の段落や「更新」ボタンは置かず、
    // 付箋が変わると一覧も自動で追いつく。
    [WpfFact]
    public void Rows_ShowColorIconAndStatusMarks_AndRefreshOnTheirOwn()
    {
        var app = (App)WpfApplicationFixture.Ensure();
        var field = typeof(App).GetField("_windows", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var windows = (List<StickyNoteWindow>)field.GetValue(app)!;
        var previous = windows.ToList();
        var tempRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ScreenPinNotes.Tests", Guid.NewGuid().ToString());
        var storage = new ScreenPinNotes.Services.StorageService(tempRoot);
        var model = new ScreenPinNotes.Models.StickyNote { Title = "pinned", ColorKey = "blue", Icon = "📌", IsTopmost = true, IsReadOnly = true, IsHidden = true };
        var note = new StickyNoteWindow(new ScreenPinNotes.ViewModels.StickyNoteViewModel(model, app.Settings), storage);
        NoteManagerWindow? manager = null;
        try
        {
            windows.Clear();
            windows.Add(note);
            manager = new NoteManagerWindow();
            manager.Show();
            manager.UpdateLayout();
            var root = (FrameworkElement)manager.Content;
            var list = Descendants(root).OfType<ListView>().Single();
            var row = list.Items[0];
            object? Prop(string name) => row.GetType().GetProperty(name)!.GetValue(row);
            Assert.NotNull(Prop("Icon"));
            Assert.Equal(System.Windows.Media.Color.FromRgb(0xDB, 0xEA, 0xFE), ((System.Windows.Media.SolidColorBrush)Prop("Background")!).Color);
            var glyphs = (string)Prop("StatusGlyphs")!;
            Assert.Contains(ScreenPinNotes.Services.UiIcons.Hide, glyphs);
            Assert.Contains(ScreenPinNotes.Services.UiIcons.Pin, glyphs);
            Assert.Contains(ScreenPinNotes.Services.UiIcons.Lock, glyphs);
            Assert.DoesNotContain(Descendants(root).OfType<Button>(),
                b => Equals(b.Content, ScreenPinNotes.Services.LocalizationService.T("NoteManagerRefresh")));
            Assert.DoesNotContain(Descendants(root).OfType<TextBlock>(),
                t => t.Text == ScreenPinNotes.Services.LocalizationService.T("LayerSortHint"));

            model.Title = "renamed";
            model.UpdatedAt = DateTime.Now.AddMinutes(1);
            typeof(NoteManagerWindow).GetMethod("RefreshIfChanged", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(manager, null);
            Assert.Equal("renamed", list.Items[0].GetType().GetProperty("Title")!.GetValue(list.Items[0]));
        }
        finally
        {
            manager?.Close();
            windows.Clear();
            note.Close();
            windows.AddRange(previous);
            if (System.IO.Directory.Exists(tempRoot)) System.IO.Directory.Delete(tempRoot, true);
        }
    }

    // 見出しは、並べ替えの印が付いてもどの言語でも切れない。いちばん狭い幅でも横スクロールは出ない。
    [WpfTheory]
    [InlineData("ja")]
    [InlineData("en")]
    public void Headers_FitTheirColumns_WithTheSortMark(string language)
    {
        var app = (App)WpfApplicationFixture.Ensure();
        var previous = app.Settings.Language;
        NoteManagerWindow? manager = null;
        try
        {
            app.Settings.Language = language;
            manager = new NoteManagerWindow();
            manager.Show();
            manager.UpdateLayout();
            var list = Descendants((FrameworkElement)manager.Content).OfType<ListView>().Single();
            var scroll = Descendants(list).OfType<ScrollViewer>().First(s => s.TemplatedParent == list);
            foreach (var tag in new[] { "Title", "State", "Snippet", "Reminder", "UpdatedAt", "Layer" })
            {
                var header = ((GridView)list.View).Columns.Select(c => (GridViewColumnHeader)c.Header).Single(h => (string?)h.Tag == tag);
                header.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                manager.UpdateLayout();
                var text = Descendants(header).OfType<TextBlock>().Single(t => t.Text == (string)header.Content);
                Assert.Matches("[▲▼]$", text.Text);
                var needed = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight };
                needed.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                var left = text.TranslatePoint(new Point(), header).X;
                Assert.True(left + needed.DesiredSize.Width <= header.ActualWidth, $"{text.Text}: {left} + {needed.DesiredSize.Width} > {header.ActualWidth}");
            }
            manager.Width = manager.MinWidth;
            manager.UpdateLayout();
            manager.UpdateLayout();
            Assert.True(scroll.ExtentWidth <= scroll.ViewportWidth + 0.5, $"{scroll.ExtentWidth} > {scroll.ViewportWidth}");
        }
        finally
        {
            manager?.Close();
            app.Settings.Language = previous;
        }
    }

    // 列は一覧の幅に収まり、横スクロールを出さない。狭いときはリマインダーの列をしまう。
    [WpfFact]
    public void Columns_FitTheListWidth_AndKeepAWidthTheUserChose()
    {
        var app = (App)WpfApplicationFixture.Ensure();
        var field = typeof(App).GetField("_windows", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var windows = (List<StickyNoteWindow>)field.GetValue(app)!;
        var previous = windows.ToList();
        var tempRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ScreenPinNotes.Tests", Guid.NewGuid().ToString());
        var storage = new ScreenPinNotes.Services.StorageService(tempRoot);
        // 縦のスクロールバーが出る件数にして、そのぶん狭くなっても収まることまで見る。
        var notes = Enumerable.Range(0, 30).Select(i => new StickyNoteWindow(new ScreenPinNotes.ViewModels.StickyNoteViewModel(
            new ScreenPinNotes.Models.StickyNote { Title = "title " + i, Content = new string('x', 300) }, app.Settings), storage)).ToList();
        NoteManagerWindow? manager = null;
        try
        {
            windows.Clear();
            windows.AddRange(notes);
            manager = new NoteManagerWindow();
            manager.Show();
            manager.UpdateLayout();
            var list = Descendants((FrameworkElement)manager.Content).OfType<ListView>().Single();
            var scroll = Descendants(list).OfType<ScrollViewer>().First(s => s.TemplatedParent == list);
            var columns = ((GridView)list.View).Columns;
            GridViewColumn? Column(string tag) => columns.SingleOrDefault(c => (string?)((GridViewColumnHeader)c.Header).Tag == tag);
            void Resize(double width) { manager.Width = width; manager.UpdateLayout(); manager.UpdateLayout(); }
            void AssertFits() => Assert.True(scroll.ExtentWidth <= scroll.ViewportWidth + 0.5, $"{scroll.ExtentWidth} > {scroll.ViewportWidth} at {manager.Width}");

            Assert.Equal(Visibility.Visible, scroll.ComputedVerticalScrollBarVisibility);
            AssertFits();
            Assert.Null(Column("Path"));
            Assert.NotNull(Column("Reminder"));
            var snippetAtDefault = Column("Snippet")!.Width;

            Resize(720);
            AssertFits();
            Assert.Null(Column("Reminder"));
            Assert.True(Column("Title")!.Width >= 110);
            Assert.True(Column("Snippet")!.Width >= 140);

            Resize(1300);
            AssertFits();
            Assert.NotNull(Column("Reminder"));
            Assert.True(Column("Snippet")!.Width > snippetAtDefault);

            Column("Title")!.Width = 200;
            Resize(1100);
            AssertFits();
            Assert.Equal(200, Column("Title")!.Width);
        }
        finally
        {
            manager?.Close();
            windows.Clear();
            foreach (var note in notes) note.Close();
            windows.AddRange(previous);
            if (System.IO.Directory.Exists(tempRoot)) System.IO.Directory.Delete(tempRoot, true);
        }
    }

    // 一覧から表示・非表示を切り替えても、一覧は付箋の後ろへ回らない。
    [WpfFact]
    public void ShowingAndHidingFromTheList_KeepsTheListInFront()
    {
        var app = (App)WpfApplicationFixture.Ensure();
        var field = typeof(App).GetField("_windows", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var windows = (List<StickyNoteWindow>)field.GetValue(app)!;
        var previous = windows.ToList();
        var tempRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ScreenPinNotes.Tests", Guid.NewGuid().ToString());
        var storage = new ScreenPinNotes.Services.StorageService(tempRoot);
        var note = new StickyNoteWindow(new ScreenPinNotes.ViewModels.StickyNoteViewModel(new ScreenPinNotes.Models.StickyNote { Title = "N", IsHidden = true }, app.Settings), storage);
        NoteManagerWindow? manager = null;
        try
        {
            windows.Clear();
            windows.Add(note);
            manager = new NoteManagerWindow();
            manager.Show();
            manager.UpdateLayout();
            var list = Descendants(manager).OfType<ListView>().Single();
            list.SelectedItem = list.Items[0];
            var toggle = typeof(NoteManagerWindow).GetMethod("SetSelectedVisibility", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            void Pump()
            {
                var frame = new System.Windows.Threading.DispatcherFrame();
                manager.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => frame.Continue = false);
                System.Windows.Threading.Dispatcher.PushFrame(frame);
            }

            toggle.Invoke(manager, [true]);
            Pump();
            Assert.True(note.IsVisible);
            var noteHandle = new System.Windows.Interop.WindowInteropHelper(note).Handle;
            var managerHandle = new System.Windows.Interop.WindowInteropHelper(manager).Handle;
            bool ManagerIsAboveNote()
            {
                for (var h = GetWindow(noteHandle, 3); h != IntPtr.Zero; h = GetWindow(h, 3))
                    if (h == managerHandle) return true;
                return false;
            }
            Assert.True(ManagerIsAboveNote());
            Assert.True(manager.IsActive);

            list.SelectedItem = list.Items[0];
            toggle.Invoke(manager, [false]);
            Pump();
            Assert.False(note.IsVisible);
            Assert.True(manager.IsActive);
        }
        finally
        {
            manager?.Close();
            windows.Clear();
            note.Close();
            windows.AddRange(previous);
            if (System.IO.Directory.Exists(tempRoot)) System.IO.Directory.Delete(tempRoot, true);
        }
    }

    // マウスを乗せた行も選んだ行も、テーマの色で塗られて文字が読める（WPF の既定の水色が出ない）。
    [WpfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rows_StayReadableWhenHoveredOrSelected(bool dark)
    {
        var app = (App)WpfApplicationFixture.Ensure();
        var field = typeof(App).GetField("_windows", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var windows = (List<StickyNoteWindow>)field.GetValue(app)!;
        var previous = windows.ToList();
        var theme = app.Settings.Theme;
        var tempRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ScreenPinNotes.Tests", Guid.NewGuid().ToString());
        app.Settings.Theme = dark ? "Dark" : "Light";
        var note = new StickyNoteWindow(new ScreenPinNotes.ViewModels.StickyNoteViewModel(
            new ScreenPinNotes.Models.StickyNote { Title = "Row" }, app.Settings), new ScreenPinNotes.Services.StorageService(tempRoot));
        NoteManagerWindow? manager = null;
        try
        {
            windows.Clear();
            windows.Add(note);
            manager = new NoteManagerWindow();
            manager.Show();
            manager.UpdateLayout();
            var root = (FrameworkElement)manager.Content;
            // 名前はウィンドウのタイトルに出ているので、本文では繰り返さない。
            Assert.DoesNotContain(Descendants(root).OfType<TextBlock>(), t => t.Text == manager.Title);
            var list = Descendants(root).OfType<ListView>().Single();
            var row = Descendants(list).OfType<ListViewItem>().Single();
            var card = ((SolidColorBrush)list.Background).Color;
            var text = ((SolidColorBrush)row.Foreground).Color;
            var hoverKey = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.GetValue(null)!;
            var grounds = new List<Color>();
            foreach (var (hovered, selected) in new[] { (false, false), (true, false), (false, true), (true, true) })
            {
                row.SetValue(hoverKey, hovered);
                row.IsSelected = selected;
                manager.UpdateLayout();
                Assert.Equal(hovered, row.GetValue(UIElement.IsMouseOverProperty));
                var ground = RowGround(row, card);
                Assert.True(ControlThemeTests.Contrast(text, ground) >= 4.5, $"hover={hovered} selected={selected}: {ground}");
                grounds.Add(ground);
            }
            Assert.Equal(4, grounds.Distinct().Count());
        }
        finally
        {
            manager?.Close();
            windows.Clear();
            note.Close();
            windows.AddRange(previous);
            app.Settings.Theme = theme;
            if (System.IO.Directory.Exists(tempRoot)) System.IO.Directory.Delete(tempRoot, true);
        }
    }

    /// <summary>行の右端近く（文字の無い所）に実際に描かれる色。</summary>
    private static Color RowGround(FrameworkElement row, Color card)
    {
        var bounds = new Rect(0, 0, Math.Floor(row.ActualWidth), Math.Floor(row.ActualHeight));
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            context.DrawRectangle(new SolidColorBrush(card), null, bounds);
            context.DrawRectangle(new VisualBrush(row) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, bounds);
        }
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)bounds.Width, (int)bounds.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(drawing);
        var pixel = new byte[4];
        bitmap.CopyPixels(new Int32Rect((int)bounds.Width - 5, (int)bounds.Height / 2, 1, 1), pixel, 4, 0);
        return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
}
