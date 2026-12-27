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

using ScreenPinNotes.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace ScreenPinNotes.Views;

public partial class StickyNoteWindow
{
    /// <summary>タイトルバー右端のボタンを、リサイズ枠より1px内側へ離す幅。</summary>
    private double TitleBarEndGapWidth => Settings.Layout.ResizeBorder + 1;

    private double MeasureFoldedWidth()
    {
        if (ViewModel.Model.ManualFoldedWidth is > 0 and var manual && double.IsFinite(manual))
            return Math.Max(MinWidth, manual);
        var hidden = ViewModel.IsTitleBarHidden;
        var text = hidden ? _foldedPreviewSourceText : ViewModel.DisplayTitle;
        // Measure the unshortened path, not the text fitted to the previous width.
        var path = MarkdownRenderer.GetImageOnlyTarget(ViewModel.Content);
        if (path != null && (hidden || string.IsNullOrWhiteSpace(ViewModel.Title))) text = path;
        var font = hidden ? new System.Windows.Media.FontFamily(ViewModel.FontFamily) : TitleText.FontFamily;
        var measured = new System.Windows.Media.FormattedText(text,
            System.Globalization.CultureInfo.CurrentCulture, System.Windows.FlowDirection.LeftToRight,
            new System.Windows.Media.Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
            ViewModel.TitleFontSize, ViewModel.TextForeground,
            System.Windows.Media.VisualTreeHelper.GetDpi(this).PixelsPerDip);
        EmojiText.ApplyFont(measured, text);
        var icon = string.IsNullOrEmpty(ViewModel.Icon) ? 0 : ViewModel.TitleIconSize;
        var padding = ViewModel.NoteContentPadding;
        var chrome = hidden
            ? RootBorder.BorderThickness.Left + RootBorder.BorderThickness.Right + padding.Left + padding.Right + 10 + (icon == 0 ? 24 : icon + 18)
            : 10 + (icon == 0 ? 0 : icon + 6) + 26 * (Settings.ShowFoldButton ? 3 : 2) + TitleBarEndGapWidth;
        if (!hidden)
            foreach (var child in TitleBar.Children.OfType<TextBlock>().Where(c => Grid.GetColumn(c) is >= 2 and <= 4))
            {
                child.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                chrome += child.DesiredSize.Width;
            }
        return Math.Clamp(Math.Ceiling(measured.WidthIncludingTrailingWhitespace + chrome),
            MinWidth, Math.Max(MinWidth, Math.Min(480, ViewModel.Model.Width)));
    }

    /// <summary>
    /// ウィンドウを今の表示（開いた／閉じた）本来の大きさへ合わせ直す。保存値は変えない。
    /// </summary>
    private void RestorePresentationBounds()
        => SuppressWindowBoundsSave(() =>
        {
            Trace("RestorePresentationBounds");
            if (ViewModel.IsFolded)
            {
                SetResizeEnabled(false); // 1行分の高さとその上下限を当て直す
                Width = MeasureFoldedWidth();
            }
            else
            {
                Width = ViewModel.Model.Width;
                Height = _geometry.ExpandedHeight;
            }
        });

    private void FitFoldedWidth()
    {
        if (!ViewModel.IsFolded || _isEditMode || _isFoldAnimationRunning) return;
        SuppressWindowBoundsSave(() => Width = MeasureFoldedWidth());
    }

    internal bool IsTemporarilyRaised { get; private set; }

    private void SetTemporaryRaise(bool raised)
    {
        IsTemporarilyRaised = raised;
        Topmost = ViewModel.IsTopmost || raised;
        if (raised) ChangeZOrder(true);
    }

    // ─── 閉じた表示 / 開いた表示 ────────────────────────────────

    private void Fold_Click(object sender, RoutedEventArgs e) => ToggleFold();

    /// <summary>
    /// 折りたたみ中の本文の見せ方をそろえる。タイトルバーを隠しているときは
    /// 専用のプレビューだけを表示する。本文は再展開で再利用するため保持する。
    /// </summary>
    private void ApplyFoldedContentPresentation()
    {
        var foldedToFirstLine = ViewModel.IsFolded && ViewModel.IsTitleBarHidden;
        ContentBox.Visibility = ViewModel.IsFolded
            ? Visibility.Collapsed
            : Visibility.Visible;
        FoldedPreviewHost.Visibility = foldedToFirstLine ? Visibility.Visible : Visibility.Collapsed;
        if (foldedToFirstLine) UpdateFoldedPreview(ViewModel.Content);
        ApplyTitleBarOverlayVerticalPlacement();
    }

