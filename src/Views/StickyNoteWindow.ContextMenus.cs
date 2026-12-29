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

using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using ScreenPinNotes.Models;
using ScreenPinNotes.Services;
using ScreenPinNotes.ViewModels;
using WpfBrushes     = System.Windows.Media.Brushes;
using WpfButton      = System.Windows.Controls.Button;
using WpfBitmapImage = System.Windows.Media.Imaging.BitmapImage;
using WpfCheckBox    = System.Windows.Controls.CheckBox;
using WpfColor       = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfCursors     = System.Windows.Input.Cursors;
using WpfDataFormats = System.Windows.DataFormats;
using WpfFontFamily  = System.Windows.Media.FontFamily;
using WpfImage       = System.Windows.Controls.Image;
using WpfListBox     = System.Windows.Controls.ListBox;
using WpfSolidBrush  = System.Windows.Media.SolidColorBrush;


namespace ScreenPinNotes.Views;

public partial class StickyNoteWindow
{
    // ─── コンテキストメニュー ────────────────────────────────────

    private void ConfigureContextMenuTheme(ContextMenu menu)
    {
        menu.Resources[typeof(MenuItem)] = FindResource("NoteContextMenuItemStyle");
        // メニューの中の区切り線は、型ではなくこのキーのスタイルを使う。
        menu.Resources[MenuItem.SeparatorStyleKey] = FindResource("NoteMenuSeparatorStyle");
        void UpdateTheme()
        {
            menu.Background = PopupBackgroundBrush();
            menu.Foreground = PopupForegroundBrush();
            menu.BorderBrush = PopupBorderBrush();
            // Submenu popups use their own visual tree; provide explicit resources
            // instead of relying on the platform MenuItem template's light palette.
            menu.Resources["NoteMenuBackground"] = menu.Background;
            menu.Resources["NoteMenuForeground"] = menu.Foreground;
            menu.Resources["NoteMenuBorder"] = menu.BorderBrush;
            var highlight = ((WpfSolidBrush)menu.Foreground).Color;
            highlight.A = 32;
            menu.Resources["NoteMenuHighlight"] = new WpfSolidBrush(highlight);
            if (menu.Tag is Border toolbar) toolbar.Background = menu.Background;
        }
        UpdateTheme();
        menu.Opened += (_, _) => UpdateTheme();
    }

    /// <summary>トレイメニューと同じ大きさの線のアイコン。</summary>
    private static TextBlock MenuIcon(string glyph)
        => new() { Text = glyph, FontFamily = UiIcons.Font, FontSize = 14 };

    /// <summary>外部ファイルの付箋は、ファイルを残して付箋だけを外す。ごみ箱の絵は出さない。</summary>
    private void UpdateDeleteItem(MenuItem item)
    {
        var external = ViewModel.Model.IsExternalContent;
        item.Header = LocalizationService.T(external ? "UnlinkExternalNote" : "Delete");
        ((TextBlock)item.Icon).Text = external ? UiIcons.Cancel : UiIcons.Delete;
        item.IsEnabled = !ViewModel.IsReadOnly || external;
    }

    /// <summary>
    /// 使えない項目はスタイル（NoteContextMenuItemStyle）が隠す。残った区切り線が端に出たり
    /// 2本続いたりしないように、開いたときと、開いている間に使えるかどうかが変わったときに整える。
    /// </summary>
    private static void KeepSeparatorsTidy(ContextMenu menu)
    {
        menu.Opened += (_, _) => TidySeparators(menu);
        foreach (var item in menu.Items.OfType<MenuItem>())
            item.IsEnabledChanged += (_, _) => { if (menu.IsOpen) TidySeparators(menu); };
    }

    private static void TidySeparators(ItemsControl menu)
    {
        var anyAbove = false;
        Separator? pending = null;
        foreach (var child in menu.Items.OfType<FrameworkElement>())
        {
            if (child is Separator separator)
            {
                separator.Visibility = Visibility.Collapsed;
                if (anyAbove) pending = separator;
            }
            else if (child.Visibility == Visibility.Visible && child.IsEnabled)
            {
                if (pending != null) pending.Visibility = Visibility.Visible;
                pending = null;
                anyAbove = true;
            }
        }
    }

