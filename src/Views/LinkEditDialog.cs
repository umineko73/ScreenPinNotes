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
using ScreenPinNotes.Services;
using TextBox = System.Windows.Controls.TextBox;

namespace ScreenPinNotes.Views;

public sealed class LinkEditDialog : Window
{
    /// <summary>開いたときのURL欄の高さ。3行分。</summary>
    private const double UrlHeight = 66;

    private readonly TextBox _label;
    private readonly TextBox _url;
    public string LinkLabel => _label.Text;
    public string LinkTarget => _url.Text.Trim();

    public LinkEditDialog(Window owner, string label, string url)
    {
        Owner = owner;
        ControlTheme.Apply(this, App.Current.Settings.IsDarkTheme, dialog: true);
        Title = LocalizationService.T("EditMarkdownLink");
        DialogLayout.ApplyFont(this);
        Width = 480; MinWidth = 360; SizeToContent = SizeToContent.Height;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Topmost = owner.Topmost;
        var grid = new Grid();
        foreach (var height in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star) })
            grid.RowDefinitions.Add(new RowDefinition { Height = height });
        void Add(UIElement element, int row) { Grid.SetRow(element, row); grid.Children.Add(element); }
        Add(new TextBlock { Text = LocalizationService.T("LinkDisplayText") }, 0);
        _label = new TextBox { Text = label, Padding = new Thickness(6, 5, 6, 5), Margin = new Thickness(0, 6, 0, 12) };
        Add(_label, 1);
        Add(new TextBlock { Text = "URL" }, 2);
        _url = new TextBox { Text = url, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(6, 5, 6, 5), Height = UrlHeight, Margin = new Thickness(0, 6, 0, 0) };
        Add(_url, 3);
        var ok = DialogLayout.Button(LocalizationService.T("OK"), "AccentButton");
        ok.IsDefault = true;
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(LinkTarget) || LinkTarget.IndexOfAny(['\r', '\n', '<', '>']) >= 0 || !LinkDetector.IsLinkTarget(LinkTarget))
            {
                ConfirmationDialog.Inform(this, LocalizationService.T("InvalidLinkTarget"), Title, DialogKind.Warning);
                _url.Focus();
                return;
            }
            DialogResult = true;
        };
        var cancel = DialogLayout.Button(LocalizationService.T("Cancel"));
        cancel.IsCancel = true;
        Content = DialogLayout.Build(grid, [ok, cancel]);
        Loaded += (_, _) =>
        {
            // 開くときは中身に合わせ、そのあとはウィンドウを広げた分だけURL欄を伸ばす。
            SizeToContent = SizeToContent.Manual;
            MinHeight = ActualHeight;
            _url.Height = double.NaN;
            _label.Focus();
        };
    }
}
