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
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ScreenPinNotes.Models;
using ScreenPinNotes.Services;
using ScreenPinNotes.ViewModels;
using ScreenPinNotes.Views;

namespace ScreenPinNotes.Tests;

public class ControlThemeTests
{
    [WpfFact]
    public void ControlsUseWindowPaletteAndKeepTheirInteractiveParts()
    {
        WpfApplicationFixture.Ensure();
        var window = new Window { Width = 400, Height = 300 };
        var vertical = new ScrollBar { Orientation = Orientation.Vertical, Minimum = 0, Maximum = 100, Value = 30, ViewportSize = 20, Height = 120 };
        var horizontal = new ScrollBar { Orientation = Orientation.Horizontal, Minimum = 0, Maximum = 100, Value = 40, ViewportSize = 20, Width = 200 };
        var header = new GridViewColumnHeader { Content = "Title", Width = 200 };
        var editor = new TextBox { Text = "日本語", Height = 30 };
        var check = new CheckBox { Content = "Enabled", IsChecked = true };
        var panel = new StackPanel();
        foreach (var item in new Control[] { vertical, horizontal, header, editor, check }) panel.Children.Add(item);
        window.Content = panel;
        try
        {
            ControlTheme.Apply(window, true, dialog: true);
            window.Show(); window.UpdateLayout();
            foreach (var bar in new[] { vertical, horizontal })
            {
                var track = Assert.IsType<Track>(bar.Template.FindName("PART_Track", bar));
                Assert.Equal(bar.Orientation, track.Orientation);
                Assert.Equal(bar.Value, track.Value);
                Assert.Equal(bar.Maximum, track.Maximum);
                Assert.NotNull(track.Thumb);
                Assert.NotNull(track.DecreaseRepeatButton.Command);
                Assert.Same(window.Resources["SettingsSurface"], bar.Background);
            }
            Assert.IsType<Thumb>(header.Template.FindName("PART_HeaderGripper", header));
            Assert.IsType<ScrollViewer>(editor.Template.FindName("PART_ContentHost", editor));
            Assert.Equal(Visibility.Visible, ((FrameworkElement)check.Template.FindName("Check", check)).Visibility);
            var dark = Assert.IsType<SolidColorBrush>(header.Background).Color;
            ControlTheme.Apply(window, false, dialog: true);
            window.UpdateLayout();
            Assert.NotEqual(dark, Assert.IsType<SolidColorBrush>(header.Background).Color);
            Assert.Same(window.Resources["SettingsText"], editor.CaretBrush);
            Assert.Same(window.Resources["SettingsSurface"], horizontal.Background);
        }
        finally { window.Close(); }
    }