    private ContextMenu BuildContentContextMenu()
    {
        _openLinkItem    = new MenuItem { Header = LocalizationService.T("OpenLink"), Icon = MenuIcon(UiIcons.OpenInNew), Visibility = Visibility.Collapsed };
        _copyLinkItem    = new MenuItem { Header = LocalizationService.T("CopyLink"), Icon = MenuIcon(UiIcons.Link), Visibility = Visibility.Collapsed };
        _linkMenuSeparator = new Separator { Visibility = Visibility.Collapsed };
        _convertLinkItem = new MenuItem { Header = LocalizationService.T("ConvertLink"), Icon = MenuIcon(UiIcons.Link), IsEnabled = false };
        _pasteMarkdownLinkItem = new MenuItem { Header = LocalizationService.T("PasteMarkdownLink"), Icon = MenuIcon(UiIcons.Link), IsEnabled = false };
        _pasteExcelTableItem = BuildPasteExcelTableMenuItem();
        _copyExcelTableItem = new MenuItem { Header = LocalizationService.T("CopyExcelTable"), Icon = MenuIcon(UiIcons.Table), IsEnabled = false };
        _fitWindowToImagesItem = new MenuItem { Header = LocalizationService.T("FitWindowToImages"), Icon = MenuIcon(UiIcons.FitPage), IsEnabled = false };
        var cutItem = new MenuItem { Header = LocalizationService.T("Cut"), Icon = MenuIcon(UiIcons.Cut), Command = ApplicationCommands.Cut, CommandTarget = ContentBox };
        var pasteItem = new MenuItem { Header = LocalizationService.T("Paste"), Icon = MenuIcon(UiIcons.Paste), Command = ApplicationCommands.Paste, CommandTarget = ContentBox };
        var readOnlyItem = BuildReadOnlyMenuItem();
        var externalItem = BuildExternalContentMenuItem();
        var reminderItem = BuildReminderMenuItem();
        var deleteItem = new MenuItem { Header = LocalizationService.T("Delete"), Icon = MenuIcon(UiIcons.Delete) };
        _openLinkItem.Click    += OpenLink_Click;
        _copyLinkItem.Click    += CopyLink_Click;
        _convertLinkItem.Click += ConvertLink_Click;
        _pasteMarkdownLinkItem.Click += PasteMarkdownLink_Click;
        _copyExcelTableItem.Click += CopyExcelTable_Click;
        _fitWindowToImagesItem.Click += (_, _) => FitWindowToMarkdownImages();
        deleteItem.Click += Close_Click;

        var quickRow = BuildQuickActionsRow(out var quickIconButton);

        var cm = new ContextMenu { Tag = quickRow, Template = (ControlTemplate)FindResource("NoteContextMenuTemplate"), Background = PopupBackgroundBrush(), Foreground = PopupForegroundBrush(), BorderBrush = PopupBorderBrush() };
        ConfigureContextMenuTheme(cm);
        // 画像や札の上で開いたときだけ出す項目。先頭に置くのは、そこを右クリック
        // した人が探しに行かなくて済むようにするため。
        foreach (var chipItem in BuildFileChipMenuItems())
            cm.Items.Add(chipItem);
        foreach (var imageItem in BuildImageMenuItems())
            cm.Items.Add(imageItem);
        cm.Items.Add(_openLinkItem);
        cm.Items.Add(_copyLinkItem);
        cm.Items.Add(_linkMenuSeparator);
        cm.Items.Add(cutItem);
        cm.Items.Add(new MenuItem { Header = LocalizationService.T("Copy"), Icon = MenuIcon(UiIcons.Copy), Command = ApplicationCommands.Copy, CommandTarget = ContentBox });
        cm.Items.Add(pasteItem);
        cm.Items.Add(new MenuItem { Header = LocalizationService.T("SelectAll"), Icon = MenuIcon(UiIcons.SelectAll), Command = ApplicationCommands.SelectAll, CommandTarget = ContentBox });
        cm.Items.Add(_pasteMarkdownLinkItem);
        cm.Items.Add(new Separator());
        cm.Items.Add(_pasteExcelTableItem);
        cm.Items.Add(_copyExcelTableItem);
        // 設定を読み直すとメニューごと作り直すので、区切り線も毎回新しく作る
        // （同じ Separator は2つのメニューにぶら下げられない）。
        _fitWindowToImagesSeparator = new Separator();
        cm.Items.Add(_fitWindowToImagesSeparator);
        cm.Items.Add(_fitWindowToImagesItem);
        cm.Items.Add(new Separator());
        cm.Items.Add(_convertLinkItem);
        cm.Items.Add(new Separator());
        // タイトルバーを隠しているとタイトル右クリックに届かないので、
        // タイトル側にしかなかった項目もここから使えるようにする。
        var contentEditTitleItem = BuildEditTitleMenuItem();
        cm.Items.Add(contentEditTitleItem);
        var contentZOrderItem = BuildZOrderMenuItem();
        cm.Items.Add(contentZOrderItem);
        var contentOpacityItem = BuildOpacityMenuItem();
        cm.Items.Add(contentOpacityItem);
        var hideTitleBarItem = BuildHideTitleBarMenuItem();
        cm.Items.Add(hideTitleBarItem);
        var contentResetPositionSeparationItem = BuildResetPositionSeparationMenuItem();
        cm.Items.Add(contentResetPositionSeparationItem);
        cm.Items.Add(new Separator());
        cm.Items.Add(reminderItem);
        cm.Items.Add(externalItem);
        cm.Items.Add(readOnlyItem);
        cm.Items.Add(BuildHistoryMenuItem(cm));
        cm.Items.Add(new Separator());
        cm.Items.Add(BuildDuplicateNoteMenuItem());
        var hideItem = new MenuItem { Header = LocalizationService.T("HideNote"), Icon = MenuIcon(UiIcons.Hide) };
        hideItem.Click += (_, _) => _host?.HideNote(ViewModel.Model.Id);
        cm.Items.Add(hideItem);
        cm.Items.Add(deleteItem);
        AddAppItems(cm, onlyWhenTitleBarHidden: true);
        cm.Opened += (_, _) =>
        {
            hideTitleBarItem.IsChecked = ViewModel.IsTitleBarHidden;
            UpdateOpacityMenuChecks(contentOpacityItem);
            var canEdit = !IsContentReadOnly();
            contentEditTitleItem.IsEnabled = canEdit;
            contentResetPositionSeparationItem.IsEnabled = ViewModel.IsPositionSeparated;
            cutItem.IsEnabled = canEdit && _isEditMode && ContentBox.Selection.IsEmpty == false;
            pasteItem.IsEnabled = canEdit && _isEditMode && (TryGetClipboardText(out _) || ClipboardHasImage());
            quickIconButton.IsEnabled = !ViewModel.Model.IsExternalContent;
            readOnlyItem.IsChecked = ViewModel.IsReadOnly;
            readOnlyItem.IsEnabled = !ViewModel.Model.IsExternalContent;
            externalItem.Visibility = ViewModel.Model.IsExternalContent ? Visibility.Visible : Visibility.Collapsed;
            if (externalItem.Tag is MenuItem externalTailModeItem)
                externalTailModeItem.IsChecked = ViewModel.Model.ExternalTailMode;
            UpdateDeleteItem(deleteItem);
        };
        KeepSeparatorsTidy(cm);
        return cm;
    }

