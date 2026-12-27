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
using ScreenPinNotes.Models;
using ScreenPinNotes.Services;

namespace ScreenPinNotes.Views;

public sealed class ImportConflictDialog : Window
{
    public StorageService.ImportConflictAction Action { get; private set; } = StorageService.ImportConflictAction.Skip;

    public ImportConflictDialog(StickyNote note)
    {
        Title = LocalizationService.T("ImportConflictTitle");
        Width = 540;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = false;
        Topmost = true;
        ControlTheme.Apply(this, App.Current.Settings.IsDarkTheme, dialog: true);
        DialogLayout.ApplyFont(this);
        var message = new TextBlock
        {
            Text = string.Format(LocalizationService.T("ImportConflictMessage"), note.Title, note.Id),
            TextWrapping = TextWrapping.Wrap,
        };
        // 両方残る「名前を変える」を主ボタンにする。Enter と Esc は、何も変えない「インポートしない」。
        var rename = Choice("ImportConflictRename", StorageService.ImportConflictAction.Rename, "AccentButton");
        var overwrite = Choice("ImportConflictOverwrite", StorageService.ImportConflictAction.Overwrite);
        var skip = Choice("ImportConflictSkip", StorageService.ImportConflictAction.Skip);
        skip.IsCancel = skip.IsDefault = true;
        Content = DialogLayout.Build(message, [rename, overwrite, skip]);
        Loaded += (_, _) => skip.Focus();
    }

    private System.Windows.Controls.Button Choice(string key, StorageService.ImportConflictAction action, string? style = null)
    {
        var button = DialogLayout.Button(LocalizationService.T(key), style);
        button.Click += (_, _) => { Action = action; DialogResult = true; };
        return button;
    }
}