    /// <summary>
    /// タイトルバーの代わりに出すボタンの縦位置。開いた付箋では本文の右上に置くが、
    /// 1行に畳んだ付箋では上から4px空けると高さが足りず下へはみ出して見えるので、
    /// 行の上下中央にそろえる。
    /// </summary>
    private void ApplyTitleBarOverlayVerticalPlacement()
    {
        var oneLine = ViewModel.IsFolded && ViewModel.IsTitleBarHidden;
        var alignment = oneLine ? VerticalAlignment.Center : VerticalAlignment.Top;
        var top = oneLine ? 0 : TitleBarOverlayTopMargin;
        if (TitleBarOverlay.VerticalAlignment != alignment)
            TitleBarOverlay.VerticalAlignment = alignment;
        var margin = TitleBarOverlay.Margin;
        if (Math.Abs(margin.Top - top) >= 0.5)
            TitleBarOverlay.Margin = new Thickness(margin.Left, top, margin.Right, margin.Bottom);
    }

    // onUnfolded: 開いた表示へのアニメーション完了後に呼ぶコールバック（省略可）。
    // 閉じた表示から「開いた表示にして編集モードに入る」ような、アニメーション完了を
    // 待ってから続けたい処理のために用意している。アニメーション実行中に
    // Height へ直接代入する処理（編集サイズの適用等）を
    // 呼んでしまうと、進行中のアニメーションが中途半端な値で凍結されてしまう。
    private void ApplyFoldState(bool folded, Action? onUnfolded = null)
        => SuppressWindowBoundsSave(() => ApplyFoldStateCore(folded, onUnfolded));

    // Activation, bindings and resize constraints can synchronously dispatch layout
    // while IsFolded already describes the destination but bounds still describe
    // the source. Protect the entire transition, not only individual assignments.
    private void ApplyFoldStateCore(bool folded, Action? onUnfolded)
    {
        if (DiagnosticTrace.Enabled)
            Trace($"ApplyFoldState folded={folded} model={ViewModel.Model.Width:0.#}x{ViewModel.Model.Height:0.#} " +
                  $"foldedWidth={ViewModel.Model.FoldedWidth:0.#} manualFoldedWidth={ViewModel.Model.ManualFoldedWidth:0.#}");
        _resizeContentRefresh?.Abort();
        if (!folded)
        {
            var (dpiX, dpiY) = GetDpi();
            _geometry.CaptureFolded(Left, Top, Width, dpiX, dpiY);

            BodyEditBox.Visibility = Visibility.Collapsed;
            ViewModel.IsFolded = false;
            Activate();
            SetTemporaryRaise(true);
            UpdateTitleBarButtonsVisibility();
            ScheduleTitlePreview();
            SetResizeEnabled(true);
            System.Windows.Size? prepared = null;
            RunFoldAnimation(_geometry.ExpandedHeight, () =>
            {
                // 本文は開き終わりの大きさで1回だけ組み、動いている間は窓で切り取って見せる。
                // 窓に合わせて毎コマ組み直すと、長い本文で動きが止まる。
                // とても長い本文は1回組むだけでも待つので、先に開いてから見せる。
                if (ViewModel.Content.Length > MaxContentLengthShownWhileUnfolding) return;
                prepared = ExpandedContentSize();
                PinContentSize(prepared.Value);
                ApplyFoldedContentPresentation();
                if (!_isEditMode) EnsureExpandedContent();
            }, () =>
            {
                // 保存する位置と大きさは、動きの途中ではなくここで決める。
                SuppressWindowBoundsSave(() =>
                {
                    Width = ViewModel.Model.Width; // 開いた表示専用の幅に戻す
                    Left = ViewModel.Model.X;
                    Top = ViewModel.Model.Y;
                    KeepInsideWorkArea(Width, _geometry.ExpandedHeight);
                    ReconcileScreenPlacement();
                });
                _geometry.CaptureExpanded(Left, Top, ViewModel.Model.Width, _geometry.ExpandedHeight, dpiX, dpiY);
                UnpinContentSize();
                ApplyFoldedContentPresentation();
                UpdateLayout();
                if (!_isEditMode && !(prepared is { } size && IsContentSize(size)))
                    EnsureExpandedContent();
                ReconcileScreenPlacement();
                QueueFoldedGhostUpdate();
                onUnfolded?.Invoke();
            });
        }
        else
        {
            SetTemporaryRaise(false);
            if (_isEditMode) EnterViewModeCore(); // 閉じた表示では閲覧モードに戻す
            if (_isEditMode) return; // 編集終了が抑止された場合は折りたたまない。
            _expandedScrollX = ContentBox.HorizontalOffset;
            _expandedScrollY = ContentBox.VerticalOffset;
            var (dpiX, dpiY) = GetDpi();
            _geometry.CaptureExpanded(Left, Top, Width, Height, dpiX, dpiY);
            // アニメーション中の SizeChanged で Model.Height が
            // 途中の値に上書きされないよう先にフラグを立てる
            ViewModel.IsFolded = true;
            // 幅の調整が動きより先に走らないよう、ここから動作中として扱う。
            _isFoldAnimationRunning = true;
            // 先頭行だけ更新し、本文の表示要素と画像は保持する。
            if (ViewModel.IsTitleBarHidden)
                UpdateFoldedPreview(ViewModel.Content);
            UpdateTitleBarButtonsVisibility();
            ScheduleTitlePreview();
            HideEditToolbar();
            var foldedLeft = ViewModel.Model.FoldedX ?? Left;
            var foldedTop = ViewModel.Model.FoldedY ?? Top;
            // 本文の幅は保持し、閉じた表示は内容に合わせる。
            RunFoldAnimation(FoldedHeight, () =>
            {
                // 本文は今の大きさのまま、窓で切り取られていくように見せる。
                PinContentSize(new System.Windows.Size(ContentBox.ActualWidth, ContentBox.ActualHeight));
            }, () =>
            {
                UnpinContentSize();
                ApplyFoldedContentPresentation();
                BodyEditBox.Visibility = Visibility.Collapsed;
                SuppressWindowBoundsSave(() =>
                {
                    Left = foldedLeft;
                    Top = foldedTop;
                    Width = MeasureFoldedWidth();
                    ReconcileScreenPlacement();
                });
                _geometry.CaptureFolded(Left, Top, Width, dpiX, dpiY);
                SetResizeEnabled(false); // タイトルバーのみの時はリサイズ不可
                UpdateLayout();
                UpdateImagePathPreview();
                QueueFoldedGhostUpdate(); // 影の場所へ着いたので影を消す
            });
        }
        RequestSave();
    }

