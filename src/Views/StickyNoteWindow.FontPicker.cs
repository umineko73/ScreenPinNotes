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
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using ScreenPinNotes.Services;
using WpfButton     = System.Windows.Controls.Button;
using WpfBrushes    = System.Windows.Media.Brushes;
using WpfFontFamily = System.Windows.Media.FontFamily;
using WpfListBox    = System.Windows.Controls.ListBox;
using WpfTextBox    = System.Windows.Controls.TextBox;

namespace ScreenPinNotes.Views;

public partial class StickyNoteWindow
{
    // ─── フォントピッカー ────────────────────────────────────────
    //
    // 検索欄に入力先を置いたまま、↑↓ と Enter でも選べる。各行はその書体で描く。
    // 画面に見える行だけを作るので、フォントが多くても開くのは遅くならない。

    private static Style? _fontRowStyle;

    /// <summary>行。左に今のフォントのチェック、名前はその書体。読めない書体もあるので名前をツールチップにも出す。</summary>
    private static Style FontRowStyle => _fontRowStyle ??= CreateFontRowStyle();

    private static Style CreateFontRowStyle()
    {
        var style = (Style)XamlReader.Parse("""
        <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
               xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ListBoxItem">
          <Setter Property="Focusable" Value="False"/>
          <Setter Property="AutomationProperties.Name" Value="{Binding DisplayName}"/>
          <Setter Property="Template">
            <Setter.Value>
              <ControlTemplate TargetType="ListBoxItem">
                <StackPanel>
                  <TextBlock x:Name="Heading" Text="{Binding Heading}" FontSize="12" FontWeight="SemiBold" Opacity="0.7"
                             Margin="6,8,0,3" IsHitTestVisible="False"/>
                  <Grid x:Name="Row" Height="30" Background="Transparent" Cursor="Hand" ToolTip="{Binding DisplayName}">
                    <Border x:Name="Hover" CornerRadius="4" Background="{TemplateBinding Foreground}" Opacity="0"/>
                    <TextBlock x:Name="Check" Text="&#xE73E;" FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="12"
                               Margin="8,0,0,0" VerticalAlignment="Center" HorizontalAlignment="Left" Visibility="Hidden"/>
                    <TextBlock Text="{Binding DisplayName}" FontFamily="{Binding Source}" FontSize="15" Margin="28,0,8,0"
                               VerticalAlignment="Center" TextTrimming="CharacterEllipsis" ClipToBounds="True"/>
                  </Grid>
                </StackPanel>
                <ControlTemplate.Triggers>
                  <DataTrigger Binding="{Binding Heading}" Value="{x:Null}"><Setter TargetName="Heading" Property="Visibility" Value="Collapsed"/></DataTrigger>
                  <DataTrigger Binding="{Binding IsCurrent}" Value="True"><Setter TargetName="Check" Property="Visibility" Value="Visible"/></DataTrigger>
                  <Trigger SourceName="Row" Property="IsMouseOver" Value="True"><Setter TargetName="Hover" Property="Opacity" Value="0.08"/></Trigger>
                  <Trigger Property="IsSelected" Value="True"><Setter TargetName="Hover" Property="Opacity" Value="0.14"/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </Setter.Value>
          </Setter>
        </Style>
        """);
        style.Seal(); // 作ったスレッド以外からも使えるようにする
        return style;
    }