    private ContextMenu BuildBodyEditContextMenu()
    {
        var pasteMarkdownLinkItem = new MenuItem { Header = LocalizationService.T("PasteMarkdownLink"), Icon = MenuIcon(UiIcons.Link), IsEnabled = false };
        var pasteExcelTableItem = BuildPasteExcelTableMenuItem();
        var cutItem = new MenuItem { Header = LocalizationService.T("Cut"), Icon = MenuIcon(UiIcons.Cut), Command = ApplicationCommands.Cut, CommandTarget = BodyEditBox };
        var copyItem = new MenuItem { Header = LocalizationService.T("Copy"), Icon = MenuIcon(UiIcons.Copy), Command = ApplicationCommands.Copy, CommandTarget = BodyEditBox };
        var pasteItem = new MenuItem { Header = LocalizationService.T("Paste"), Icon = MenuIcon(UiIcons.Paste), InputGestureText = "Ctrl+V" };
        var readOnlyItem = BuildReadOnlyMenuItem();
        var externalItem = BuildExternalContentMenuItem();
        var reminderItem = BuildReminderMenuItem();
        var hideItem = new MenuItem { Header = LocalizationService.T("HideNote"), Icon = MenuIcon(UiIcons.Hide) };
        var deleteItem = new MenuItem { Header = LocalizationService.T("Delete"), Icon = MenuIcon(UiIcons.Delete) };

        pasteItem.Click += (_, _) => PasteFromClipboard();
        pasteMarkdownLinkItem.Click += PasteMarkdownLink_Click;
        hideItem.Click += (_, _) => _host?.HideNote(ViewModel.Model.Id);
        deleteItem.Click += Close_Click;

        MarkdownLinkEditor.Link? selectedLink = null;
        var editLinkItem = new MenuItem { Header = LocalizationService.T("EditMarkdownLink"), Icon = MenuIcon(UiIcons.Edit) };
        editLinkItem.Click += (_, _) =>
        {
            var link = selectedLink;
            if (link == null) return;
            OpenPickerAfterContextMenuClosed(() => EditMarkdownLink(link));
        };

        var quickRow = BuildQuickActionsRow(out var quickIconButton);

        var cm = new ContextMenu { Tag = quickRow, Template = (ControlTemplate)FindResource("NoteContextMenuTemplate"), Background = PopupBackgroundBrush(), Foreground = PopupForegroundBrush(), BorderBrush = PopupBorderBrush() };
        ConfigureContextMenuTheme(cm);
        cm.Items.Add(cutItem);
        cm.Items.Add(copyItem);
        cm.Items.Add(pasteItem);
        cm.Items.Add(new MenuItem { Header = LocalizationService.T("SelectAll"), Icon = MenuIcon(UiIcons.SelectAll), Command = ApplicationCommands.SelectAll, CommandTarget = BodyEditBox });
        cm.Items.Add(pasteMarkdownLinkItem);
        cm.Items.Add(editLinkItem);
        var formattingMenu = BuildMarkdownFormattingMenu();
        cm.Items.Add(formattingMenu);
        cm.Items.Add(new Separator());
        cm.Items.Add(pasteExcelTableItem);
        cm.Items.Add(new Separator());
        var editOpacityItem = BuildOpacityMenuItem();
        cm.Items.Add(editOpacityItem);
        var editHideTitleBarItem = BuildHideTitleBarMenuItem();
        cm.Items.Add(editHideTitleBarItem);
        cm.Items.Add(new Separator());
        cm.Items.Add(reminderItem);
        cm.Items.Add(externalItem);
        cm.Items.Add(readOnlyItem);
        cm.Items.Add(BuildHistoryMenuItem(cm));
        cm.Items.Add(new Separator());
        cm.Items.Add(BuildDuplicateNoteMenuItem());
        cm.Items.Add(hideItem);
        cm.Items.Add(deleteItem);
        AddAppItems(cm, onlyWhenTitleBarHidden: true);
        cm.Opened += (_, _) =>
        {
            editHideTitleBarItem.IsChecked = ViewModel.IsTitleBarHidden;
            UpdateOpacityMenuChecks(editOpacityItem);
            var canEdit = !IsContentReadOnly();
            selectedLink = MarkdownLinkEditor.FindAt(BodyEditBox.Text, BodyEditBox.SelectionStart);
            editLinkItem.IsEnabled = canEdit && selectedLink != null;
            formattingMenu.IsEnabled = canEdit;
            cutItem.IsEnabled = canEdit && BodyEditBox.SelectionLength > 0;
            copyItem.IsEnabled = BodyEditBox.SelectionLength > 0;
            pasteItem.IsEnabled = canEdit && (TryGetClipboardText(out _) || ClipboardHasImage());
            quickIconButton.IsEnabled = !ViewModel.Model.IsExternalContent;
            pasteMarkdownLinkItem.IsEnabled =
                canEdit &&
                TryGetClipboardText(out var clipboardText) &&
                LinkDetector.IsExactLink(clipboardText.Trim());
            pasteExcelTableItem.IsEnabled =
                canEdit &&
                TryGetClipboardText(out clipboardText) &&
                MarkdownTableClipboard.TryTabularTextToMarkdownTable(clipboardText, useFirstRowAsHeader: true, out _);
            readOnlyItem.IsChecked = ViewModel.IsReadOnly;
            readOnlyItem.IsEnabled = !ViewModel.Model.IsExternalContent;
            externalItem.Visibility = ViewModel.Model.IsExternalContent ? Visibility.Visible : Visibility.Collapsed;
            if (externalItem.Tag is MenuItem externalTailModeItem)
                externalTailModeItem.IsChecked = ViewModel.Model.ExternalTailMode;
            UpdateDeleteItem(deleteItem);
        };
        KeepSeparatorsTidy(cm);
        return cm;
    }

    private bool _isLinkEditDialogOpen;