    /// <summary>これより長い本文は、組むのに時間がかかって動き出しが遅れるので、展開の動きの間は出さない。</summary>
    private const int MaxContentLengthShownWhileUnfolding = 3000;

    private Action? _completeFoldAnimation;

    private void CompleteFoldAnimation() => _completeFoldAnimation?.Invoke();

    /// <summary>
    /// 折りたたみの切り替えを行う。動かせるときは <paramref name="prepare"/> のあと窓を滑らせ、
    /// 終わったら <paramref name="completed"/> が正しい位置と大きさを決める。動かせないときは
    /// すぐに <paramref name="completed"/> へ進む。
    /// </summary>
    private void RunFoldAnimation(double finalHeight, Action prepare, Action completed)
    {
        _isFoldAnimationRunning = true;
        Action finish = null!;
        finish = () =>
        {
            // 取り外したアニメーションの完了通知が遅れて届いても再実行しない。
            if (_completeFoldAnimation != finish) return;
            _completeFoldAnimation = null;
            _foldGlide = null;
            BeginAnimation(FoldProgressProperty, null);
            SuppressWindowBoundsSave(() => Height = finalHeight);
            _isFoldAnimationRunning = false;
            if (DiagnosticTrace.Enabled) Trace($"FoldAnimation finished to={finalHeight:0.#}");
            completed();
        };
        _completeFoldAnimation = finish;
        if (!TryPlanFoldGlide(out var from, out var to))
        {
            finish();
            return;
        }
        prepare();
        _foldGlide = (from, to);
        Motion.Animate(this, FoldProgressProperty, 0, 1, Motion.Normal, finish);
    }

    // ─── 折りたたみの動き ────────────────────────────────────────
    //
    // 左・上・幅・高さを別々に動かすと、1コマに4回窓が動いて縁が揺れる。
    // 進み具合を1つだけ動かし、1コマに1回、物理ピクセルでまとめて窓へ渡す。

    private (Rect From, Rect To)? _foldGlide;

