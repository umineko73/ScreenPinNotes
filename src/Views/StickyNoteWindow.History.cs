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

using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using ScreenPinNotes.Services;

namespace ScreenPinNotes.Views;

/// <summary>編集する前の本文を残し、右クリックメニューから戻す。</summary>
public partial class StickyNoteWindow
{
    private const int HistoryMenuTextLength = 24;

    /// <summary>この編集で、始める前の本文をもう残したか。</summary>
    private bool _historyKeptForEdit;
    /// <summary>この編集で残したファイル。元の本文に戻して終えたら消す。</summary>
    private string? _editHistoryPath;
    private string _contentBeforeEdit = "";

    private NoteHistory History => new(_storage.GetNoteDirectoryPath(ViewModel.Model.Id));

    /// <summary>
    /// 本文が変わる直前に呼ぶ。編集1回につき最初の1度だけ残す。
    /// チェックボックスや画像の大きさのように、編集に入らずに変わる分は残さない。
    /// </summary>
    private void KeepHistoryBeforeChange(string nextContent)
    {
        if (!_isEditMode || _historyKeptForEdit || nextContent == NormalizeLineEndings(ViewModel.Content)) return;
        _historyKeptForEdit = true;
        _contentBeforeEdit = NormalizeLineEndings(ViewModel.Content);
        _editHistoryPath = KeepHistory(_contentBeforeEdit);
    }

    /// <summary>
    /// 編集の終わりと、編集したまま閉じるときに呼ぶ。何も変わらずに終わったら残した分を取り消し、変わっていれば古いものを消す。
    /// 途中では消さないので、取り消した編集のために古い内容を失うことがない。
    /// </summary>
    private void FinishEditHistory()
    {
        var path = _editHistoryPath;
        _editHistoryPath = null;
        _historyKeptForEdit = false;
        if (path == null) return;
        try
        {
            if (NormalizeLineEndings(ViewModel.Content) == _contentBeforeEdit) File.Delete(path);
            else if (Settings.NoteHistoryCount > 0) History.Prune(Settings.NoteHistoryCount);
        }
        catch (Exception ex) { ErrorReporter.ReportNonFatal("Tidy note history", ex); }
    }

    /// <summary>残せなくても編集は止めない。</summary>
    private string? KeepHistory(string content)
    {
        if (Settings.NoteHistoryCount == 0 || ViewModel.Model.IsExternalContent) return null;
        try { return History.Keep(content, DateTime.Now); }
        catch (Exception ex)
        {
            ErrorReporter.ReportNonFatal("Keep note history", ex);
            return null;
        }
    }

    private MenuItem BuildHistoryMenuItem(ContextMenu menu)
    {
        var item = new MenuItem
        {
            Header = LocalizationService.T("RestoreHistory"),
            Icon = MenuIcon(UiIcons.History),
            ToolTip = LocalizationService.T("RestoreHistoryTooltip"),
            IsEnabled = false,
        };
        menu.Opened += (_, _) =>
        {
            item.Items.Clear();
            if (!IsContentReadOnly())
            {
                try
                {
                    foreach (var entry in History.Entries())
                    {
                        // 1つ読めなくても（ほかのアプリがつかんでいるなど）、残りは選べるようにする。
                        try { item.Items.Add(BuildHistoryEntryItem(entry)); }
                        catch (Exception ex) { ErrorReporter.ReportNonFatal("Preview note history", ex); }
                    }
                }
                catch (Exception ex) { ErrorReporter.ReportNonFatal("List note history", ex); }
            }
            item.IsEnabled = item.Items.Count > 0;
        };
        return item;
    }

    private MenuItem BuildHistoryEntryItem(NoteHistoryEntry entry)
    {
        var preview = NoteHistory.ReadPreview(entry);
        var firstLine = new StringInfo(preview.Split('\n')[0].Trim());
        var text = firstLine.LengthInTextElements > HistoryMenuTextLength
            ? firstLine.SubstringByTextElements(0, HistoryMenuTextLength) + "…"
            : firstLine.String;
        var item = new MenuItem
        {
            // 文字列のままだと「_」がアクセスキーの印として消える。
            Header = new TextBlock { Text = $"{entry.KeptAt:yyyy/MM/dd HH:mm}  {text}" },
            ToolTip = preview,
        };
        item.Click += (_, _) => RestoreHistory(entry);
        return item;
    }

    /// <summary>以前の本文に戻す。今の本文も残すので、戻し間違えても同じメニューか Ctrl+Z で戻れる。</summary>
    private void RestoreHistory(NoteHistoryEntry entry)
    {
        if (IsContentReadOnly()) return;
        string content;
        try { content = NormalizeLineEndings(NoteHistory.Read(entry)); }
        catch (Exception ex)
        {
            ErrorReporter.ReportNonFatal("Read note history", ex);
            ConfirmationDialog.Inform(this, LocalizationService.T("RestoreHistoryFailed"),
                LocalizationService.T("RestoreHistory"), DialogKind.Warning);
            return;
        }
        // 編集中なら、そこまでの分を確定してから入れ替える。
        _suppressViewMode = false;
        EnterViewMode();
        var current = NormalizeLineEndings(ViewModel.Content);
        if (_isEditMode || content == current) return;
        if (!CanAcceptNoteContent(content))
        {
            TrySetNoteContent(content); // 上限を超えたことだけを知らせる
            return;
        }
        var kept = KeepHistory(current);
        if (!TrySetNoteContent(content)) return;
        FlushPendingSave();
        _contentUndoStack.Push(new ContentUndoEntry(current, content));
        LoadContent(ViewModel.Content);
        ApplyFoldedContentPresentation();
        if (kept == null) return;
        try { History.Prune(Settings.NoteHistoryCount); }
        catch (Exception ex) { ErrorReporter.ReportNonFatal("Tidy note history", ex); }
    }
}