    private void EditMarkdownLink(MarkdownLinkEditor.Link link)
    {
        if (!IsBodyEditing() || IsContentReadOnly()) return;
        var original = BodyEditBox.Text;
        _suppressViewMode = true;
        _isLinkEditDialogOpen = true;
        HideEditToolbar();
        try
        {
            var dialog = new LinkEditDialog(this, link.Label, link.Target);
            if (dialog.ShowDialog() != true || BodyEditBox.Text != original || IsContentReadOnly()) return;
            var replacement = MarkdownLinkFormatter.Build(dialog.LinkLabel, dialog.LinkTarget);
            var updated = original.Remove(link.Start, link.Length).Insert(link.Start, replacement);
            if (!CanAcceptNoteContent(updated)) return;
            BodyEditBox.Select(link.Start, link.Length);
            BodyEditBox.SelectedText = replacement;
            BodyEditBox.Select(link.Start, replacement.Length);
        }
        finally
        {
            _isLinkEditDialogOpen = false;
            _suppressViewMode = false;
            if (!_isClosed && IsVisible)
            {
                BodyEditBox.Focus();
                ShowEditToolbar();
            }
        }
    }
    private ContextMenu BuildTitleContextMenu()
    {
        var editItem = BuildEditTitleMenuItem();
        var cutItem = new MenuItem { Header = LocalizationService.T("Cut"), Icon = MenuIcon(UiIcons.Cut) };
        var copyItem = new MenuItem { Header = LocalizationService.T("Copy"), Icon = MenuIcon(UiIcons.Copy) };
        var pasteItem = new MenuItem { Header = LocalizationService.T("Paste"), Icon = MenuIcon(UiIcons.Paste) };
        var selectAllItem = new MenuItem { Header = LocalizationService.T("SelectAll"), Icon = MenuIcon(UiIcons.SelectAll) };
        var zOrderItem = BuildZOrderMenuItem();
        var opacityItem = BuildOpacityMenuItem();
        var readOnlyItem = BuildReadOnlyMenuItem();
        var externalItem = BuildExternalContentMenuItem();
        var reminderItem = BuildReminderMenuItem();
        var resetPositionSeparationItem = BuildResetPositionSeparationMenuItem();
        var hideItem = new MenuItem { Header = LocalizationService.T("HideNote"), Icon = MenuIcon(UiIcons.Hide) };
        var deleteItem = new MenuItem { Header = LocalizationService.T("Delete"), Icon = MenuIcon(UiIcons.Delete) };
        var editSeparator = new Separator();

        cutItem.Click += (_, _) => TitleEditBox.Cut();
        copyItem.Click += (_, _) =>
        {
            if (_isEditMode && TitleEditBox.Visibility == Visibility.Visible &&
                TitleEditBox.SelectionLength > 0)
                TitleEditBox.Copy();
            else if (!string.IsNullOrEmpty(ViewModel.DisplayTitle))
                TrySetClipboardText(ViewModel.DisplayTitle);
        };
        pasteItem.Click += (_, _) => TitleEditBox.Paste();
        selectAllItem.Click += (_, _) => TitleEditBox.SelectAll();
        hideItem.Click += (_, _) => _host?.HideNote(ViewModel.Model.Id);
        deleteItem.Click += Close_Click;

        var quickRow = BuildQuickActionsRow(out var quickIconButton);

        var cm = new ContextMenu { Tag = quickRow, Template = (ControlTemplate)FindResource("NoteContextMenuTemplate"), Background = PopupBackgroundBrush(), Foreground = PopupForegroundBrush(), BorderBrush = PopupBorderBrush() };
        ConfigureContextMenuTheme(cm);
        cm.Items.Add(editItem);
        cm.Items.Add(editSeparator);
        cm.Items.Add(cutItem);
        cm.Items.Add(copyItem);
        cm.Items.Add(pasteItem);
        cm.Items.Add(selectAllItem);
        cm.Items.Add(new Separator());
        cm.Items.Add(zOrderItem);
        cm.Items.Add(opacityItem);
        var titleHideTitleBarItem = BuildHideTitleBarMenuItem();
        cm.Items.Add(titleHideTitleBarItem);
        cm.Items.Add(resetPositionSeparationItem);
        cm.Items.Add(new Separator());
        cm.Items.Add(reminderItem);
        cm.Items.Add(externalItem);
        cm.Items.Add(readOnlyItem);
        cm.Items.Add(BuildHistoryMenuItem(cm));
        cm.Items.Add(new Separator());
        cm.Items.Add(BuildDuplicateNoteMenuItem());
        cm.Items.Add(hideItem);
        cm.Items.Add(deleteItem);
        AddAppItems(cm, onlyWhenTitleBarHidden: false);
        cm.Opened += (_, _) =>
        {
            bool editing = cm.PlacementTarget == TitleEditBox && _isEditMode;
            titleHideTitleBarItem.IsChecked = ViewModel.IsTitleBarHidden;
            var canEdit = !IsContentReadOnly();
            editItem.Visibility = editing || !canEdit ? Visibility.Collapsed : Visibility.Visible;
            editSeparator.Visibility = editItem.Visibility;
            cutItem.Visibility = editing && canEdit ? Visibility.Visible : Visibility.Collapsed;
            pasteItem.Visibility = editing && canEdit ? Visibility.Visible : Visibility.Collapsed;
            selectAllItem.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
            quickIconButton.IsEnabled = !ViewModel.Model.IsExternalContent;
            // 編集中は選んだ部分を写すふつうのコピー。それ以外は何も選ばずに
            // タイトル全体を写すので、そうと分かる名前にする。
            copyItem.Header = LocalizationService.T(editing ? "Copy" : "CopyTitle");
            copyItem.IsEnabled = editing
                ? TitleEditBox.SelectionLength > 0
                : !string.IsNullOrEmpty(ViewModel.DisplayTitle);
            cutItem.IsEnabled = canEdit && TitleEditBox.SelectionLength > 0;
            pasteItem.IsEnabled = canEdit && TryGetClipboardText(out _);
            resetPositionSeparationItem.IsEnabled = ViewModel.IsPositionSeparated;
            readOnlyItem.IsChecked = ViewModel.IsReadOnly;
            readOnlyItem.IsEnabled = !ViewModel.Model.IsExternalContent;
            externalItem.Visibility = ViewModel.Model.IsExternalContent ? Visibility.Visible : Visibility.Collapsed;
            if (externalItem.Tag is MenuItem externalTailModeItem)
                externalTailModeItem.IsChecked = ViewModel.Model.ExternalTailMode;
            UpdateDeleteItem(deleteItem);
            UpdateOpacityMenuChecks(opacityItem);
        };
        KeepSeparatorsTidy(cm);
        cm.Closed += (_, _) =>
        {
            _suppressViewMode = false;
            ShowEditToolbar();
            if (_isEditMode && TitleEditBox.Visibility == Visibility.Visible)
                Dispatcher.BeginInvoke(() => TitleEditBox.Focus());
        };
        return cm;
    }