    private FadingPopup BuildFontPopup()
    {
        var search = new WpfTextBox
        {
            Padding = new Thickness(28, 5, 6, 5), FontSize = 13, MaxLength = 100,
            FontFamily = new WpfFontFamily("Yu Gothic UI"),
        };
        System.Windows.Automation.AutomationProperties.SetName(search, LocalizationService.T("FontSearch"));
        var searchIcon = GlyphText(UiIcons.Search, 13);
        searchIcon.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        searchIcon.Margin = new Thickness(9, 0, 0, 0);
        var placeholder = new TextBlock
        {
            Text = LocalizationService.T("FontSearch"), FontSize = 13, Margin = new Thickness(31, 0, 0, 0),
            VerticalAlignment = System.Windows.VerticalAlignment.Center,
        };
        foreach (var hint in new[] { searchIcon, placeholder })
        {
            hint.Foreground = PopupForegroundBrush();
            hint.Opacity = 0.6;
            hint.IsHitTestVisible = false;
        }
        var searchRow = new Grid { Margin = new Thickness(2, 2, 2, 6) };
        searchRow.Children.Add(search);
        searchRow.Children.Add(searchIcon);
        searchRow.Children.Add(placeholder);

        var list = new WpfListBox
        {
            Height = 330, BorderThickness = new Thickness(0), Padding = new Thickness(0),
            Background = WpfBrushes.Transparent, Foreground = PopupForegroundBrush(),
            ItemContainerStyle = FontRowStyle, Focusable = false,
            FontFamily = new WpfFontFamily("Yu Gothic UI"),
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        VirtualizingPanel.SetIsVirtualizing(list, true);
        VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);

        var status = new TextBlock
        {
            Margin = new Thickness(8), FontSize = 13, TextWrapping = TextWrapping.Wrap,
            Foreground = PopupForegroundBrush(), Visibility = Visibility.Collapsed,
        };
        var retry = new WpfButton
        {
            Content = LocalizationService.T("Retry"), Visibility = Visibility.Collapsed,
            Margin = new Thickness(8, 36, 8, 0), Padding = new Thickness(12, 4, 12, 4),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Left, VerticalAlignment = System.Windows.VerticalAlignment.Top,
        };
        // 読込み中や0件でもカードの大きさを変えないよう、案内は一覧に重ねる。
        var body = new Grid();
        body.Children.Add(list);
        body.Children.Add(status);
        body.Children.Add(retry);
        var panel = new StackPanel { Width = 300 };
        panel.Resources["SettingsSurface"] = PopupBackgroundBrush();   // スクロールバーの地
        panel.Children.Add(searchRow);
        panel.Children.Add(body);
        var popup = CreatePickerPopup(panel);

        var loading = false;
        FontCatalog.Entry[]? fonts = null;

        void ShowStatus(string? key, bool canRetry = false)
        {
            status.Text = key == null ? "" : LocalizationService.T(key);
            status.Visibility = key == null ? Visibility.Collapsed : Visibility.Visible;
            retry.Visibility = canRetry ? Visibility.Visible : Visibility.Collapsed;
        }
        void ShowFonts(bool toTop)
        {
            if (fonts == null) return;
            var rows = FontCatalog.BuildRows(fonts, Settings.FontUsage, ViewModel.FontFamily, search.Text,
                LocalizationService.T("FontsFrequent"), LocalizationService.T("FontsAll"));
            if (!toTop && list.ItemsSource is FontCatalog.Row[] shown && shown.SequenceEqual(rows)) return;
            list.ItemsSource = rows;
            // 絞り込んだら先頭を選び、そのまま Enter で決められるようにする。
            list.SelectedIndex = search.Text.Trim().Length > 0 && rows.Length > 0 ? 0 : -1;
            ShowStatus(rows.Length == 0 ? "FontsNoMatch" : null);
            if (rows.Length > 0) list.ScrollIntoView(rows[0]);
        }
        async Task Load()
        {
            if (fonts != null) { ShowFonts(toTop: true); return; }
            if (loading) return;
            loading = true;
            ShowStatus("FontsLoading");
            try
            {
                // Show names immediately; symbol metadata inspection never blocks the first list.
                fonts = await FontCatalog.LoadAsync();
                ShowFonts(toTop: true);
                fonts = await FontCatalog.FilterAsync(fonts);
                ShowFonts(toTop: false);
            }
            catch (Exception ex)
            {
                fonts = null;
                ShowStatus("FontsLoadFailed", canRetry: true);
                ErrorReporter.ReportNonFatal("Load installed fonts", ex);
            }
            finally { loading = false; }
        }
        void Choose(FontCatalog.Row row)
        {
            popup.IsOpen = false;
            ViewModel.FontFamily = row.Source;
            var count = Settings.FontUsage.GetValueOrDefault(row.Source);
            Settings.FontUsage[row.Source] = (int)Math.Min(int.MaxValue, (long)Math.Max(0, count) + 1);
            _storage.SaveSettings(Settings);
            RequestSave();
        }

        search.TextChanged += (_, _) =>
        {
            placeholder.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (popup.IsOpen) ShowFonts(toTop: true);
        };
        search.PreviewKeyDown += (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Down or Key.Up or Key.PageDown or Key.PageUp when list.Items.Count > 0:
                    var step = e.Key switch { Key.Down => 1, Key.Up => -1, Key.PageDown => 10, _ => -10 };
                    list.SelectedIndex = Math.Clamp(list.SelectedIndex + step, 0, list.Items.Count - 1);
                    list.ScrollIntoView(list.SelectedItem);
                    break;
                case Key.Enter:
                    if (list.SelectedItem is FontCatalog.Row row) Choose(row);
                    break;
                case Key.Escape:
                    if (search.Text.Length > 0) search.Clear();
                    else popup.IsOpen = false;
                    break;
                default: return;
            }
            e.Handled = true;
        };
        list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject source &&
                ItemsControl.ContainerFromElement(list, source) is ListBoxItem { DataContext: FontCatalog.Row row })
                Choose(row);
        };
        popup.Opened += async (_, _) =>
        {
            search.Clear();
            // メニューを閉じた後の入力先の戻しより後に、検索欄へ移す。
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (popup.IsOpen) search.Focus(); });
            await Load();
        };
        retry.Click += async (_, _) => await Load();
        return popup;
    }
}