    internal static double Contrast(Color a, Color b)
    {
        static double Channel(byte v) { var c = v / 255.0; return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        static double Luminance(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static ContentPresenter Label(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ContentPresenter presenter) return presenter;
            if (Label(child) is { } found) return found;
        }
        return null!;
    }

    // WPF 標準の日付欄は文字色が固定で、ダークでは地に溶けて読めなかった。
    [WpfTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void DatePicker_TextAndCalendarFollowTheTheme(bool dark)
    {
        WpfApplicationFixture.Ensure();
        var picker = new DatePicker { SelectedDate = new DateTime(2026, 12, 27), Width = 200 };
        var window = new Window { Width = 400, Height = 300, Content = picker };
        try
        {
            ControlTheme.Apply(window, dark);
            window.Show(); window.UpdateLayout();
            var text = (DatePickerTextBox)picker.Template.FindName("PART_TextBox", picker);
            Assert.Contains("27", text.Text);
            var surface = ((SolidColorBrush)picker.Background).Color;
            Assert.True(Contrast(((SolidColorBrush)text.Foreground).Color, surface) >= 4.5);

            picker.IsDropDownOpen = true;
            var popup = (Popup)picker.Template.FindName("PART_Popup", picker);
            var calendar = Assert.IsType<System.Windows.Controls.Calendar>(popup.Child);
            calendar.UpdateLayout();
            var item = (CalendarItem)calendar.Template.FindName("PART_CalendarItem", calendar);
            var month = (Grid)item.Template.FindName("PART_MonthView", item);
            var days = month.Children.OfType<CalendarDayButton>().ToList();
            Assert.Equal(42, days.Count);
            // ボタンの Foreground ではなく、テンプレートの中で実際に描かれる文字の色を見る。
            Assert.All(days, d =>
            {
                var label = Label(d);
                var ground = d.IsSelected ? ((SolidColorBrush)window.Resources["SettingsAccent"]).Color : surface;
                Assert.True(Contrast(((SolidColorBrush)label.GetValue(System.Windows.Documents.TextElement.ForegroundProperty)).Color, ground) >= 4.5);
            });
            Assert.Single(days, d => d.IsSelected);

            calendar.DisplayMode = CalendarMode.Year;
            calendar.UpdateLayout();
            Assert.Equal(Visibility.Hidden, month.Visibility);
            var year = (Grid)item.Template.FindName("PART_YearView", item);
            Assert.Equal(Visibility.Visible, year.Visibility);
            var months = year.Children.OfType<CalendarButton>().ToList();
            Assert.Equal(12, months.Count);
            Assert.All(months.Where(m => !m.HasSelectedDays), m => Assert.True(
                Contrast(((SolidColorBrush)Label(m).GetValue(System.Windows.Documents.TextElement.ForegroundProperty)).Color, surface) >= 4.5));
        }
        finally { picker.IsDropDownOpen = false; window.Close(); }
    }

    // 縦横のスクロールバーが交わる角に、テーマの色の四角を出さない。
    [WpfTheory]
    [InlineData("ContentBox")]
    [InlineData("BodyEditBox")]
    public void NoteScrollCorner_IsTransparent(string name)
    {
        var app = (App)WpfApplicationFixture.Ensure();
        var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ScreenPinNotes.Tests", Guid.NewGuid().ToString());
        var window = new ScreenPinNotes.Views.StickyNoteWindow(
            new ScreenPinNotes.ViewModels.StickyNoteViewModel(new ScreenPinNotes.Models.StickyNote(), app.Settings), new StorageService(root));
        try
        {
            var box = (FrameworkElement)window.FindName(name);
            Assert.Equal(Colors.Transparent, ((SolidColorBrush)box.FindResource(SystemColors.ControlBrushKey)).Color);
        }
        finally
        {
            window.Close();
            if (System.IO.Directory.Exists(root)) System.IO.Directory.Delete(root, true);
        }
    }

    // 色は UiPalette にだけ書く。画面ごとに書くと、ダークの地が画面によって違う色になる。
    [WpfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryPopupSurface_UsesTheSharedPalette(bool dark)
    {
        WpfApplicationFixture.Ensure();
        var settings = App.Current.Settings;
        var theme = settings.Theme;
        var root = Path.Combine(Path.GetTempPath(), "spn-palette-" + Guid.NewGuid().ToString("N"));
        settings.Theme = dark ? "Dark" : "Light";
        StickyNoteWindow? note = null;
        NoteManagerWindow? list = null;
        try
        {
            var palette = UiPalette.For(dark);
            note = new StickyNoteWindow(new StickyNoteViewModel(new StickyNote(), settings), new StorageService(root));
            Assert.Equal(palette.Card, ((SolidColorBrush)note.ToolbarBackground).Color);
            Assert.Equal(palette.Border, ((SolidColorBrush)note.ToolbarBorderBrush).Color);
            Assert.Equal(palette.Card, ((SolidColorBrush)TrayMenu.Build([], dark).Background).Color);

            list = new NoteManagerWindow();
            Assert.Equal(palette.Page, ((SolidColorBrush)list.Background).Color);
            Assert.Equal(palette.ControlOnCard, ((SolidColorBrush)list.Resources["SettingsSurface"]).Color);
        }
        finally
        {
            list?.Close();
            note?.Close();
            settings.Theme = theme;
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Palette_TextIsReadableOnEverySurface(bool dark)
    {
        var p = UiPalette.For(dark);
        Assert.All(new[] { p.Window, p.Page, p.Card, p.Control, p.ControlOnCard, p.Hover, p.Footer },
            ground => Assert.True(Contrast(p.Text, ground) >= 4.5));
        Assert.All(new[] { p.Window, p.Page, p.Card }, ground =>
        {
            Assert.True(Contrast(p.Muted, ground) >= 4.5);
            Assert.True(Contrast(p.Accent, ground) >= 4.5);
        });
        Assert.True(Contrast(p.OnAccent, p.Accent) >= 4.5);
    }
}