    // タイトルバーを隠していると、これらはタイトル右クリックから届かなくなる。
    // 本文の右クリックからも同じ項目を出せるよう、組み立てをここへ切り出す。

    /// <summary>
    /// 付箋1枚ではなくアプリ全体の画面（付箋一覧・設定）を開く項目。トレイまで行かずに済むよう
    /// メニューの一番下に置く。長い本文のメニューには、タイトルを右クリックできない付箋でだけ出す。
    /// <see cref="KeepSeparatorsTidy"/> より前に呼ぶこと。
    /// </summary>
    private void AddAppItems(ContextMenu menu, bool onlyWhenTitleBarHidden)
    {
        var noteListItem = new MenuItem { Header = LocalizationService.T("TrayNoteManager"), Icon = MenuIcon(UiIcons.List) };
        var settingsItem = new MenuItem { Header = LocalizationService.T("NoteMenuSettings"), Icon = MenuIcon(UiIcons.Settings) };
        // 編集中はメニューが閉じるときに入力欄へフォーカスを戻すので、それが済んでから開く。
        noteListItem.Click += (_, _) => OpenPickerAfterContextMenuClosed(() => _host?.ShowNoteManager());
        settingsItem.Click += (_, _) => OpenPickerAfterContextMenuClosed(() => _host?.ShowSettingsWindow());
        menu.Items.Add(new Separator());
        menu.Items.Add(noteListItem);
        menu.Items.Add(settingsItem);
        if (!onlyWhenTitleBarHidden) return;
        menu.Opened += (_, _) => noteListItem.Visibility = settingsItem.Visibility =
            ViewModel.IsTitleBarHidden ? Visibility.Visible : Visibility.Collapsed;
    }

    private MenuItem BuildDuplicateNoteMenuItem()
    {
        var item = new MenuItem { Header = LocalizationService.T("DuplicateNote"), Icon = MenuIcon(UiIcons.Duplicate) };
        item.Click += (_, _) => _host?.DuplicateNote(this);
        return item;
    }

    private MenuItem BuildEditTitleMenuItem()
    {
        var item = new MenuItem { Header = LocalizationService.T("EditTitle"), Icon = MenuIcon(UiIcons.Rename) };
        // 畳んだままタイトル編集に入ると、1行ぶんの高さにタイトルバーを
        // 出すことになって収まらない。先に開いてから編集へ移る。
        item.Click += (_, _) =>
        {
            if (ViewModel.IsFolded)
                ToggleFold(EnterTitleEditMode);
            else
                EnterTitleEditMode();
        };
        return item;
    }

    private MenuItem BuildZOrderMenuItem()
    {
        var item = new MenuItem { Header = LocalizationService.T("ZOrder"), Icon = MenuIcon(UiIcons.Layers) };
        var bringToFrontItem = new MenuItem { Header = LocalizationService.T("BringToFront"), Icon = MenuIcon(UiIcons.ArrowUp) };
        var sendToBackItem = new MenuItem { Header = LocalizationService.T("SendToBack"), Icon = MenuIcon(UiIcons.ArrowDown) };
        bringToFrontItem.Click += (_, _) => _host?.MoveNoteLayers(new HashSet<string> { ViewModel.Model.Id }, LayerMove.Top);
        sendToBackItem.Click += (_, _) => _host?.MoveNoteLayers(new HashSet<string> { ViewModel.Model.Id }, LayerMove.Bottom);
        item.Items.Add(bringToFrontItem);
        item.Items.Add(sendToBackItem);
        return item;
    }

    /// <summary>開いたときに <c>IsEnabled</c> を呼び出し側で更新すること。</summary>
    private MenuItem BuildResetPositionSeparationMenuItem()
    {
        var item = new MenuItem
        {
            Header = LocalizationService.T("ResetPositionSeparation"), Icon = MenuIcon(UiIcons.Link),
            ToolTip = LocalizationService.T("ResetPositionSeparationTooltip"),
        };
        item.Click += (_, _) => ResetPositionSeparation();
        return item;
    }

    private MenuItem BuildHideTitleBarMenuItem()
    {
        var item = new MenuItem
        {
            Header = LocalizationService.T("HideTitleBar"), Icon = MenuIcon(UiIcons.TitleBar),
            IsCheckable = true,
            IsChecked = ViewModel.IsTitleBarHidden,
        };
        item.Click += (_, _) => ToggleTitleBarHidden();
        return item;
    }