    private static readonly DependencyProperty FoldProgressProperty = DependencyProperty.Register(
        "FoldProgress", typeof(double), typeof(StickyNoteWindow),
        new PropertyMetadata(0.0, (d, e) => ((StickyNoteWindow)d).ShowFoldFrame((double)e.NewValue)));

    private void ShowFoldFrame(double progress)
    {
        if (_foldGlide is not { } glide || _isClosed) return;
        // 端どうしを丸めてから幅を出す。幅を別に丸めると、動かないはずの端が1px揺れる。
        int Edge(double from, double to) => (int)Math.Round(from + (to - from) * progress);
        var left = Edge(glide.From.Left, glide.To.Left);
        var top = Edge(glide.From.Top, glide.To.Top);
        var right = Edge(glide.From.Right, glide.To.Right);
        var bottom = Edge(glide.From.Bottom, glide.To.Bottom);
        SuppressWindowBoundsSave(() => SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero,
            left, top, right - left, bottom - top, SetWindowPosFlags.NoZOrder | SetWindowPosFlags.NoActivate));
    }

    /// <summary>
    /// 今の場所から目標の場所までの動きを決める。目標は見せ方のための見積もりで、保存には使わない。
    /// 拡大率の違う画面へ移るときや、モニタ構成が変わって寄せて表示しているときは、
    /// 途中の座標が定まらないので動かさない。
    /// </summary>
    private bool TryPlanFoldGlide(out Rect from, out Rect to)
    {
        from = to = default;
        if (!Settings.EnableFoldAnimation || !Motion.Enabled || !IsVisible || WindowState != WindowState.Normal) return false;
        if (!TryGetWindowRect(new WindowInteropHelper(this).Handle, out from) || !CurrentPositionContext().CanStore) return false;

        var note = ViewModel.Model;
        var (dpi, _) = GetDpi();
        if (note.PositionScale > 0 && Math.Abs(note.PositionScale - dpi) > 0.001) return false;
        var folded = ViewModel.IsFolded;
        var x = Math.Round((folded ? note.FoldedX ?? note.X : note.X) * dpi);
        var y = Math.Round((folded ? note.FoldedY ?? note.Y : note.Y) * dpi);
        var width = Math.Round((folded ? MeasureFoldedWidth() : note.Width) * dpi);
        var height = Math.Round((folded ? FoldedHeight : _geometry.ExpandedHeight) * dpi);
        if (!folded)
        {
            // KeepInsideWorkArea と同じ寄せ方。
            var area = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)x, (int)y)).WorkingArea;
            y = Math.Max(area.Top, Math.Min(y, area.Bottom - height));
            x = Math.Max(area.Left, Math.Min(x, area.Right - width));
        }
        to = new Rect(x, y, width, height);

        var target = to;
        var monitors = MonitorLayout.Current();
        double Overlap(MonitorInfo monitor)
        {
            var shared = Rect.Intersect(monitor.WorkArea, target);
            return shared.IsEmpty ? 0 : shared.Width * shared.Height;
        }
        return MonitorLayout.IsReachable(to, monitors) &&
               Math.Abs(monitors.MaxBy(Overlap).Scale - dpi) < 0.001;
    }

    /// <summary>開き終わったときの本文の大きさ。</summary>
    private System.Windows.Size ExpandedContentSize()
    {
        var border = RootBorder.BorderThickness;
        var titleBar = ViewModel.IsTitleBarHidden ? 0 : ViewModel.TitleBarHeight;
        return new System.Windows.Size(
            Math.Max(1, ViewModel.Model.Width - border.Left - border.Right),
            Math.Max(1, _geometry.ExpandedHeight - border.Top - border.Bottom - titleBar));
    }

    private bool IsContentSize(System.Windows.Size size)
        => Math.Abs(ContentBox.ActualWidth - size.Width) < 1 && Math.Abs(ContentBox.ActualHeight - size.Height) < 1;

    private void PinContentSize(System.Windows.Size size)
    {
        ContentBox.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        ContentBox.VerticalAlignment = VerticalAlignment.Top;
        ContentBox.Width = size.Width;
        ContentBox.Height = size.Height;
    }

    private void UnpinContentSize()
    {
        ContentBox.ClearValue(WidthProperty);
        ContentBox.ClearValue(HeightProperty);
        ContentBox.ClearValue(HorizontalAlignmentProperty);
        ContentBox.ClearValue(VerticalAlignmentProperty);
    }
}
