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
    private const int MarkdownImageMinPercent = 20;
    private const int MarkdownImageMaxPercent = 200;
    private const double MarkdownImageMinDisplayWidth = 80;
    private bool _expandedContentValid;
    private string? _expandedContentText;
    private double _expandedScrollX;
    private double _expandedScrollY;
    private readonly Dictionary<string, DateTime> _renderedImageFiles = new(StringComparer.OrdinalIgnoreCase);
    private ExternalContentSession? _externalContentSession;

    private void EnsureExpandedContent()
    {
        // Cached pixels still need to reflect images edited outside the app.
        var imagesChanged = _renderedImageFiles.Any(pair => File.GetLastWriteTimeUtc(pair.Key) != pair.Value);
        if (!_expandedContentValid || _expandedContentText != ViewModel.Content || imagesChanged)
            LoadContent(ViewModel.Content);
        // The retained document may have acquired both Auto bars while folded.
        // Measure against the restored viewport before deciding which bars it needs.
        var vertical = ContentBox.VerticalScrollBarVisibility;
        var horizontal = ContentBox.HorizontalScrollBarVisibility;
        try
        {
            ContentBox.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            ContentBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
            ContentBox.UpdateLayout();
        }
        finally
        {
            ContentBox.VerticalScrollBarVisibility = vertical;
            ContentBox.HorizontalScrollBarVisibility = horizontal;
        }
        ContentBox.UpdateLayout();
        ContentBox.ScrollToHorizontalOffset(_expandedScrollX);
        ContentBox.ScrollToVerticalOffset(_expandedScrollY);
    }

    // ─── FlowDocument ↔ プレーンテキスト / Markdown ──────────────

    /// <summary>
    /// 表示に使う本文。テキストファイルは最後の行も改行で終わるのが普通なので、外部ファイルでは
    /// 末尾の改行1つを行の区切りとして数えない（数えると最後に空行が出る）。
    /// </summary>
    private static string GetDisplayContent(StickyNote note, string text)
    {
        if (!note.IsExternalContent)
            return text;
        if (text.EndsWith("\r\n", StringComparison.Ordinal))
            return text[..^2];
        return text.EndsWith('\n') || text.EndsWith('\r') ? text[..^1] : text;
    }

    private void LoadContent(string text)
    {
        text = GetDisplayContent(ViewModel.Model, text);
        InvalidateTaskbarPreview();
        _expandedContentValid = false;
        if (ViewModel.IsFolded)
        {
            UpdateFoldedPreview(text);
            return;
        }
        // Rendering replaces many blocks. Batch them into one layout/change notification
        // and do not retain generated documents in the editor's undo history.
        var undoEnabled = ContentBox.IsUndoEnabled;
        _renderedImageFiles.Clear();
        _referencedFilesInRender.Clear();
        ContentBox.IsUndoEnabled = false;
        ContentBox.BeginChange();
        try
        {
            // tail 表示はログの生データをそのまま追うためのものなので、
            // Markdown 記法（# や - など）として解釈せずプレーンテキストで見せる。
            // レベル名だけは色を変えて、流れる行の中でも拾えるようにする。
            if (ViewModel.Model.ExternalTailMode)
            {
                _markdownImageContexts.Clear();
                LoadPlainContent(text, highlightLogLevels: true);
            }
            else
            {
                LoadMarkdownContent(text);
                UpdateImagePathPreview();
            }
        }
        catch (Exception ex)
        {
            ErrorReporter.ReportNonFatal("Render Markdown; showing source text", ex);
            _markdownImageContexts.Clear();
            LoadPlainContent(text);
        }
        finally
        {
            ContentBox.EndChange();
            ContentBox.IsUndoEnabled = undoEnabled;
        }
        _expandedContentText = text;
        _expandedContentValid = true;
        PruneReferencedFileWatches();
    }

    public void ReloadExternalContent()
    {
        _ = ReloadExternalContentAsync();
    }

    public async Task ReloadExternalContentAsync()
    {
        try
        {
            if (_uiDispatcher.HasShutdownStarted || _uiDispatcher.HasShutdownFinished) return;
            var refresh = await _uiDispatcher.InvokeAsync(() =>
            {
                if (_isClosed || !ViewModel.Model.IsExternalContent) return Task.CompletedTask;
                var session = EnsureExternalContentSession();
                session.Request();
                return session.Completion;
            });
            await refresh.ConfigureAwait(false);
        }
        catch (InvalidOperationException) { }
        catch (TaskCanceledException) { }
    }

    private ExternalContentSession EnsureExternalContentSession()
    {
        if (_externalContentSession != null) return _externalContentSession;
        // Capture the source on the UI thread. A new mode/path owns a new session.
        var source = new StickyNote
        {
            ExternalContentPath = ViewModel.Model.ExternalContentPath,
            ExternalTailMode = ViewModel.Model.ExternalTailMode,
        };
        var settings = Settings.ExternalFile;
        return _externalContentSession = new ExternalContentSession(
            token => ExternalContentReader.ReadForDisplayAsync(source.ExternalContentPath!, source.ExternalTailMode,
                settings.TailLineCount, token),
            action => _uiDispatcher.InvokeAsync(action).Task,
            ApplyExternalContent,
            () => settings.MinRefreshIntervalMs,
            () => Math.Max(settings.PollIntervalMs, settings.MinRefreshIntervalMs),
            allowOvertakenResults: source.ExternalTailMode);
    }

    private void ApplyExternalContent(string content)
    {
        if (_isClosed || !ViewModel.Model.IsExternalContent) return;
        if (string.Equals(content, ViewModel.Content, StringComparison.Ordinal))
            return;

        // 今回届いた分にエラーが含まれていたら、知らせる枠も赤にする。
        // 画面に残っているエラーではなく「今来たか」で見るので、前回の
        // 表示との差分だけを調べる。
        var hasError = ViewModel.Model.ExternalTailMode &&
            LogLevelHighlighter.ContainsError(
                LogLevelHighlighter.GetAppendedText(ViewModel.Content, content));

        ViewModel.Content = content;
        if (!_isEditMode)
        {
            if (ViewModel.Model.ExternalTailMode)
            {
                // tail 表示は「常に最新行へスクロール」が目的なので、更新のたびに追う。
                LoadContent(ViewModel.Content);
                ContentBox.ScrollToEnd();
            }
            else
            {
                // 通常表示は読んでいた位置（スクロール・キャレット）をできるだけ保つ。
                // 文書を丸ごと作り直すと既定では先頭に戻ってしまうため、
                // 作り直す前に位置を控え、作り直した後に同じ位置へ戻す。
                var horizontalOffset = ContentBox.HorizontalOffset;
                var verticalOffset = ContentBox.VerticalOffset;
                var caretOffset = GetCaretSymbolOffset();
                LoadContent(ViewModel.Content);
                ContentBox.ScrollToHorizontalOffset(horizontalOffset);
                ContentBox.ScrollToVerticalOffset(verticalOffset);
                RestoreCaretSymbolOffset(caretOffset);
            }

            FlashForExternalUpdate(hasError);
        }
    }

    /// <summary>
    /// 文書内でのキャレット位置を「先頭からのシンボル数」として控える。
    /// <see cref="RestoreCaretSymbolOffset"/> と対にして、外部ファイルの
    /// 再読み込みで文書を作り直した後もおおよそ同じ位置へ戻すために使う。
    /// </summary>
    private int GetCaretSymbolOffset()
    {
        try
        {
            return ContentBox.Document.ContentStart.GetOffsetToPosition(ContentBox.CaretPosition);
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>
    /// 作り直した文書へキャレット位置を戻す。外部ファイルの変化のしかたに
    /// よっては同じオフセットに対応する内容が無くなっていることもあるため、
    /// あくまでベストエフォートで、失敗しても無視する。
    /// </summary>
    private void RestoreCaretSymbolOffset(int offset)
    {
        if (offset <= 0)
            return;

        try
        {
            var position = ContentBox.Document.ContentStart.GetPositionAtOffset(offset);
            if (position != null)
                ContentBox.CaretPosition = position;
        }
        catch
        {
        }
    }

    private void LoadPlainContent(string text, bool resetUndoHistory = false, bool highlightLogLevels = false)
    {
        text = NormalizeLineEndings(text);
        _suppressTextChange = true;
        var restoreUndo = resetUndoHistory && ContentBox.IsUndoEnabled;
        try
        {
            if (restoreUndo)
                ContentBox.IsUndoEnabled = false;

            ContentBox.Document.Blocks.Clear();
            ContentBox.Document.PageWidth = double.NaN;
            var lines = string.IsNullOrEmpty(text) ? [""] : text.Split('\n');
            var para = new Paragraph { Margin = new Thickness(0) };
            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                    para.Inlines.Add(new LineBreak());

                if (highlightLogLevels)
                    AddLogLine(para, lines[i]);
                else
                    para.Inlines.Add(new Run(lines[i]));
            }
            ContentBox.Document.Blocks.Add(para);
        }
        finally
        {
            if (restoreUndo)
                ContentBox.IsUndoEnabled = true;
            _suppressTextChange = false;
        }
    }

    /// <summary>
    /// ログ1行を、レベル名と数字だけ色を変えて流し込む。色を変える範囲は
    /// 前から順に並んでいるので、間を地の色のまま挟みながら繋いでいく。
    /// </summary>
    private void AddLogLine(Paragraph paragraph, string line)
    {
        var spans = LogLevelHighlighter.FindHighlights(line);
        if (spans.Count == 0)
        {
            paragraph.Inlines.AddRange(EmojiText.Split(line));
            return;
        }

        var position = 0;
        foreach (var span in spans)
        {
            if (span.Start > position)
                paragraph.Inlines.AddRange(EmojiText.Split(line[position..span.Start]));

            paragraph.Inlines.Add(new Run(line.Substring(span.Start, span.Length))
            {
                Foreground = HighlightBrush(span),
            });
            position = span.Start + span.Length;
        }

        if (position < line.Length)
            paragraph.Inlines.AddRange(EmojiText.Split(line[position..]));
    }

    // 付箋の地の明るさで読める側を選ぶ。付箋の色は自由に変えられるので、
    // どちらの地でも沈まない濃さにしてある。
    private static readonly WpfSolidBrush LogInfoLight = Frozen("#2E7D32");
    private static readonly WpfSolidBrush LogWarningLight = Frozen("#E65100");
    private static readonly WpfSolidBrush LogErrorLight = Frozen("#C62828");
    private static readonly WpfSolidBrush LogInfoDark = Frozen("#81C784");
    private static readonly WpfSolidBrush LogWarningDark = Frozen("#FFB74D");
    private static readonly WpfSolidBrush LogErrorDark = Frozen("#FF8A80");
    // 数字は重さを表さないので、レベルの緑・橙・赤とは系統の違う青にする。
    private static readonly WpfSolidBrush LogNumberLight = Frozen("#1565C0");
    private static readonly WpfSolidBrush LogNumberDark = Frozen("#64B5F6");

    private static WpfSolidBrush Frozen(string hex)
    {
        var brush = new WpfSolidBrush((WpfColor)WpfColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private WpfSolidBrush HighlightBrush(LogLevelHighlighter.HighlightSpan span)
    {
        var dark = ViewModel.UsesDarkNoteColors;
        if (span.Kind == LogLevelHighlighter.SpanKind.Number)
            return dark ? LogNumberDark : LogNumberLight;

        return span.Severity switch
        {
            LogLevelHighlighter.Severity.Error => dark ? LogErrorDark : LogErrorLight,
            LogLevelHighlighter.Severity.Warning => dark ? LogWarningDark : LogWarningLight,
            _ => dark ? LogInfoDark : LogInfoLight,
        };
    }

    private void LoadMarkdownContent(string text)
    {
        _obsidianAttachments = ViewModel.Model.IsExternalContent && !string.IsNullOrWhiteSpace(ViewModel.Model.ExternalContentPath)
            ? new ObsidianAttachments(ViewModel.Model.ExternalContentPath) : null;
        text = NormalizeLineEndings(text);
        _suppressTextChange = true;
        try
        {
            _markdownImageContexts.Clear();
            ContentBox.Document.Blocks.Clear();
            ApplyDocumentPagePadding();
            _requiredMarkdownPageWidth = 0;
            foreach (var block in MarkdownRenderer.Render(
                text,
                ViewModel.ContentFontSize,
                CreateHyperlink,
                CreateMarkdownImage,
                CreateTaskCheckbox,
                ViewModel.UsesDarkNoteColors,
                ignoreFirstLineHeadingSize: ViewModel.IsFolded && ViewModel.IsTitleBarHidden,
                joinLines: Settings.JoinMarkdownLines,
                language: Settings.Language,
                propertiesCollapsed: ViewModel.Model.ArePropertiesCollapsed,
                propertiesCollapsedChanged: collapsed =>
                {
                    ViewModel.Model.ArePropertiesCollapsed = collapsed;
                    RequestSave();
                }))
            {
                ContentBox.Document.Blocks.Add(block);
                if (block is Table table)
                    SizeMarkdownTableColumns(table);
                else if (block is Section { Tag: null } quote)
                {
                    // 引用の中の表も、本文の表と同じく列幅を合わせる。
                    foreach (var quotedTable in QuotedTables(quote))
                        SizeMarkdownTableColumns(quotedTable);
                }
                else if (block is Section { Tag: Table propertyTable })
                    {
                        var available = Math.Max(40, GetMarkdownImageAvailableWidth());
                        var labelWidth = Math.Min(150, available * 0.35);
                        propertyTable.Columns[0].Width = new GridLength(labelWidth);
                        propertyTable.Columns[1].Width = new GridLength(available - labelWidth);
                    }
            }
            ApplyMarkdownPageWidth();
        }
        finally { _suppressTextChange = false; }
    }

    private string _foldedPreviewSourceText = string.Empty;

    private void UpdateFoldedPreview(string text)
    {
        var preview = string.Concat(MarkdownRenderer.Render(
                GetFoldedPreviewSource(text), ViewModel.TitleFontSize,
                (label, target) => new Hyperlink(new Run(label)),
                image => new Run(image.Alt),
                referenceSource: text)
            .Select(block => new TextRange(block.ContentStart, block.ContentEnd).Text));
        _foldedPreviewSourceText = preview.TrimEnd('\r', '\n');
        EmojiText.SetText(FoldedPreviewText, _foldedPreviewSourceText);
        FitFoldedWidth();
        UpdateImagePathPreview();
    }

    private static IEnumerable<Table> QuotedTables(Section quote)
    {
        foreach (var block in quote.Blocks)
        {
            if (block is Table table)
                yield return table;
            else if (block is Section { Tag: null } nested)
                foreach (var inner in QuotedTables(nested))
                    yield return inner;
        }
    }

    private void SizeMarkdownTableColumns(Table table)
    {
        for (var column = 0; column < table.Columns.Count; column++)
        {
            var width = 0.0;
            foreach (var row in table.RowGroups.SelectMany(group => group.Rows))
            {
                var cell = row.Cells[column];
                var paragraph = (Paragraph)cell.Blocks.FirstBlock;
                var text = new TextRange(cell.ContentStart, cell.ContentEnd).Text.TrimEnd('\r', '\n');
                var measured = new FormattedText(text,
                    System.Globalization.CultureInfo.CurrentCulture, System.Windows.FlowDirection.LeftToRight,
                    new Typeface(new WpfFontFamily(ViewModel.FontFamily), paragraph.FontStyle, paragraph.FontWeight, paragraph.FontStretch),
                    ViewModel.ContentFontSize, ViewModel.TextForeground, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                EmojiText.ApplyFont(measured, text);
                width = Math.Max(width, measured.WidthIncludingTrailingWhitespace + cell.Padding.Left + cell.Padding.Right + 4);
            }
            table.Columns[column].Width = new GridLength(Math.Max(12, width));
        }
        _requiredMarkdownPageWidth = Math.Max(_requiredMarkdownPageWidth, table.Columns.Sum(column => column.Width.Value));
    }

    private static string GetFoldedPreviewSource(string text)
    {
        var lines = NormalizeLineEndings(text).Split('\n');
        // Match the expanded view's frontmatter recognition, including validation.
        // Malformed YAML remains ordinary Markdown rather than hiding source text.
        var start = MarkdownProperties.TryRender(lines, false, out _, out var afterProperties)
            ? afterProperties : 0;
        foreach (var line in lines.Skip(start))
        {
            if (!string.IsNullOrWhiteSpace(line))
                return line;
        }

        return string.Empty;
    }

    private void UpdateImagePathPreview()
    {
        if (_isEditMode || !ViewModel.IsFolded || _isFoldAnimationRunning || DataContext is not StickyNoteViewModel) return;
        var iconWidth = string.IsNullOrEmpty(ViewModel.Icon) ? 24 : ViewModel.TitleIconSize + 18;
        FoldedPreviewText.Margin = new Thickness(5, 0, iconWidth + 5, 0);
        var path = MarkdownRenderer.GetImageOnlyTarget(ViewModel.Content);
        if (path == null) return;
        double Measure(string value, double size) => new FormattedText(value,
            System.Globalization.CultureInfo.CurrentCulture, System.Windows.FlowDirection.LeftToRight,
            new Typeface(ViewModel.FontFamily), size, ViewModel.TextForeground,
            VisualTreeHelper.GetDpi(this).PixelsPerDip).WidthIncludingTrailingWhitespace;
        if (ViewModel.IsFolded && ViewModel.IsTitleBarHidden)
        {
            // Reserve room for the always-visible icon and its overlay padding.
            var contentWidth = FoldedPreviewHost.ActualWidth > 0
                ? FoldedPreviewHost.ActualWidth
                : Math.Max(0, Width - RootBorder.BorderThickness.Left - RootBorder.BorderThickness.Right);
            var width = contentWidth - FoldedPreviewHost.Padding.Left - FoldedPreviewHost.Padding.Right - iconWidth - 10;
            var display = PathDisplay.Fit(path, width, s => Measure(s, ViewModel.TitleFontSize));
            EmojiText.SetText(FoldedPreviewText, display);
        }
        if (string.IsNullOrWhiteSpace(ViewModel.Title))
            TitleText.SetCurrentValue(EmojiText.SourceProperty,
                ViewModel.IsFolded && !ViewModel.IsTitleBarHidden
                    ? PathDisplay.Fit(path, TitleText.ActualWidth, s => Measure(s, ViewModel.TitleFontSize))
                    : ViewModel.DisplayTitle);
    }

    private void ApplyMarkdownPageWidth()
    {
        var availableWidth = GetMarkdownImageAvailableWidth();
        ContentBox.Document.PageWidth = _requiredMarkdownPageWidth > availableWidth
            ? _requiredMarkdownPageWidth
            : double.NaN;
    }

    private string GetPlainText()
    {
        var sb    = new StringBuilder();
        bool first = true;
        foreach (Block block in ContentBox.Document.Blocks)
        {
            if (!first) sb.Append('\n');
            first = false;
            if (block is Paragraph para)
            {
                foreach (Inline inline in para.Inlines)
                {
                    sb.Append(inline switch
                    {
                        Run r                              => r.Text,
                        Hyperlink h when h.Tag is string t => t,
                        LineBreak                          => "\n",
                        _ => new TextRange(inline.ContentStart, inline.ContentEnd).Text,
                    });
                }
            }
        }
        return sb.ToString();
    }

    private WpfCheckBox CreateTaskCheckbox(int lineIndex, bool isChecked)
    {
        var checkbox = new WpfCheckBox
        {
            IsChecked = isChecked,
            Tag = lineIndex,
            Focusable = false,
            IsHitTestVisible = true,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 2, 0),
            Template = TaskCheckboxTemplate,
            // 枠は本文の色を薄めた線、済んだら付箋のアクセント色で塗って印を付箋の地の色で抜く。
            BorderBrush = TaskCheckboxOutline(),
            Background = ViewModel.HeaderBrush,
            Foreground = ViewModel.BackgroundBrush,
            Cursor = System.Windows.Input.Cursors.Hand,
        };
        checkbox.PreviewMouseLeftButtonDown += TaskCheckbox_PreviewMouseLeftButtonDown;
        return checkbox;
    }

    private System.Windows.Media.Brush TaskCheckboxOutline()
    {
        var brush = ViewModel.TextForeground.Clone();
        brush.Opacity = 0.5;
        brush.Freeze();
        return brush;
    }

    private static ControlTemplate? _taskCheckboxTemplate;

    /// <summary>
    /// 本文のチェックボックス。WPF 標準の白い四角は付箋の色から浮くので、角の丸い線の枠にし、
    /// チェックすると付箋のアクセント色で塗る。
    /// </summary>
    private static ControlTemplate TaskCheckboxTemplate => _taskCheckboxTemplate ??= (ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                         xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="CheckBox">
          <Grid Background="Transparent" Width="18" Height="18">
            <Border x:Name="Box" Width="14" Height="14" CornerRadius="3" BorderThickness="1.5"
                    BorderBrush="{TemplateBinding BorderBrush}" Background="Transparent">
              <Path x:Name="Check" Visibility="Collapsed" Data="M 2.5,6.5 L 5.2,9.2 L 10.2,3.6"
                    Stroke="{TemplateBinding Foreground}" StrokeThickness="1.8"
                    StrokeStartLineCap="Round" StrokeEndLineCap="Round" StrokeLineJoin="Round"/>
            </Border>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property="IsChecked" Value="True">
              <Setter TargetName="Box" Property="Background" Value="{Binding Background, RelativeSource={RelativeSource TemplatedParent}}"/>
              <Setter TargetName="Box" Property="BorderBrush" Value="{Binding Background, RelativeSource={RelativeSource TemplatedParent}}"/>
              <Setter TargetName="Check" Property="Visibility" Value="Visible"/>
            </Trigger>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Box" Property="Opacity" Value="0.75"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);

    private void TaskCheckbox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not WpfCheckBox { Tag: int lineIndex } checkbox)
            return;

        _isTaskCheckboxUpdatePending = true;
        var isChecked = checkbox.IsChecked != true;
        checkbox.IsChecked = isChecked;
        Dispatcher.BeginInvoke(() =>
        {
            try
            {
                ToggleMarkdownTask(lineIndex, isChecked);
            }
            finally
            {
                _isTaskCheckboxUpdatePending = false;
            }
        }, System.Windows.Threading.DispatcherPriority.Background);
        e.Handled = true;
    }

    private void ToggleMarkdownTask(int lineIndex, bool isChecked)
    {
        var lines = ViewModel.Content.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        if (lineIndex < 0 || lineIndex >= lines.Length)
            return;

        var line = lines[lineIndex];
        var uncheckedIndex = line.IndexOf("[ ]", StringComparison.Ordinal);
        var checkedIndex = line.IndexOf("[x]", StringComparison.OrdinalIgnoreCase);
        var markerIndex = uncheckedIndex >= 0 ? uncheckedIndex : checkedIndex;
        if (markerIndex < 0)
            return;

        lines[lineIndex] =
            line[..markerIndex] +
            (isChecked ? "[x]" : "[ ]") +
            line[(markerIndex + 3)..];

        if (!TrySetNoteContent(string.Join('\n', lines)))
            return;
        LoadContent(ViewModel.Content);
    }

    // 同じ画像を再描画のたびにデコードしないよう、パス＋更新日時でキャッシュする。
    // ファイルに保存されたアルファは、全画素が透明な場合もそのまま尊重する。
    private System.Windows.Media.Imaging.BitmapSource GetOrLoadNormalizedImage(string imagePath)
    {
        var writeTimeUtc = File.GetLastWriteTimeUtc(imagePath);
        if (_normalizedImageCache.TryGetValue(imagePath, out var cached) && cached.WriteTimeUtc == writeTimeUtc)
            return cached.Bitmap;

        var loaded = new WpfBitmapImage();
        loaded.BeginInit();
        loaded.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
        // WPF は同じ URI の画像を自前で覚えていて、ファイルが描き直されても
        // 古いピクセルを返す。draw.io で編集した図や、外で描き直した画像を
        // 貼り直せるよう、そちらのキャッシュは使わない。こちらは更新日時込みで
        // 覚えている（_normalizedImageCache）ので、読み直すのは変わったときだけ。
        loaded.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreImageCache;
        loaded.UriSource = new Uri(imagePath, UriKind.Absolute);
        loaded.EndInit();
        loaded.Freeze();
        _normalizedImageCache[imagePath] = (writeTimeUtc, loaded);
        return loaded;
    }

    /// <summary>
    /// 暗い付箋に貼った、背景の透けた draw.io の図には明るい台紙を敷く（<see cref="DiagramPlate"/>）。
    /// それ以外の画像はそのまま返す。図かどうかの判定と合成は、元画像と同じく更新日時込みで覚える。
    /// </summary>
    private System.Windows.Media.Imaging.BitmapSource GetOrCreateDiagramPlate(
        string imagePath, System.Windows.Media.Imaging.BitmapSource bitmap)
    {
        var writeTimeUtc = File.GetLastWriteTimeUtc(imagePath);
        if (_diagramPlateCache.TryGetValue(imagePath, out var cached) && cached.WriteTimeUtc == writeTimeUtc)
            return cached.Bitmap ?? bitmap;

        var plated = DrawioFiles.IsDiagram(imagePath) && DiagramPlate.HasTransparentEdge(bitmap)
            ? DiagramPlate.Compose(bitmap)
            : null;
        _diagramPlateCache[imagePath] = (writeTimeUtc, plated);
        return plated ?? bitmap;
    }

    private Inline CreateMarkdownImage(MarkdownRenderer.MarkdownImage markdownImage)
    {
        var fallback = CreateMarkdownImageFallback(markdownImage);
        // 画像として描けない相手は、付箋に置いたファイルとしてアイコンで見せる。
        if (!LinkDetector.IsRenderableImageTarget(markdownImage.Target))
            return CreateFileChip(markdownImage, fallback);

        System.Windows.Media.Imaging.BitmapSource bitmap;
        string imagePath;
        try
        {
            var resolvedImagePath = ResolveImagePath(markdownImage.Target);
            if (resolvedImagePath == null)
                return fallback;

            imagePath = Path.GetFullPath(resolvedImagePath);
            WatchReferencedFile(imagePath);
            _renderedImageFiles[imagePath] = File.GetLastWriteTimeUtc(imagePath);
            if (!File.Exists(imagePath))
                return fallback;
            bitmap = GetOrLoadNormalizedImage(imagePath);
            if (ViewModel.UsesDarkNoteColors)
                bitmap = GetOrCreateDiagramPlate(imagePath, bitmap);
        }
        catch (Exception ex)
        {
            ErrorReporter.ReportNonFatal("Load markdown image", ex);
            return fallback;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var originalWidth = Math.Max(1, bitmap.PixelWidth / dpi.DpiScaleX);
        var originalHeight = Math.Max(1, bitmap.PixelHeight / dpi.DpiScaleY);
        var hasExplicitWidth = markdownImage.Width.HasValue;
        var image = new WpfImage
        {
            Source = bitmap,
            Stretch = Stretch.Uniform,
            ToolTip = imagePath,
            // 前後の行と詰まって見えないよう上下を空ける。画像1枚だけの
            // 付箋には空ける相手がいないので、そのぶんも詰める。
            Margin = ViewModel.UsesTightImageLayout ? default : new Thickness(0, 3, 0, 3),
        };

        var widthOverride = GetMarkdownImageWidthOverride(markdownImage);
        var displayWidth = widthOverride ?? markdownImage.Width ?? originalWidth;
        var displayHeight = markdownImage.Height ?? originalHeight;
        if ((widthOverride.HasValue || markdownImage.Width.HasValue) && !markdownImage.Height.HasValue)
            displayHeight = originalHeight * displayWidth / originalWidth;
        else if (!markdownImage.Width.HasValue && markdownImage.Height.HasValue)
            displayWidth = originalWidth * markdownImage.Height.Value / originalHeight;

        if (!hasExplicitWidth && !widthOverride.HasValue)
        {
            var naturalWidth = markdownImage.Height.HasValue
                ? originalWidth * markdownImage.Height.Value / originalHeight
                : originalWidth;
            // 本文中の画像や「付箋を画像に合わせる」操作では元の寸法を上限にする。
            displayWidth = Math.Min(naturalWidth, GetMarkdownImageAvailableWidth(
                reserveScrollBar: NeedsScrollBarAllowance(naturalWidth, originalWidth, originalHeight)));
            displayHeight = originalHeight * displayWidth / originalWidth;
            if (ViewModel.UsesTightImageLayout && !markdownImage.Height.HasValue && !_isFittingWindowToImages)
            {
                // 画像1枚の付箋は、縦横比を保ってウィンドウに合わせて拡大・縮小する。
                var scale = Math.Min(
                    GetMarkdownImageAvailableWidth(reserveScrollBar: false) / originalWidth,
                    Math.Max(1, GetMarkdownImageAvailableHeight()) / originalHeight);
                displayWidth = originalWidth * scale;
                displayHeight = originalHeight * scale;
            }
            image.Width = displayWidth;
            image.Height = displayHeight;
        }

        if (markdownImage.Width.HasValue)
        {
            image.Width = markdownImage.Width.Value;
            _requiredMarkdownPageWidth = Math.Max(_requiredMarkdownPageWidth, markdownImage.Width.Value);
        }
        if (widthOverride.HasValue)
        {
            image.Width = widthOverride.Value;
            _requiredMarkdownPageWidth = Math.Max(_requiredMarkdownPageWidth, widthOverride.Value);
        }
        if (markdownImage.Height.HasValue)
            image.Height = markdownImage.Height.Value;

        if (markdownImage.LineIndex >= 0)
        {
            var context = new MarkdownImageContext(
                markdownImage.LineIndex,
                markdownImage.Start,
                markdownImage.Length,
                markdownImage.Alt,
                markdownImage.Target,
                originalWidth,
                originalHeight,
                displayWidth,
                displayHeight);
            _markdownImageContexts[image] = context;
            image.PreviewMouseWheel += (_, e) =>
            {
                try
                {
                    if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control)
                        return;

                    e.Handled = true;
                    QueueNextMarkdownImageResize(context, image, e.Delta);
                }
                catch (Exception ex)
                {
                    e.Handled = true;
                    ErrorReporter.ReportNonFatal("Image mouse wheel", ex);
                    ShowSizeOverlay("画像サイズ変更に失敗しました");
                }
            };
        }

        return new InlineUIContainer(image)
        {
            BaselineAlignment = BaselineAlignment.Center,
        };
    }

    private static Run CreateMarkdownImageFallback(MarkdownRenderer.MarkdownImage markdownImage)
        => new(string.IsNullOrWhiteSpace(markdownImage.Alt)
            ? $"![image]({markdownImage.Target})"
            : $"![{markdownImage.Alt}]({markdownImage.Target})");

    private const double ScrollbarAllowance = 18;

    private double GetMarkdownImageAvailableWidth(bool reserveScrollBar = true)
    {
        var boxWidth = ContentBox.ActualWidth > 0 ? ContentBox.ActualWidth : Width;
        var padding = ContentBox.Padding.Left + ContentBox.Padding.Right;
        var border = ContentBox.BorderThickness.Left + ContentBox.BorderThickness.Right;
        // 文書自体の左右余白（文字のある付箋では各 5px）も画像の置き場にはならない。
        var pagePadding = ContentBox.Document.PagePadding;
        var documentPadding = double.IsNaN(pagePadding.Left) ? 0 : pagePadding.Left + pagePadding.Right;
        var allowance = reserveScrollBar ? ScrollbarAllowance : 0;
        return Math.Max(MarkdownImageMinDisplayWidth, boxWidth - padding - border - documentPadding - allowance);
    }

    private double GetMarkdownImageAvailableHeight()
    {
        var boxHeight = ContentBox.ActualHeight > 0 ? ContentBox.ActualHeight : Height;
        return boxHeight
            - ContentBox.Padding.Top - ContentBox.Padding.Bottom
            - ContentBox.BorderThickness.Top - ContentBox.BorderThickness.Bottom;
    }

    /// <summary>
    /// 縦スクロールバーの場所を空けておくかどうか。文字が続く付箋では、
    /// 空けずに広げると後からバーが出たときに画像がはみ出して横スクロールまで
    /// 増えるので、常に空けておく。画像1枚だけの付箋は高さが読み切れるので、
    /// 縦に収まりきるときだけ空けずに済ませ、右端の隙間をなくす。
    /// </summary>
    private bool NeedsScrollBarAllowance(double naturalWidth, double originalWidth, double originalHeight)
    {
        // 付箋を画像に合わせている最中は、収まる大きさをこれから決めるところ。
        // ここで場所を空けると、空けたぶん画像が縮み、その縮んだ姿に高さを
        // 合わせ、また空ける、と堂々巡りになって下に隙間が残り続ける。
        if (_isFittingWindowToImages) return false;
        if (!ViewModel.UsesTightImageLayout) return true;

        var width = Math.Min(naturalWidth, GetMarkdownImageAvailableWidth(reserveScrollBar: false));
        return originalHeight * width / originalWidth > GetMarkdownImageAvailableHeight();
    }

    /// <summary>
    /// FlowDocument は既定で左右に 5px の余白を持つ。画像1枚だけの付箋では
    /// これも詰める。文字のときは既定のままにして、行頭が縁に寄らないようにする。
    /// </summary>
    private void ApplyDocumentPagePadding()
        => ContentBox.Document.PagePadding = ViewModel.UsesTightImageLayout
            ? default
            : new Thickness(DefaultDocumentPagePadding, 0, DefaultDocumentPagePadding, 0);

    /// <summary>RichTextBox が FlowDocument に与える左右余白の既定値。</summary>
    private const double DefaultDocumentPagePadding = 5;

    private sealed record MarkdownImageContext(
        int LineIndex,
        int Start,
        int Length,
        string Alt,
        string Target,
        double OriginalWidth,
        double OriginalHeight,
        double DisplayWidth,
        double DisplayHeight);

    private sealed record PendingMarkdownImageResize(MarkdownImageContext Context, int Percent);

    /// <summary>
    /// 本文メニューの先頭へ差し込む画像用の項目を作る。中身は開くたびに
    /// <see cref="UpdateImageMenuItems"/> が右クリック先の画像へ向け直すので、
    /// ここでは画像を特定せず、器だけを1回作る。
    /// 倍率だけ小メニューに畳んであるのは、通常の項目まで並ぶと画面に
    /// 収まらなくなるため。よく使う4つは開いてすぐ押せる位置に残す。
    /// </summary>
    private IReadOnlyList<FrameworkElement> BuildImageMenuItems()
    {
        _imageSizeItem = new MenuItem { Header = LocalizationService.T("ImageSizeMenu"), Icon = MenuIcon(UiIcons.ImageSize) };
        for (var percent = MarkdownImageMinPercent; percent <= MarkdownImageMaxPercent; percent += 20)
        {
            var percentItem = new MenuItem { Header = $"{percent}%" };
            var selectedPercent = percent;
            percentItem.Click += (_, _) => WithContextMenuImage(c => ResizeMarkdownImage(c, selectedPercent));
            _imageSizeItem.Items.Add(percentItem);
        }
        _imageSizeItem.Items.Add(new Separator());
        _removeImageWidthItem = new MenuItem { Header = LocalizationService.T("RemoveImageWidth") };
        _removeImageWidthItem.Click += (_, _) => WithContextMenuImage(RemoveMarkdownImageWidth);
        _imageSizeItem.Items.Add(_removeImageWidthItem);

        _fitWindowToImageItem = new MenuItem { Header = LocalizationService.T("FitWindowToImage"), Icon = MenuIcon(UiIcons.FitPage) };
        _fitWindowToImageItem.Click += (_, _) => WithContextMenuImage(FitWindowToMarkdownImage);

        _detachImageItem = new MenuItem { Header = LocalizationService.T("DetachImageFromNote"), Icon = MenuIcon(UiIcons.Remove) };
        _detachImageItem.Click += (_, _) => WithContextMenuImage(c => RemoveMarkdownImage(c, deleteFile: false));

        _deleteImageFileItem = new MenuItem { Header = LocalizationService.T("DeleteImageFile"), Icon = MenuIcon(UiIcons.Delete) };
        _deleteImageFileItem.Click += (_, _) => WithContextMenuImage(c => RemoveMarkdownImage(c, deleteFile: true));

        // draw.io の図が入った PNG のときだけ出す。貼ってある絵がそのまま
        // 編集できる図面なので、画像の項目の先頭に置く。
        _editImageInDrawioItem = new MenuItem { Header = LocalizationService.T("EditInDrawio"), Icon = MenuIcon(UiIcons.Edit) };
        _editImageInDrawioItem.Click += (_, _) => WithContextMenuImage(c =>
        {
            if (ResolveImagePath(c.Target) is { } path) EditInDrawio(Path.GetFullPath(path));
        });

        // 絵として貼りたいのか、ファイルとして渡したいのかは場面で変わるので、
        // どちらも用意する（Word へ貼る／メールに添える）。
        _copyImageItem = new MenuItem { Header = LocalizationService.T("CopyImage"), Icon = MenuIcon(UiIcons.Copy) };
        _copyImageItem.Click += (_, _) => WithContextMenuImage(c => CopyMarkdownImage(c, asFile: false));

        _copyImageFileItem = new MenuItem { Header = LocalizationService.T("CopyImageFile"), Icon = MenuIcon(UiIcons.Copy) };
        _copyImageFileItem.Click += (_, _) => WithContextMenuImage(c => CopyMarkdownImage(c, asFile: true));

        _imageMenuSeparator = new Separator();
        return new FrameworkElement[]
        {
            _editImageInDrawioItem, _copyImageItem, _copyImageFileItem, _imageSizeItem,
            _fitWindowToImageItem, _detachImageItem, _deleteImageFileItem, _imageMenuSeparator,
        };
    }

    private void WithContextMenuImage(Action<MarkdownImageContext> action)
    {
        if (_contextMenuImage is { } context) action(context);
    }

    /// <summary>
    /// 右クリックした画像をクリップボードへ。<paramref name="asFile"/> なら
    /// ファイルそのもの、そうでなければ絵として置く。
    /// </summary>
    private void CopyMarkdownImage(MarkdownImageContext context, bool asFile)
    {
        var imagePath = ResolveImagePath(context.Target);
        var copied = imagePath != null && File.Exists(imagePath) &&
            (asFile ? TrySetClipboardFile(Path.GetFullPath(imagePath)) : TrySetClipboardImage(imagePath));
        if (!copied)
            ShowSizeOverlay(LocalizationService.T("CopyImageFailed"));
    }

    /// <summary>
    /// 右クリックがどの画像に当たったかを覚える。ContextMenuOpening の
    /// OriginalSource はメニューの持ち主（ContentBox）になってしまい、
    /// 実際に押された要素が分からないので、押した時点で拾っておく。
    /// </summary>
    private void CaptureContextMenuImage(object? originalSource)
        => _contextMenuImage = FindMarkdownImageContext(originalSource);

    /// <summary>
    /// 覚えておいた画像に合わせて、画像用の項目の表示と可否を整える。
    /// 画像の上でなければ丸ごと隠し、通常の本文メニューだけにする。
    /// </summary>
    private void UpdateImageMenuItems(bool fromKeyboard)
    {
        // キーボードから開いたときは直前の右クリックの記憶が残っているだけなので捨てる。
        if (fromKeyboard) _contextMenuImage = null;
        var visibility = _contextMenuImage == null ? Visibility.Collapsed : Visibility.Visible;
        // 図が入っていない普通の画像に draw.io の項目は出さない。
        _editImageInDrawioItem.Visibility =
            _contextMenuImage is { } drawioCandidate &&
            CanEditInDrawio(ResolveImagePath(drawioCandidate.Target))
                ? Visibility.Visible
                : Visibility.Collapsed;
        _copyImageItem.Visibility = visibility;
        _copyImageFileItem.Visibility = visibility;
        _imageSizeItem.Visibility = visibility;
        _fitWindowToImageItem.Visibility = visibility;
        _fitWindowToImageItem.IsEnabled = !_isEditMode;
        _detachImageItem.Visibility = visibility;
        _deleteImageFileItem.Visibility = visibility;
        _imageMenuSeparator.Visibility = visibility;
        // 付箋の全画像版は、右クリックした画像を対象にする版と入れ替える。
        // 画像1枚の付箋では同じ動きの項目が2つ並んでしまうため。
        var wholeNoteVisibility = _contextMenuImage == null ? Visibility.Visible : Visibility.Collapsed;
        _fitWindowToImagesItem.Visibility = wholeNoteVisibility;
        _fitWindowToImagesSeparator.Visibility = wholeNoteVisibility;
        if (_contextMenuImage is not { } context) return;

        var canEdit = !IsContentReadOnly();
        _imageSizeItem.IsEnabled = CanResizeMarkdownImage();
        _detachImageItem.IsEnabled = canEdit;
        _deleteImageFileItem.IsEnabled = canEdit && IsImageFileInNoteAssets(context.Target);
    }

    private MarkdownImageContext? FindMarkdownImageContext(object? originalSource)
    {
        var node = originalSource as DependencyObject;
        // 本文は Run や Paragraph の入れ子なので、いくら深くても十数段。
        // 打ち切りを置くのは、木を遡る2つの経路が行き来して戻らなくなる
        // ことがあり得るため。右クリックのたびに通る場所なので止めない。
        for (var depth = 0; node != null && depth < 64; depth++)
        {
            if (node is WpfImage image && _markdownImageContexts.TryGetValue(image, out var context))
                return context;
            node = GetParentNode(node);
        }

        return null;
    }

    /// <summary>
    /// 木を1段だけ遡る。本文の文字を右クリックすると Run から始まって
    /// FlowDocument まで来るが、これは Visual ではないので
    /// <see cref="VisualTreeHelper.GetParent"/> は null ではなく例外を返す。
    /// Visual かどうかで経路を選び分ける。
    /// </summary>
    private static DependencyObject? GetParentNode(DependencyObject node)
        => node is Visual or System.Windows.Media.Media3D.Visual3D
            ? VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node)
            : LogicalTreeHelper.GetParent(node);

    private bool CanResizeMarkdownImage()
        => true;

    private void RemoveMarkdownImageWidth(MarkdownImageContext context)
    {
        if (ShouldUseImageWidthOverrides())
        {
            ClearMarkdownImageWidthOverride(context);
            return;
        }

        ReplaceMarkdownImage(context, BuildMarkdownImageText(context, null));
    }

    private bool ResizeMarkdownImageAtPoint(System.Windows.Point point, int wheelDelta)
    {
        var hit = VisualTreeHelper.HitTest(ContentBox, point)?.VisualHit as DependencyObject;
        while (hit != null)
        {
            if (hit is WpfImage image && _markdownImageContexts.TryGetValue(image, out var context))
            {
                QueueNextMarkdownImageResize(context, image, wheelDelta);
                return true;
            }

            hit = VisualTreeHelper.GetParent(hit);
        }

        return false;
    }

    private void QueueNextMarkdownImageResize(MarkdownImageContext context, WpfImage image, int wheelDelta)
    {
        if (!CanResizeMarkdownImage())
        {
            ShowSizeOverlay(LocalizationService.T("EditLockNotice"));
            return;
        }

        var currentPercent = GetCurrentMarkdownImagePercent(context, image);
        var nextPercent = Math.Clamp(
            currentPercent + (wheelDelta > 0 ? 20 : -20),
            MarkdownImageMinPercent,
            MarkdownImageMaxPercent);
        QueueMarkdownImageResize(context, nextPercent);
        ShowSizeOverlay($"画像 {nextPercent}%");
    }

    private int GetCurrentMarkdownImagePercent(MarkdownImageContext context, WpfImage image)
    {
        if (_pendingMarkdownImageResize is { } pending &&
            pending.Context.LineIndex == context.LineIndex &&
            pending.Context.Start == context.Start &&
            string.Equals(pending.Context.Target, context.Target, StringComparison.Ordinal))
        {
            return pending.Percent;
        }

        // image.Width == 0 は「サイズ0%を明示的に指定した」有効な状態なので、
        // NaN（未指定）とは区別する。0 を "未指定" 扱いすると、0%まで縮めた画像の
        // 現在値が誤って ActualWidth/OriginalWidth 側にフォールバックしてしまう。
        var currentWidth = !double.IsNaN(image.Width)
            ? image.Width
            : image.ActualWidth > 0
                ? image.ActualWidth
                : context.OriginalWidth;

        return (int)Math.Round(currentWidth / context.OriginalWidth * 100.0 / 20.0) * 20;
    }

    private void QueueMarkdownImageResize(MarkdownImageContext context, int percent)
    {
        _pendingMarkdownImageResize = new PendingMarkdownImageResize(context, percent);
        if (_isMarkdownImageResizeQueued)
            return;

        _isMarkdownImageResizeQueued = true;
        Dispatcher.BeginInvoke(ProcessPendingMarkdownImageResize, System.Windows.Threading.DispatcherPriority.Background);
    }

    private void ProcessPendingMarkdownImageResize()
    {
        var pending = _pendingMarkdownImageResize;
        _pendingMarkdownImageResize = null;
        _isMarkdownImageResizeQueued = false;
        if (pending == null)
            return;

        try
        {
            ResizeMarkdownImage(pending.Context, pending.Percent);
        }
        catch (Exception ex)
        {
            ErrorReporter.ReportNonFatal("Resize markdown image", ex);
            ShowSizeOverlay("画像サイズ変更に失敗しました");
        }
    }

    private void ResizeMarkdownImage(MarkdownImageContext context, int percent)
    {
        percent = Math.Clamp(percent, MarkdownImageMinPercent, MarkdownImageMaxPercent);
        var width = Math.Max(1, Math.Round(context.OriginalWidth * percent / 100.0));
        if (ShouldUseImageWidthOverrides())
        {
            SetMarkdownImageWidthOverride(context, width);
            return;
        }

        ReplaceMarkdownImage(context, BuildMarkdownImageText(context, width));
    }

    private bool ShouldUseImageWidthOverrides()
        => ViewModel.IsReadOnly || ViewModel.Model.IsExternalContent;

    private double? GetMarkdownImageWidthOverride(MarkdownRenderer.MarkdownImage markdownImage)
    {
        if (!ShouldUseImageWidthOverrides())
            return null;

        return ViewModel.Model.ExternalImageWidthOverrides.TryGetValue(GetMarkdownImageOverrideKey(markdownImage), out var width)
            ? width
            : null;
    }

    private void SetMarkdownImageWidthOverride(MarkdownImageContext context, double width)
    {
        ViewModel.Model.ExternalImageWidthOverrides[GetMarkdownImageOverrideKey(context)] = width;
        ViewModel.Model.UpdatedAt = DateTime.Now;
        RequestSave();
        LoadContent(ViewModel.Content);
    }

    private void ClearMarkdownImageWidthOverride(MarkdownImageContext context)
    {
        ViewModel.Model.ExternalImageWidthOverrides.Remove(GetMarkdownImageOverrideKey(context));
        ViewModel.Model.UpdatedAt = DateTime.Now;
        RequestSave();
        LoadContent(ViewModel.Content);
    }

    private static string GetMarkdownImageOverrideKey(MarkdownRenderer.MarkdownImage image)
        => $"{image.LineIndex}:{image.Start}:{image.Target}";

    private static string GetMarkdownImageOverrideKey(MarkdownImageContext context)
        => $"{context.LineIndex}:{context.Start}:{context.Target}";

    private void FitWindowToMarkdownImage(MarkdownImageContext context)
        => FitWindowToMarkdownImages([context]);

    private void FitWindowToMarkdownImages()
        => FitWindowToMarkdownImages(_markdownImageContexts.Values.ToList());

    /// <summary>
    /// 付箋を画像にぴったり合わせる。<see cref="MarkdownImageContext"/> で受けるのは、
    /// 途中で LoadContent が走ると Image の実体が作り直されるため。
    /// </summary>
    private void FitWindowToMarkdownImages(IReadOnlyCollection<MarkdownImageContext> contexts)
    {
        // Fitting changes the view bounds, never the temporary editor bounds.
        if (_isEditMode) return;
        CompleteFoldAnimation();
        // Completing an unfold can run a callback that enters edit mode.
        if (_isEditMode) return;
        if (contexts.Count == 0)
            return;

        _isFittingWindowToImages = true;
        var verticalScrollBarVisibility = ContentBox.VerticalScrollBarVisibility;
        var horizontalScrollBarVisibility = ContentBox.HorizontalScrollBarVisibility;
        try
        {
        // Existing Auto bars can keep each other visible: each consumes the space
        // needed to hide the other. Measure the fitted content without either bar,
        // then let Auto decide again (including when the screen limits the size).
        ContentBox.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        ContentBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;

        // 大きさを変えると、幅に合わせて縮めている画像はその場で伸び縮みし、
        // 必要な高さも変わる。1回測って当てるだけでは下に隙間が残るので、
        // 動かなくなるまで測り直す。数回で収まらない組み合わせもあり得るため
        // 上限を置く（振動したままだと操作が返ってこない）。
        for (var pass = 0; pass < 4; pass++)
        {
            UpdateLayout();
            var images = ResolveMarkdownImages(contexts);
            if (images.Count == 0)
                return;

            var (targetWidth, targetHeight) = GetFitToImagesSize(images);
            var settled = Math.Abs(targetWidth - Width) < 1 && Math.Abs(targetHeight - Height) < 1;
            SuppressWindowBoundsSave(() =>
            {
                Width = targetWidth;
                Height = targetHeight;
                KeepInsideWorkArea(Width, Height);
            });
            LoadContent(ViewModel.Content);
            if (settled) break;
        }
        }
        finally
        {
            UpdateLayout();
            ContentBox.VerticalScrollBarVisibility = verticalScrollBarVisibility;
            ContentBox.HorizontalScrollBarVisibility = horizontalScrollBarVisibility;
            _isFittingWindowToImages = false;
        }

        ViewModel.Model.Width = Width;
        ViewModel.Model.Height = Height;
        // 一時的に別モニタへ寄せているあいだは、その位置を本来の位置にしない。
        if (TryStampPositionContext())
        {
            ViewModel.Model.X = Left;
            ViewModel.Model.Y = Top;
            MarkPositionSeparatedIfOpenViewMovedAwayFromClosedView();
        }
        RequestSave();
    }

    private List<WpfImage> ResolveMarkdownImages(IReadOnlyCollection<MarkdownImageContext> contexts)
        => _markdownImageContexts
            .Where(pair => contexts.Any(context => IsSameMarkdownImage(context, pair.Value)))
            .Select(pair => pair.Key)
            .ToList();

    /// <summary>
    /// 同じ画像を指しているか。record の等値では駄目で、表示中の大きさまで
    /// 一致を求めてしまう ―― measure して当てるたびに変わる値なので、
    /// 測り直しの2周目で見失う。本文のどこを指しているかだけで見る。
    /// </summary>
    private static bool IsSameMarkdownImage(MarkdownImageContext a, MarkdownImageContext b)
        => a.LineIndex == b.LineIndex && a.Start == b.Start && a.Target == b.Target;

    private (double Width, double Height) GetFitToImagesSize(IReadOnlyCollection<WpfImage> images)
    {
        var contentExtent = GetMarkdownImageContentExtent(images);
        var (maxWidth, maxHeight) = GetWorkAreaSize();
        var desiredWidth = Math.Max(MinWidth, contentExtent.Width + GetWindowExtraWidthForContent());
        var desiredHeight = Math.Max(FoldedHeight, contentExtent.Height + GetWindowExtraHeightForContent());

        // Aspect-ratio scaling can leave a fractional physical pixel. Rounding the
        // window down clips the document and triggers Auto scrollbars, which then
        // consume more of the viewport. Round outward before applying screen limits.
        var (dpiX, dpiY) = GetDpi();
        desiredWidth = Math.Ceiling(desiredWidth * dpiX) / dpiX;
        desiredHeight = Math.Ceiling(desiredHeight * dpiY) / dpiY;

        // ここまでは中身がぴったり収まる大きさ。画面に入りきらず切り詰める側には
        // スクロールバーが出るので、そのときだけ直交する向きにバーの幅を足す。
        // 常に足していたころは、収まっている付箋にも下と右に隙間が残っていた。
        if (desiredHeight > maxHeight) desiredWidth += ScrollbarAllowance;
        if (desiredWidth > maxWidth) desiredHeight += ScrollbarAllowance;

        return (Math.Min(maxWidth, desiredWidth), Math.Min(maxHeight, desiredHeight));
    }

    private System.Windows.Size GetMarkdownImageContentExtent(IReadOnlyCollection<WpfImage> images)
    {
        var width = 0.0;
        var height = 0.0;
        // TransformToAncestor が失敗した画像は実際の描画位置が分からないため、
        // 縦積みされる前提で高さを別途積算し、最後に height と Math.Max で合成する
        // （height 自体に += してしまうと、他の画像の Math.Max 結果と混ざって
        // 意味のない値になってしまう）。
        var fallbackStackedHeight = 0.0;
        var scrollViewer = FindVisualChild<ScrollViewer>(ContentBox);
        var horizontalOffset = scrollViewer?.HorizontalOffset ?? 0;
        var verticalOffset = scrollViewer?.VerticalOffset ?? 0;
        foreach (var image in images)
        {
            var actualWidth = image.ActualWidth > 0 ? image.ActualWidth : image.Width;
            var actualHeight = image.ActualHeight > 0 ? image.ActualHeight : image.Height;
            if (double.IsNaN(actualWidth) || actualWidth <= 0)
                actualWidth = _markdownImageContexts.TryGetValue(image, out var widthContext)
                    ? widthContext.DisplayWidth
                    : 0;
            if (double.IsNaN(actualHeight) || actualHeight <= 0)
                actualHeight = _markdownImageContexts.TryGetValue(image, out var heightContext)
                    ? heightContext.DisplayHeight
                    : 0;

            try
            {
                var bounds = image.TransformToAncestor(ContentBox)
                    .TransformBounds(new Rect(0, 0, actualWidth, actualHeight));
                width = Math.Max(width, bounds.Right + horizontalOffset + ContentBox.Padding.Right);
                // bounds は画像そのものの矩形。上の余白は位置に織り込み済みなので、
                // 足すのは下の余白だけ。決め打ちの値ではなく実物から取るのは、
                // 画像1枚だけの付箋では余白を 0 にしてあるため。
                height = Math.Max(height, bounds.Bottom + verticalOffset + ContentBox.Padding.Bottom + image.Margin.Bottom);
            }
            catch (InvalidOperationException)
            {
                width = Math.Max(width, actualWidth + ContentBox.Padding.Left + ContentBox.Padding.Right);
                fallbackStackedHeight += actualHeight + image.Margin.Top + image.Margin.Bottom;
            }
        }

        height = Math.Max(height, fallbackStackedHeight);
        return new System.Windows.Size(Math.Max(1, width), Math.Max(1, height));
    }

    // 本文の余白は contentExtent 側で見ているので、ここでは数えない。
    private double GetWindowExtraWidthForContent()
        => ContentBox.BorderThickness.Left + ContentBox.BorderThickness.Right
           + RootBorder.BorderThickness.Left + RootBorder.BorderThickness.Right;

    private double GetWindowExtraHeightForContent()
        => TitleBarExtraHeight
           + ContentBox.BorderThickness.Top + ContentBox.BorderThickness.Bottom
           + RootBorder.BorderThickness.Top + RootBorder.BorderThickness.Bottom;

    /// <summary>
    /// タイトルバーが占める高さ。隠しているときは行ごと畳んであるので 0。
    /// 数えたままだと、本文の下にタイトルバー1本分の空きが残る。
    /// </summary>
    private double TitleBarExtraHeight
        => ViewModel.TitleBarVisibility == Visibility.Visible ? ViewModel.TitleBarHeight : 0;

    private (double Width, double Height) GetWorkAreaSize()
    {
        var screen = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle);
        var (dpiX, dpiY) = GetDpi();
        return (screen.WorkingArea.Width / dpiX, screen.WorkingArea.Height / dpiY);
    }

    private void BeginPaneScrollDrag(System.Windows.Point point)
    {
        var scrollViewer = FindVisualChild<ScrollViewer>(ContentBox);
        if (scrollViewer == null ||
            scrollViewer.ScrollableWidth <= 0 && scrollViewer.ScrollableHeight <= 0)
        {
            return;
        }

        _isPaneScrollDragging = true;
        _suppressNextContentContextMenu = true;
        _paneScrollStartPoint = point;
        _paneScrollStartHorizontalOffset = scrollViewer.HorizontalOffset;
        _paneScrollStartVerticalOffset = scrollViewer.VerticalOffset;
        ContentBox.CaptureMouse();
        ContentBox.Cursor = WpfCursors.SizeAll;
    }

    private void UpdatePaneScrollDrag(System.Windows.Point current)
    {
        var scrollViewer = FindVisualChild<ScrollViewer>(ContentBox);
        if (scrollViewer == null)
            return;

        scrollViewer.ScrollToHorizontalOffset(_paneScrollStartHorizontalOffset - (current.X - _paneScrollStartPoint.X));
        scrollViewer.ScrollToVerticalOffset(_paneScrollStartVerticalOffset - (current.Y - _paneScrollStartPoint.Y));
    }

    private void EndPaneScrollDrag()
    {
        if (!_isPaneScrollDragPending && !_isPaneScrollDragging)
            return;

        _isPaneScrollDragPending = false;
        _isPaneScrollDragging = false;
        if (ContentBox.IsMouseCaptured)
            ContentBox.ReleaseMouseCapture();
        ContentBox.Cursor = IsBodyEditing()
            ? WpfCursors.IBeam
            : WpfCursors.Arrow;
    }

    private static T? FindVisualChild<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed)
                return typed;

            var descendant = FindVisualChild<T>(child);
            if (descendant != null)
                return descendant;
        }

        return null;
    }

    private void ReplaceMarkdownImage(MarkdownImageContext context, string replacement)
    {
        if (ViewModel.Model.IsExternalContent)
            return;

        var lines = ViewModel.Content.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        if (context.LineIndex < 0 || context.LineIndex >= lines.Length)
            return;

        var line = lines[context.LineIndex];
        if (context.Start < 0 ||
            context.Start + context.Length > line.Length ||
            line[context.Start..(context.Start + context.Length)].IndexOf(context.Target, StringComparison.Ordinal) < 0)
        {
            return;
        }

        lines[context.LineIndex] =
            line[..context.Start] +
            replacement +
            line[(context.Start + context.Length)..];

        if (!TrySetNoteContent(string.Join('\n', lines)))
            return;
        LoadContent(ViewModel.Content);
    }

    private void RemoveMarkdownImage(MarkdownImageContext context, bool deleteFile)
    {
        if (IsContentReadOnly())
            return;

        if (deleteFile)
        {
            var confirmed = ConfirmationDialog.ShowFor(
                this,
                LocalizationService.T("DeleteImageFileConfirmMessage"),
                LocalizationService.T("DeleteImageFileConfirmTitle"));
            if (!confirmed)
                return;

            if (!DeleteImageFileIfOwnedByNote(context.Target))
                return;
        }

        RemoveMarkdownImageReference(context, recordUndo: !deleteFile);
    }

    private void RemoveMarkdownImageReference(MarkdownImageContext context, bool recordUndo)
    {
        var previousContent = ViewModel.Content;
        var lines = ViewModel.Content.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n').ToList();
        if (context.LineIndex < 0 || context.LineIndex >= lines.Count)
            return;

        var line = lines[context.LineIndex];
        if (context.Start < 0 ||
            context.Start + context.Length > line.Length ||
            line[context.Start..(context.Start + context.Length)].IndexOf(context.Target, StringComparison.Ordinal) < 0)
        {
            return;
        }

        var before = line[..context.Start];
        var after = line[(context.Start + context.Length)..];
        if (string.IsNullOrWhiteSpace(before) && string.IsNullOrWhiteSpace(after))
            lines.RemoveAt(context.LineIndex);
        else
            lines[context.LineIndex] = before + after;

        var nextContent = string.Join('\n', lines);
        if (!TrySetNoteContent(nextContent))
            return;
        if (recordUndo)
            _contentUndoStack.Push(new ContentUndoEntry(previousContent, nextContent));
        LoadContent(ViewModel.Content);
        ContentBox.Focus();
    }

    private bool DeleteImageFileIfOwnedByNote(string target)
    {
        var imagePath = ResolveImagePath(target);
        if (imagePath == null)
            return false;
        var fullPath = Path.GetFullPath(imagePath);
        if (!File.Exists(fullPath))
            return true;

        if (!IsImageFileInNoteAssets(target))
        {
            ConfirmationDialog.Inform(this,
                LocalizationService.T("DeleteExternalImageFileBlocked"),
                LocalizationService.T("DeleteImageFileConfirmTitle"));
            return false;
        }

        try
        {
            File.Delete(fullPath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private bool IsImageFileInNoteAssets(string target)
    {
        var imagePath = ResolveImagePath(target);
        if (imagePath == null)
            return false;

        var fullPath = Path.GetFullPath(imagePath);
        var assetsRoot = Path.GetFullPath(_storage.GetNoteAssetsDirectoryPath(ViewModel.Model.Id))
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
            Path.DirectorySeparatorChar;

        return fullPath.StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildMarkdownImageText(MarkdownImageContext context, double? width)
        => width.HasValue
            ? FormattableString.Invariant($"![{context.Alt}]({context.Target}){{width={width.Value:0}}}")
            : $"![{context.Alt}]({context.Target})";

    private ObsidianAttachments? _obsidianAttachments;

    private string? ResolveImagePath(string target)
    {
        if (string.IsNullOrWhiteSpace(target))
            return null;

        if (Path.IsPathRooted(target))
            return Path.GetFullPath(target);

        var noteDir = GetMarkdownBaseDirectory();
        var attachment = _obsidianAttachments?.Resolve(target);
        if (attachment != null) return attachment;
        if ((target.Contains("://", StringComparison.Ordinal) ||
             target.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) &&
            Uri.TryCreate(target, UriKind.Absolute, out var uri))
        {
            return uri.IsFile ? uri.LocalPath : null;
        }

        var fullPath = Path.GetFullPath(Path.Combine(noteDir, target.Replace('/', Path.DirectorySeparatorChar)));
        var noteRoot = Path.GetFullPath(noteDir) + Path.DirectorySeparatorChar;
        return fullPath.StartsWith(noteRoot, StringComparison.OrdinalIgnoreCase)
            ? fullPath
            : null;
    }

    private string GetMarkdownBaseDirectory()
    {
        if (ViewModel.Model.IsExternalContent &&
            !string.IsNullOrWhiteSpace(ViewModel.Model.ExternalContentPath))
        {
            var fullPath = Path.GetFullPath(ViewModel.Model.ExternalContentPath);
            return Path.GetDirectoryName(fullPath) ?? _storage.GetNoteDirectoryPath(ViewModel.Model.Id);
        }

        return _storage.GetNoteDirectoryPath(ViewModel.Model.Id);
    }

    // ─── ハイパーリンク ──────────────────────────────────────────

    private Hyperlink CreateHyperlink(string target)
        => CreateHyperlink(target, target);

    private Hyperlink CreateHyperlink(string text, string target)
    {
        var link = new Hyperlink
        {
            Foreground      = ViewModel.UsesDarkNoteColors ? WpfBrushes.LightSkyBlue : WpfBrushes.RoyalBlue,
            Cursor          = WpfCursors.Hand,
            Tag             = target,
            ToolTip         = target,
            TextDecorations = TextDecorations.Underline,
        };
        link.Inlines.AddRange(EmojiText.Split(text));
        link.Click += (_, _) => OpenTarget(target);
        return link;
    }

    private string? ConfirmFileTarget(string target) =>
        FileLaunchPolicy.Approve(target, path => ConfirmationDialog.Confirm(this,
            string.Format(LocalizationService.T("FileChipExecutableConfirm"), Path.GetFileName(path), path),
            LocalizationService.T("ExecutableTitle"),
            LocalizationService.T("ExecutableRun"),
            DialogKind.Warning), Settings, external: ViewModel.Model.IsExternalContent);

    private void OpenTarget(string requested)
    {
        try
        {
            if (ConfirmFileTarget(requested) is not { } target) return;
            UserEnvironment.Refresh();
            if (LinkDetector.IsFolder(target))
                Process.Start("explorer.exe", $"\"{target}\"");
            else
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ErrorReporter.ReportNonFatal("Open link target", ex);
        }
    }

    private void ConfigureExternalContentWatcher()
    {
        DisposeExternalContentWatcher();
        if (!ViewModel.Model.IsExternalContent ||
            string.IsNullOrWhiteSpace(ViewModel.Model.ExternalContentPath))
            return;

        try
        {
            // 通常の外部参照は変更通知と、間隔の長い定期確認。tail 表示のログは、開いたままの
            // 追記に備えて共有タイマーで長さ・更新日時の確認も併用する。
            var settings = Settings;
            _externalContentMonitor = new ExternalFileMonitor(
                ViewModel.Model.ExternalContentPath, () => settings.ExternalFile, ReloadExternalContent,
                usePolling: ViewModel.Model.ExternalTailMode,
                // tail でない付箋も、変更通知が届かない場所に備えて時々確かめる。
                backgroundCheck: !ViewModel.Model.ExternalTailMode);
            _externalContentMonitor.Polled += OnExternalContentPolled;
            _externalContentMonitor.PollingStopped += OnExternalContentPollingStopped;
            // 起動時の読み込みから初回表示までの変更も、監視開始後に拾う。
            EnsureExternalContentSession().Request();
        }
        catch (Exception ex)
        {
            ErrorReporter.ReportNonFatal("Watch external content", ex);
        }
    }

    /// <summary>
    /// 止めていた外部ファイルの確認を再開する。開いたまま追記されるファイルは
    /// 監視の通知が来ないことがあるので、見に来たのをきっかけに確かめ直す。
    /// </summary>
    private void WakeExternalContentMonitor() => _externalContentMonitor?.Wake();

    // 確認の知らせはワーカースレッドから届く。
    private void OnExternalContentPolled()
        => Dispatcher.BeginInvoke(() => ShowExternalPolling(true));

    private void OnExternalContentPollingStopped()
        => Dispatcher.BeginInvoke(() => ShowExternalPolling(false));

    /// <summary>
    /// 確認中を知らせる丸を、確認のたびに濃くしてから次の確認までにゆっくり薄くする。
    /// 点けたり消したりするより目に障らず、タイマーが動いていることは分かる。
    /// </summary>
    private void ShowExternalPolling(bool polling)
    {
        if (_isClosed) return;
        ViewModel.IsExternalPolling = polling && ViewModel.Model.IsExternalContent;
        if (!ViewModel.IsExternalPolling)
        {
            ExternalPollingIndicator.BeginAnimation(UIElement.OpacityProperty, null);
            ExternalPollingIndicator.Opacity = 0;
            return;
        }

        if (!Motion.Enabled)
        {
            ExternalPollingIndicator.BeginAnimation(UIElement.OpacityProperty, null);
            ExternalPollingIndicator.Opacity = 0.6; // 動かさず、確認中であることだけ示す
            return;
        }

        var fade = new System.Windows.Media.Animation.DoubleAnimation(0.85, 0.2,
            TimeSpan.FromMilliseconds(Settings.ExternalFile.PollIntervalMs * 0.9));
        ExternalPollingIndicator.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private void DisposeExternalContentWatcher()
    {
        _externalContentSession?.Dispose();
        _externalContentSession = null;

        if (_externalContentMonitor != null)
        {
            _externalContentMonitor.Polled -= OnExternalContentPolled;
            _externalContentMonitor.PollingStopped -= OnExternalContentPollingStopped;
            _externalContentMonitor.Dispose();
            _externalContentMonitor = null;
            ShowExternalPolling(false);
        }
    }

    /// <summary>
    /// tail 表示（末尾N行のみ・プレーンテキスト・自動スクロール）の有効/無効を
    /// 切り替える。コンテキストメニューの「tail モード」項目から呼ばれる。
    /// </summary>
    public void ToggleExternalTailMode()
    {
        if (!ViewModel.Model.IsExternalContent)
            return;

        ViewModel.IsExternalTailMode = !ViewModel.IsExternalTailMode;
        ConfigureExternalContentWatcher();
        ViewModel.Model.UpdatedAt = DateTime.Now;
        RequestSave();

        if (_isEditMode)
            return;

        LoadContent(ViewModel.Content);
        if (ViewModel.Model.ExternalTailMode)
            ContentBox.ScrollToEnd();
    }

    public void OpenExternalFile()
    {
        if (!ViewModel.Model.IsExternalContent ||
            string.IsNullOrWhiteSpace(ViewModel.Model.ExternalContentPath))
            return;

        OpenTarget(Path.GetFullPath(ViewModel.Model.ExternalContentPath));
    }

    public void OpenExternalFolder()
    {
        if (!ViewModel.Model.IsExternalContent ||
            string.IsNullOrWhiteSpace(ViewModel.Model.ExternalContentPath))
            return;

        var folder = Path.GetDirectoryName(Path.GetFullPath(ViewModel.Model.ExternalContentPath));
        if (!string.IsNullOrWhiteSpace(folder))
            OpenTarget(folder);
    }

    public void ConvertExternalToNormalNote()
    {
        if (!ViewModel.Model.IsExternalContent)
            return;

        // 変換前に最新の内容を取り直す。読めない場合は表示中の内容
        // （直前に読めていた内容）をそのまま引き継ぐ。
        if (StorageService.TryReadExternalContent(ViewModel.Model, out var freshContent))
        {
            if (!CanAcceptNoteContent(freshContent))
            {
                ShowSizeOverlay(string.Format(
                    LocalizationService.T("NoteContentTooLarge"),
                    FormatByteSize(Settings.MaxNoteContentBytes)));
                return;
            }

            ViewModel.Content = freshContent;
        }

        DisposeExternalContentWatcher();
        ViewModel.ClearExternalContentPath();
        ViewModel.IsReadOnly = false;
        ViewModel.Icon = "📝";
        RequestSave();
        // ApplyReadOnlyState は「読み取り専用でなくなった」場合そのまま return し
        // LoadContent を呼ばない。ここでは Content 自体を上の freshContent で
        // 差し替えているので、タイトルのパス表示なども含めて明示的に描き直す。
        ApplyReadOnlyState();
        if (!_isEditMode)
            LoadContent(ViewModel.Content);
        ConfigureContextMenus();
    }

    private sealed class RelayCommand(Action<object?> execute) : ICommand
    {
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => execute(parameter);
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }

}