    // タイトルバーの有無で折りたたみの高さが変わるので、畳んだままの付箋は
    // その場で新しい高さに合わせ直す。展開中なら次に畳んだときに効く。
    private void ToggleTitleBarHidden()
    {
        CompleteFoldAnimation();
        ViewModel.IsTitleBarHidden = !ViewModel.IsTitleBarHidden;
        ApplyTitleBarVisibility();
        TitleBar.GetBindingExpression(HeightProperty)?.UpdateTarget();
        ContentBox.GetBindingExpression(System.Windows.Controls.Control.FontSizeProperty)?.UpdateTarget();
        if (ViewModel.IsFolded)
        {
            // 畳んだ1行表示の文字サイズがタイトル/本文どちらの基準になるかが
            // 切り替わるので、見出しの先頭行も含めて読み込み直す。
            ApplyFoldedContentPresentation();
            // TitleBarVisibility changes the folded height. Reapply the resize
            // constraints as well, otherwise the old one-line height remains as
            // MinHeight/MaxHeight and leaves the previous content area exposed.
            SetResizeEnabled(false);
            Height = FoldedHeight;
            UpdateLayout();
            LoadContent(ViewModel.Content);
            ContentBox.ScrollToHome();
        }
        UpdateTitleBarButtonsVisibility();
        UpdateTitleBarOverlayVisibility();
        RequestSave();
    }

    private MenuItem BuildReadOnlyMenuItem()
    {
        var item = new MenuItem
        {
            Header = LocalizationService.T("EditLock"), Icon = MenuIcon(UiIcons.Lock),
            IsCheckable = true,
            IsChecked = ViewModel.IsReadOnly,
        };
        item.Click += (_, _) => ToggleReadOnly();
        return item;
    }

    private void ToggleReadOnly()
    {
        if (ViewModel.Model.IsExternalContent)
            return;

        if (_isEditMode)
            EnterViewMode();

        ViewModel.IsReadOnly = !ViewModel.IsReadOnly;
        RequestSave();
    }

    private MenuItem BuildExternalContentMenuItem()
    {
        var item = new MenuItem { Header = LocalizationService.T("ExternalFile"), Icon = MenuIcon(UiIcons.OpenFile) };
        item.Items.Add(new MenuItem
        {
            Header = LocalizationService.T("OpenExternalFile"), Icon = MenuIcon(UiIcons.OpenFile),
            Command = new RelayCommand(_ => OpenExternalFile()),
        });
        item.Items.Add(new MenuItem
        {
            Header = LocalizationService.T("OpenExternalFolder"), Icon = MenuIcon(UiIcons.Folder),
            Command = new RelayCommand(_ => OpenExternalFolder()),
        });
        item.Items.Add(new Separator());
        // IsChecked は各コンテキストメニューの Opened ハンドラで、開くたびに
        // 現在のモデルの状態へ合わせ直す（Tag 経由で見つける）。
        var tailModeItem = new MenuItem
        {
            Header = LocalizationService.T("ExternalTailMode"),
            ToolTip = LocalizationService.T("ExternalTailModeTooltip"),
            IsCheckable = true,
        };
        tailModeItem.Click += (_, _) => ToggleExternalTailMode();
        item.Tag = tailModeItem;
        item.Items.Add(tailModeItem);
        item.Items.Add(new Separator());
        item.Items.Add(new MenuItem
        {
            Header = LocalizationService.T("ConvertExternalToNormal"),
            ToolTip = LocalizationService.T("ConvertExternalToNormalTooltip"),
            Command = new RelayCommand(_ => ConvertExternalToNormalNote()),
        });
        return item;
    }

    private MenuItem BuildReminderMenuItem()
    {
        var item = new MenuItem { Header = LocalizationService.T("ReminderMenu"), Icon = MenuIcon(UiIcons.Ringer) };
        item.Click += (_, _) => ShowReminderDialog();
        return item;
    }

    public void ShowReminderDialog()
    {
        var result = ReminderDialog.ShowFor(this, ViewModel.Model.Reminder);
        if (!result.Accepted)
            return;

        var nextAt = result.ClearRequested ? null : result.NextAt;
        _host?.SetReminder(ViewModel.Model.Id, nextAt, result.Settings);
        ShowSizeOverlay(nextAt == null
            ? LocalizationService.T("ReminderCleared")
            : string.Format(LocalizationService.T("ReminderSetMessage"), nextAt.Value.ToString("yyyy/MM/dd HH:mm")));
    }

    private MenuItem BuildOpacityMenuItem()
    {
        var opacityItem = new MenuItem
        {
            Header = LocalizationService.T("Opacity"), Icon = MenuIcon(UiIcons.Opacity),
            ToolTip = LocalizationService.T("OpacityTooltip"),
        };
        for (var percent = 10; percent <= 100; percent += 10)
        {
            var percentItem = new MenuItem
            {
                Header = $"{percent}%",
                IsCheckable = true,
                IsChecked = ViewModel.OpacityPercent == percent,
            };
            var selectedPercent = percent;
            percentItem.Click += (_, _) => SetNoteOpacity(selectedPercent);
            opacityItem.Items.Add(percentItem);
        }
        return opacityItem;
    }

    private void UpdateOpacityMenuChecks(MenuItem opacityItem)
    {
        foreach (var item in opacityItem.Items.OfType<MenuItem>())
        {
            if (item.Header is string header && header.EndsWith("%", StringComparison.Ordinal) &&
                int.TryParse(header[..^1], out var percent))
            {
                item.IsChecked = ViewModel.OpacityPercent == percent;
            }
        }
    }

    private void SetNoteOpacity(int percent)
    {
        ViewModel.OpacityPercent = percent;
        RequestSave();
    }

    private void ResetPositionSeparation()
    {
        // Removing the separation indicator changes the automatic title measurement.
        // This command only aligns positions; retain the existing closed-view width
        // through subsequent fold/unfold cycles as well.
        var foldedWidth = ViewModel.IsFolded ? Width : ViewModel.Model.FoldedWidth;
        if (foldedWidth is > 0 and var width && double.IsFinite(width))
            ViewModel.Model.ManualFoldedWidth ??= width;
        var titleBarLeft = ViewModel.IsFolded ? Left : ViewModel.Model.FoldedX ?? Left;
        var titleBarTop = ViewModel.IsFolded ? Top : ViewModel.Model.FoldedY ?? Top;
        SuppressWindowBoundsSave(() =>
        {
            Left = titleBarLeft;
            Top = titleBarTop;
            KeepInsideWorkArea(Width, Height);
        });
        // 自分で揃え直したのだから、今の構成での位置として覚えてよい。
        AdoptCurrentLayoutAsHome();
        if (TryStampPositionContext())
        {
            ViewModel.Model.X = Left;
            ViewModel.Model.Y = Top;
            ViewModel.Model.FoldedX = Left;
            ViewModel.Model.FoldedY = Top;
        }
        ViewModel.IsPositionSeparated = false;
        RequestSave();
    }

    /// <summary>入力先を移さずに表示する。まとめて出し直すときに使う。</summary>
    public void ShowWithoutActivation()
    {
        var previous = ShowActivated;
        ShowActivated = false;
        try { Show(); }
        finally { ShowActivated = previous; }

        // 「デスクトップの表示」などで最小化されていると Show() では戻らない。
        // WindowState を変えると活性化するので、活性化しない復元を直接頼む。
        if (WindowState == WindowState.Minimized)
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero) ShowWindow(handle, SwShowNoActivate);
        }
    }

    private const int SwShowNoActivate = 4;

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    /// <summary>画面に見えている状態か。最小化（デスクトップの表示）された窓は含めない。</summary>
    public bool IsShownOnScreen => IsVisible && WindowState != WindowState.Minimized;

    public void ChangeZOrder(bool bringToFront) => MoveInZOrder(bringToFront ? HwndTop : HwndBottom);

    /// <summary>
    /// <paramref name="above"/> のすぐ後ろへ置く。一番上へ置き直すのと違い、
    /// アプリが前面にあっても他のアプリの窓より前へは出ない。
    /// 常に最前面かどうかが違う付箋の後ろへ置くと最前面の扱いが移るので、同じ帯の付箋だけに使う。
    /// すでに <paramref name="above"/> より奥にあるなら動かさない。すぐ後ろへ付け直すと、
    /// 間にある他のアプリの窓を越えて持ち上がってしまう（ショートカットで作った付箋が
    /// 一番上に出たとき、他の付箋が全部その直後へ引き上げられていた）。
    /// </summary>
    public void PlaceBelow(StickyNoteWindow above)
    {
        var handle = new WindowInteropHelper(above).Handle;
        var own = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero && own != IntPtr.Zero && above.Topmost == Topmost &&
            !IsBelowInZOrder(own, handle))
            MoveInZOrder(handle);
    }

    private const uint GwHwndNext = 2;

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    /// <summary><paramref name="window"/> が <paramref name="upper"/> より奥にあるか。</summary>
    private static bool IsBelowInZOrder(IntPtr window, IntPtr upper)
    {
        for (var h = GetWindow(upper, GwHwndNext); h != IntPtr.Zero; h = GetWindow(h, GwHwndNext))
            if (h == window) return true;
        return false;
    }

    private void MoveInZOrder(IntPtr insertAfter)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        SetWindowPos(hwnd, insertAfter, 0, 0, 0, 0,
            SetWindowPosFlags.NoMove |
            SetWindowPosFlags.NoSize |
            SetWindowPosFlags.NoActivate);
    }

    private void TitleContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender == TitleEditBox)
            _suppressViewMode = true;
    }

    private void ContentBox_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (_suppressNextContentContextMenu)
        {
            _suppressNextContentContextMenu = false;
            e.Handled = true;
            return;
        }

        // メニューが実際に開く前にフラグを立てる。ここで立てないと、
        // メニューが開く際のフォーカス移動で LostKeyboardFocus が先に発火し
        // EnterViewMode() が走ってしまう（ドキュメント再構築・IsReadOnly=true）。
        _suppressViewMode = true;
        _isContentContextMenuOpen = true;

        // CursorLeft が負なら、マウスではなくキーボードから開かれている。
        UpdateImageMenuItems(fromKeyboard: e.CursorLeft < 0);
        UpdateFileChipMenuItems(fromKeyboard: e.CursorLeft < 0);

        UpdateLinkMenuItems(fromKeyboard: e.CursorLeft < 0);

        var sel = ContentBox.Selection.IsEmpty ? "" : ContentBox.Selection.Text.Trim();
        var hasClipboardLink = TryGetClipboardText(out var clipboardText) &&
            LinkDetector.IsExactLink(clipboardText);
        _convertLinkItem.IsEnabled = _isEditMode && LinkDetector.IsExactLink(sel);
        if (IsContentReadOnly())
            _convertLinkItem.IsEnabled = false;
        _copyExcelTableItem.IsEnabled = MarkdownTableClipboard.TryCopyableTableTextToTabularText(sel, out _);
        _pasteMarkdownLinkItem.IsEnabled = !IsContentReadOnly() && _isEditMode && hasClipboardLink;
        _pasteExcelTableItem.IsEnabled =
            !IsContentReadOnly() &&
            _isEditMode &&
            TryGetClipboardText(out clipboardText) &&
            MarkdownTableClipboard.TryTabularTextToMarkdownTable(clipboardText, useFirstRowAsHeader: true, out _);
        _fitWindowToImagesItem.IsEnabled = !_isEditMode && _markdownImageContexts.Count > 0;

        HideEditToolbar();
    }

    private void BodyEditBox_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        _suppressViewMode = true;
        _isContentContextMenuOpen = true;
        HideEditToolbar();
    }

    private MenuItem BuildPasteExcelTableMenuItem()
    {
        var pasteItem = new MenuItem { Header = LocalizationService.T("PasteExcelTable"), Icon = MenuIcon(UiIcons.Table), IsEnabled = false };
        var withHeaderItem = new MenuItem { Header = LocalizationService.T("PasteExcelTableWithHeader") };
        var withoutHeaderItem = new MenuItem { Header = LocalizationService.T("PasteExcelTableWithoutHeader") };
        withHeaderItem.Click += PasteExcelTable_Click;
        withoutHeaderItem.Click += PasteExcelTableWithoutHeader_Click;
        pasteItem.Items.Add(withHeaderItem);
        pasteItem.Items.Add(withoutHeaderItem);
        return pasteItem;
    }

    /// <summary>
    /// 右クリックがどのリンクに当たったかを覚える。閲覧中の本文は読み取り専用で、
    /// 右クリックしてもキャレットが動かないので、キャレット位置では探せない。
    /// 画像や札と同じく、押された要素か押された位置から拾っておく。
    /// </summary>
    private void CaptureContextMenuLink(object? originalSource, System.Windows.Point? point)
        => _contextMenuLinkTarget = FindHyperlinkTarget(originalSource as TextElement)
            ?? (point is { } pt ? GetHyperlinkAt(pt) : null);

    /// <summary>リンクの上で開いたときだけ、リンク用の項目を先頭に出す。</summary>
    private void UpdateLinkMenuItems(bool fromKeyboard)
    {
        // キーボードから開いたときはマウスの位置ではなくキャレットの位置のリンクを見る。
        if (fromKeyboard)
            _contextMenuLinkTarget = FindHyperlinkTarget(ContentBox.CaretPosition.Parent as TextElement);
        var visibility = _contextMenuLinkTarget == null ? Visibility.Collapsed : Visibility.Visible;
        _openLinkItem.Visibility = visibility;
        _copyLinkItem.Visibility = visibility;
        _linkMenuSeparator.Visibility = visibility;
    }

    private static string? FindHyperlinkTarget(TextElement? element)
    {
        for (var el = element; el != null; el = el.Parent as TextElement)
        {
            if (el is Hyperlink { Tag: string target }) return target;
        }
        return null;
    }

    private void OpenLink_Click(object sender, RoutedEventArgs e)
    {
        if (_contextMenuLinkTarget is { } target) OpenTarget(target);
    }

    private void CopyLink_Click(object sender, RoutedEventArgs e)
    {
        if (_contextMenuLinkTarget is { } target) TrySetClipboardText(target);
    }

    private void PasteMarkdownLink_Click(object sender, RoutedEventArgs e)
    {
        if (IsContentReadOnly()) return;
        if (!_isEditMode) return;
        if (!TryGetClipboardText(out var target)) return;

        target = target.Trim();
        if (!LinkDetector.IsExactLink(target)) return;

        var label = ShowMarkdownLinkLabelDialog(GetDefaultMarkdownLinkLabel(target));
        if (label == null)
            return;
        if (label.Length == 0)
            label = target;

        InsertTextAtSelection(BuildMarkdownLink(label, target));
    }

    private void ConvertLink_Click(object sender, RoutedEventArgs e)
    {
        if (IsContentReadOnly()) return;
        if (!_isEditMode) return;
        if (ContentBox.Selection.IsEmpty) return;
        var sel = ContentBox.Selection.Text.Trim();
        if (!LinkDetector.IsExactLink(sel)) return;

        // 選択範囲を明示的な Markdown リンクに置換してドキュメント全体を再構築
        var plainText = GetPlainText();
        var before   = plainText[..GetOffsetOfPointer(ContentBox.Selection.Start)];
        var after    = plainText[GetOffsetOfPointer(ContentBox.Selection.End)..];
        var markdown = LinkDetector.IsImageTarget(sel)
            ? BuildMarkdownImage(sel)
            : BuildMarkdownLink(sel, sel);
        var newText  = before + markdown + after;
        var caretOff = before.Length + markdown.Length;

        if (!TrySetNoteContent(newText))
            return;

        LoadPlainContent(newText);
        RestoreCaretAt(caretOff);
    }

    private string? ShowMarkdownLinkLabelDialog(string defaultLabel)
    {
        var input = new System.Windows.Controls.TextBox
        {
            Text = defaultLabel,
            MinWidth = 320,
            Margin = new Thickness(0, 6, 0, 12),
        };
        input.SelectAll();

        var okButton = new System.Windows.Controls.Button
        {
            Content = "OK",
            IsDefault = true,
            MinWidth = 72,
            Margin = new Thickness(0, 0, 8, 0),
        };
        var cancelButton = new System.Windows.Controls.Button
        {
            Content = LocalizationService.T("Cancel"),
            IsCancel = true,
            MinWidth = 72,
        };
        var buttons = new StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
        };
        buttons.Children.Add(okButton);
        buttons.Children.Add(cancelButton);

        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = LocalizationService.T("MarkdownLinkLabelPrompt") });
        panel.Children.Add(input);
        panel.Children.Add(buttons);

        var dialog = new Window
        {
            Title = LocalizationService.T("MarkdownLinkLabelTitle"),
            Content = panel,
            Owner = this,
            ShowInTaskbar = false,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Topmost = Topmost,
        };
        okButton.Click += (_, _) => dialog.DialogResult = true;
        dialog.Loaded += (_, _) => input.Focus();

        return dialog.ShowDialog() == true
            ? input.Text.Trim()
            : null;
    }

    private static string GetDefaultMarkdownLinkLabel(string target)
    {
        if (Uri.TryCreate(target, UriKind.Absolute, out var uri) &&
            !string.IsNullOrWhiteSpace(uri.Host))
        {
            return uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
                ? uri.Host[4..]
                : uri.Host;
        }

        var trimmed = target.TrimEnd('\\', '/');
        var fileName = Path.GetFileName(trimmed);
        return string.IsNullOrWhiteSpace(fileName) ? target : fileName;
    }

    private static string BuildMarkdownLink(string label, string target)
        => MarkdownLinkFormatter.Build(label, target);

    private static string BuildMarkdownImage(string target)
        => $"![image]({target})";

}
