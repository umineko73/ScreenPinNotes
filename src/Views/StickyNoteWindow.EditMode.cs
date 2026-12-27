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
    // ─── Edit / View モード ──────────────────────────────────────

    public void StartEditingNewNote()
    {
        // Wait until the creating button/tray menu has finished handling input,
        // so its focus restoration does not steal the new note's caret.
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
        {
            if (_isClosed || !IsVisible) return;
            Activate();
            EnterEditMode();
        }));
    }

    /// <summary>
    /// 中身を入れて作った付箋（クリップボードから作成）を、編集には入らず前に出す。
    /// 作成を指示したメニューやショートカットの処理が終わってから活性化する。
    /// </summary>
    public void RevealNewNote()
    {
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
        {
            if (_isClosed || !IsVisible) return;
            Activate();
            _host?.NoteTouched(this);
        }));
    }

    private void EnterEditModeCore()
    {
        if (_isEditMode && BodyEditBox.Visibility == Visibility.Visible) return;
        var startingEdit = !_isEditMode;
        _displayState.BeginBodyEdit();
        EditingBadge.Visibility = Visibility.Visible;
        DoneEditingButton.Visibility = Visibility.Visible;
        if (startingEdit) ApplyEditingSize(true);
        ViewModel.SetForceOpaque(true);
        _suppressTextChange = true;
        try
        {
            BodyEditBox.Text = ViewModel.Content;
            BodyEditBox.Select(BodyEditBox.Text.Length, 0);
        }
        finally
        {
            _suppressTextChange = false;
        }

        ContentBox.Visibility = Visibility.Collapsed;
        BodyEditBox.Visibility = Visibility.Visible;
        ContentBox.ToolTip = null;
        // タイトルも同時に編集可能にする。フォーカスは本文に置いたままにし、
        // タイトルを直したい人だけ自分でクリックしてもらう。
        TitleText.Visibility    = Visibility.Collapsed;
        TitleEditBox.Visibility = Visibility.Visible;
        UpdateControlsVisibility();
        if (!BodyEditBox.IsKeyboardFocusWithin)
        {
            BodyEditBox.Focus();
            Keyboard.Focus(BodyEditBox);
        }
        QueueEndOfTextShadeUpdate();
    }

    private bool IsBodyEditing()
        => _displayState.Mode == NoteDisplayMode.BodyEdit;

    private void ApplyEditingSize(bool editing)
    {
        if (ViewModel.IsFolded) return;
        var model = ViewModel.Model;
        var (width, height) = _geometry.GetSize(editing);
        SuppressWindowBoundsSave(() =>
        {
            // 編集モードの大きさと同じく、位置も一時的なものとして扱う。
            // 閲覧へ戻すときに記憶してある展開時の左上へ戻さないと、編集中に
            // 左辺・上辺を引っ張ったぶんや、広げた枠を作業領域へ押し戻したぶんだけ、
            // 大きさだけ元へ戻って位置がずれた付箋になる。
            if (!editing)
            {
                Left = model.X;
                Top = model.Y;
            }
            Width = Math.Max(MinWidth, width);
            Height = Math.Max(MinHeight, height);
            KeepInsideWorkArea(Width, Height);
            UpdateLayout();
        });
        // 編集へ入るときは書き戻さない。ここで動くのはアプリ都合の一時的なずれで、
        // ユーザーが決めた位置ではない。戻すときだけ、作業領域からはみ出して
        // 補正された場合に備えて記録し直す。
        if (!editing)
        {
            var (dpiX, dpiY) = GetDpi();
            _geometry.StorePosition(
                NoteGeometryState.PreserveLogicalValue(model.X, Left, dpiX),
                NoteGeometryState.PreserveLogicalValue(model.Y, Top, dpiY));
        }
        UpdateEditToolbarPlacement();
    }

    private void EnterTitleEditModeCore()
    {
        ViewModel.SetForceOpaque(true);
        if (!_isEditMode)
        {
            _displayState.BeginTitleEdit();
            // タイトルだけ直すときも、確定はここから。ツールバーには置いていない。
            DoneEditingButton.Visibility = Visibility.Visible;
            ApplyEditingSize(true);
            ContentBox.IsReadOnly = true;
            BodyEditBox.Visibility = Visibility.Collapsed;
            UpdateEndOfTextShade();
            ContentBox.Visibility = Visibility.Visible;
            ContentBox.Cursor = WpfCursors.Arrow;
            ContentBox.BorderThickness = new Thickness(0);
            ContentBox.BorderBrush = WpfBrushes.Transparent;
            ContentBox.ToolTip = GetContentBoxTooltip();
        }

        TitleText.Visibility    = Visibility.Collapsed;
        TitleEditBox.Visibility = Visibility.Visible;
        // タイトルバーを隠していると入力欄ごと消えていて、見えない欄に
        // フォーカスだけが入ってしまう。タイトルを編集している間だけ出す。
        // 元に戻すのは、入力欄を閉じる側の ApplyTitleBarVisibility()。
        if (ViewModel.IsTitleBarHidden)
            TitleBar.Visibility = Visibility.Visible;
        UpdateControlsVisibility();
        TitleEditBox.Focus();
        Keyboard.Focus(TitleEditBox);
        TitleEditBox.SelectAll();
    }

    private void EditableControl_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is System.Windows.Controls.TextBox editor)
        {
            UndoButton.CommandTarget = editor;
            RedoButton.CommandTarget = editor;
        }
    }

    private void EnterViewModeCore()
    {
        if (!_isEditMode || _suppressViewMode) return;
        if (BodyEditBox.Visibility == Visibility.Visible && !TrySetNoteContent(BodyEditBox.Text))
            return;
        FlushPendingSave();
        FinishEditHistory();

        _displayState.EndEditing(ViewModel.IsFolded);
        EditingBadge.Visibility = Visibility.Collapsed;
        DoneEditingButton.Visibility = Visibility.Collapsed;
        ApplyEditingSize(false);
        ViewModel.SetForceOpaque(false);
        // ドキュメントを再構築してMarkdown表示とリンクを正しく復元する
        LoadContent(ViewModel.Content);
        ContentBox.IsReadOnly = true;
        BodyEditBox.Visibility = Visibility.Collapsed;
        UpdateEndOfTextShade();
        ApplyFoldedContentPresentation();
        ContentBox.Cursor = WpfCursors.Arrow;
        ContentBox.BorderThickness = new Thickness(0);
        ContentBox.BorderBrush = WpfBrushes.Transparent;
        ContentBox.ToolTip = GetContentBoxTooltip();
        TitleText.Visibility    = Visibility.Visible;
        TitleEditBox.Visibility = Visibility.Collapsed;
        ApplyTitleBarVisibility();   // タイトル編集のために出していた場合に戻す
        UpdateControlsVisibility();
        HideEditToolbar();
        Keyboard.ClearFocus();
        ReconcileScreenPlacement();
    }

    // リサイズ可否を切り替える。
    //
    // ResizeMode は XAML で CanResize 固定にしてある。実行時に切り替えると
    // Window テンプレートが再適用され ResizeGrip が作り直されてしまうため。
    // （CanResize ではグリップ自体がテンプレートに生成されない）
    //
    // 実際のリサイズ抑止は次の2つで行う:
    //   1. WindowChrome.ResizeBorderThickness = 0 … 当たり判定を消す
    //   2. Min/Max を現在値で固定           … 寸法変更そのものを封じる
    //
    // 閉じた表示（enabled=false）でも幅だけは変更できるようにしている。
    // 上下だけ 0 にして左右は残す。開いた表示の上下リサイズは許可し、
    // 上下枠のダブルクリックによる Windows 標準の縦方向最大化だけは
    // WndProc 側で抑止する。
    private void SetResizeEnabled(bool enabled)
    {
        var chrome = WindowChrome.GetWindowChrome(this);
        if (chrome != null)
        {
            if (chrome.IsFrozen)
            {
                chrome = (WindowChrome)chrome.Clone();
                WindowChrome.SetWindowChrome(this, chrome);
            }
            var resizeBorder = Settings.Layout.ResizeBorder;
            chrome.ResizeBorderThickness = enabled
                ? new Thickness(resizeBorder)
                : new Thickness(resizeBorder, 0, resizeBorder, 0);
        }

        MinWidth = Settings.Layout.UnfoldedMinWidth;
        MaxWidth = double.PositiveInfinity;

        if (enabled)
        {
            MinHeight = FoldedHeight;
            MaxHeight = double.PositiveInfinity;
        }
        else
        {
            // Release the old bounds before applying a different folded height.
            MinHeight = 0;
            MaxHeight = double.PositiveInfinity;
            var height = FoldedHeight;
            Height = height;
            MinHeight = height;
            MaxHeight = height;
        }
    }

    // 閉じた表示と編集モードの両方を考慮してステータスバーの表示を更新
    private void UpdateControlsVisibility()
    {
        IconButton.Visibility = ViewModel.Model.IsExternalContent
            ? Visibility.Collapsed
            : Visibility.Visible;

        if (_isEditMode && !ViewModel.IsFolded)
            ShowEditToolbar();
        else
            HideEditToolbar();
    }

    private bool ShouldKeepEditToolbarOpen()
        => _isContentContextMenuOpen ||
           RootBorder.IsMouseOver ||
           StatusBar.IsMouseOver ||
           (_colorPopup?.IsOpen ?? false) ||
           (_fontPopup?.IsOpen ?? false) ||
           (_iconPopup?.IsOpen ?? false);

    private void ShowEditToolbar()
    {
        if (!IsActive) { HideEditToolbar(); return; }
        if (!_isEditMode || ViewModel.IsFolded || _isContentContextMenuOpen || _isLinkEditDialogOpen) return;
        _toolbarHideTimer.Stop();
        UpdateEditToolbarPlacement();
        StatusBar.Background = ToolbarBackground;
        StatusBar.BorderBrush = PopupBorderBrush();
        StatusBar.SetValue(TextElement.ForegroundProperty, PopupForegroundBrush());
        EditToolbarPopup.IsOpen = true;
        foreach (var button in new[] { FontSmallerButton, FontLargerButton, TitleSmallerButton,
            TitleLargerButton, FontButton, IconButton, ColorButton, UndoButton, RedoButton })
            button.Foreground = PopupForegroundBrush();
        QueueFormatToolbarUpdate();
    }

    private void EditToolbarPopup_Opened(object? sender, EventArgs e)
    {
        StatusBar.Background = ToolbarBackground;
        StatusBar.BorderBrush = PopupBorderBrush();
        StatusBar.SetValue(TextElement.ForegroundProperty, PopupForegroundBrush());
        foreach (var button in new[] { FontSmallerButton, FontLargerButton, TitleSmallerButton,
            TitleLargerButton, FontButton, IconButton, ColorButton, UndoButton, RedoButton })
            button.Foreground = PopupForegroundBrush();
        SyncEditToolbarZOrder();
    }

    private void SyncEditToolbarZOrder()
    {
        SyncPopupZOrder(StatusBar);
        SyncPopupZOrder(FormatBar);
    }

    private void SyncPopupZOrder(Visual popupContent)
    {
        if (PresentationSource.FromVisual(popupContent) is not HwndSource source) return;
        // WPF Popup defaults to HWND_TOPMOST, independently of its owning note.
        SetWindowPos(source.Handle, new IntPtr(Topmost ? -1 : -2), 0, 0, 0, 0,
            SetWindowPosFlags.NoMove | SetWindowPosFlags.NoSize | SetWindowPosFlags.NoActivate);
    }

    private void UpdateEditToolbarPlacement()
    {
        EditToolbarPopup.HorizontalOffset = 0;
        EditToolbarPopup.PlacementTarget = RootBorder;
        EditToolbarPopup.CustomPopupPlacementCallback = PlaceEditToolbar;
        EditToolbarPopup.Placement = PlacementMode.Custom;
        // Changing an offset forces WPF to reposition an already open Popup.
        if (EditToolbarPopup.IsOpen)
            EditToolbarPopup.VerticalOffset = 0.01;
        EditToolbarPopup.VerticalOffset = 0;
    }

    private CustomPopupPlacement[] PlaceEditToolbar(System.Windows.Size popupSize, System.Windows.Size targetSize, System.Windows.Point offset)
    {
        const double Gap = 2;
        var origin = RootBorder.PointToScreen(new System.Windows.Point());
        var workArea = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
        var (dpiX, dpiY) = GetDpi();
        // WPF passes transformed (device pixel) sizes to this callback. Keep the
        // working area and returned positions in those same units.
        var left = workArea.Left - origin.X;
        var top = workArea.Top - origin.Y;
        var right = workArea.Right - origin.X;
        var bottom = workArea.Bottom - origin.Y;
        var x = Math.Clamp(4 * dpiX, left, Math.Max(left, right - popupSize.Width));
        var y = targetSize.Height + Gap * dpiY;
        if (y + popupSize.Height > bottom)
            y = -popupSize.Height - Gap * dpiY;
        // A maximized-height note may leave no space outside either edge.
        y = Math.Clamp(y, top, Math.Max(top, bottom - popupSize.Height));
        return [new CustomPopupPlacement(new System.Windows.Point(x, y), PopupPrimaryAxis.None)];
    }

    private void NoteSurface_SizeChanged(object sender, SizeChangedEventArgs e)
        => ApplyNoteSurfaceClip(e.NewSize);

    /// <summary>
    /// タイトル背景が外枠の丸みに重ならないよう、内側の輪郭で切り抜く。
    /// 本文だけの表示でも同じ輪郭を使う。
    /// </summary>
    private void ApplyNoteSurfaceClip(System.Windows.Size size)
    {
        var radius = Math.Max(0, NoteCornerRadius - RootBorder.BorderThickness.Left);
        var clip = new System.Windows.Media.RectangleGeometry(new Rect(size), radius, radius);
        clip.Freeze();
        NoteSurface.Clip = clip;
    }

    private void RootBorder_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyRootBorderClip(e.NewSize);

        if (EditToolbarPopup?.IsOpen == true)
            UpdateEditToolbarPlacement();
        if (FormatToolbarPopup?.IsOpen == true)
            QueueFormatToolbarUpdate();
    }

    /// <summary>
    /// Border.CornerRadius だけでは子要素の背景が角にはみ出すため、
    /// 表示領域全体をクリップする。ネイティブのリサイズ枠は変更しない。
    /// </summary>
    private void ApplyRootBorderClip(System.Windows.Size size)
    {
        var clip = new System.Windows.Media.RectangleGeometry(new Rect(size), NoteCornerRadius, NoteCornerRadius);
        clip.Freeze();
        RootBorder.Clip = clip;
    }

    // RootBorder.CornerRadius ではなく設定を直接読む。バインディングは
    // DataBind 優先度で後から反映されるので、最初の SizeChanged の時点では
    // まだ既定値（0）のことがあり、角が落ちないまま切り抜いてしまう。
    private double NoteCornerRadius => ViewModel.NoteCornerRadius.TopLeft;

    /// <summary>
    /// 丸みの設定を変えても大きさは変わらないので SizeChanged は飛ばない。
    /// 設定を読み直したときは、切り抜きだけここで引き直す。
    /// </summary>
    private void RefreshCornerClips()
    {
        // 生成中はまだ大きさが決まっていない。最初の切り抜きは SizeChanged に任せる。
        if (_isInitializing) return;
        UpdateLayout();
        ApplyRootBorderClip(new System.Windows.Size(RootBorder.ActualWidth, RootBorder.ActualHeight));
        ApplyNoteSurfaceClip(new System.Windows.Size(NoteSurface.ActualWidth, NoteSurface.ActualHeight));
    }

    private void HideEditToolbar()
    {
        _toolbarHideTimer.Stop();
        EditToolbarPopup.IsOpen = false;
        HideFormatToolbar();
    }

    private void Window_Activated(object? sender, EventArgs e)
    {
        // 触った付箋を覚えてもらう。直後に走る重なり順の並べ直しで、
        // せっかく前に出たこの付箋を奥へ送り返さないようにするため。
        _host?.NoteTouched(this);
        WakeExternalContentMonitor();
        if (EditToolbarPopup != null) ShowEditToolbar();
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        ClosePickerPopups();
        SetTemporaryRaise(false);
        HideEditToolbar();
    }

    private void ScheduleHideEditToolbar()
    {
        if (_isEditMode && !ViewModel.IsFolded)
            return;

        _toolbarHideTimer.Stop();
        _toolbarHideTimer.Start();
    }

    private void UpdateTitleBarButtonsVisibility()
    {
        var visible = _titleBarButtonsReady && TitleBar.IsMouseOver;
        Motion.SetVisible(AddNoteButton, visible);
        Motion.SetVisible(PinButton, visible);
        Motion.SetVisible(FoldButton, visible && Settings.ShowFoldButton);
        // ShowFoldButton はタイトルバーの折りたたみボタンを出すかどうかの設定。
        // タイトルバーを隠しているとそのボタン自体が無く、これを従うと畳む手段が
        // ダブルクリックだけになって見つけられないので、こちらは常に出す。
        OverlayFoldButton.Visibility = Visibility.Visible;
        UpdateTitleBarOverlayVisibility();
    }

    /// <summary>
    /// タイトルバーを隠しているときだけ、右上のオーバーレイをホバー中に出す。
    /// オーバーレイは RootBorder の中にあるので、そこへマウスを移しても
    /// RootBorder の MouseLeave は起きず、ちらつかない。
    /// </summary>
    /// <summary>常時表示のタイトルバーを出すかどうかを反映する。</summary>
    private void ApplyTitleBarVisibility()
        => TitleBar.Visibility = ViewModel.TitleBarVisibility;

    private void UpdateTitleBarOverlayVisibility()
    {
        var active = _hoverButtonsReady && (IsMouseOver || _isDragging);
        // タイトルバーが無いとアイコンが唯一の付箋の見分けになるので、
        // 畳んでいるかどうかにかかわらず出しておく。
        // アイコン未設定の付箋で空の帯だけが浮くのは避ける。
        var showIconAlone = !string.IsNullOrEmpty(ViewModel.Icon);

        // アイコンは出したままで、ボタンと枠だけがフェードする。アイコンが無ければ帯ごと。
        // タイトルバーを出した直後は、同じボタンが2組見えないようにすぐ消す。
        Motion.SetVisible(TitleBarOverlay, ViewModel.IsTitleBarHidden && (active || showIconAlone),
            animate: ViewModel.IsTitleBarHidden);
        Motion.SetVisible(TitleBarOverlayActions, active);
        Motion.SetVisible(TitleBarOverlayBackdrop, active);
        // アイコンがある付箋はそれ自体がつかみ代になるので、持ち手は要らない。
        OverlayMoveHandle.Visibility = string.IsNullOrEmpty(ViewModel.Icon)
            ? Visibility.Visible
            : Visibility.Collapsed;
        ApplyTitleBarOverlayVerticalPlacement();
        UpdateTitleBarOverlayOffset();
    }

    /// <summary>XAML で TitleBarOverlay に付けている右余白と上余白（開いた付箋のとき）。</summary>
    private const double TitleBarOverlayRightMargin = 4;
    private const double TitleBarOverlayTopMargin = 4;

    /// <summary>確定ボタンの直径と、付箋の角からの距離。XAML の Width/Height/Margin と合わせる。</summary>
    private const double DoneButtonSize = 36;
    private const double DoneButtonInset = 10;

    /// <summary>
    /// 編集中、最終行の下に空ける帯。確定ボタンの上端より上で本文が終わるように、
    /// ボタンの高さと角からの距離に少しの隙間を足した高さにする。
    /// </summary>
    private const double EditorBottomReserve = DoneButtonSize + DoneButtonInset + 4;

    private void BodyEditBox_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateEditorBottomReserve();
        UpdateTitleBarOverlayOffset();
        UpdateEndOfTextShade();
    }

    /// <summary>
    /// 編集中に、本文の終わりから下を少し濃くして、どこまでが文章かを見せる。
    /// 最終行の下端は TextBox に教えてもらうので、折り返し・スクロール・字の大きさが
    /// 変わってもそのまま付いてくる。
    /// </summary>
    private void UpdateEndOfTextShade()
    {
        var top = IsBodyEditing() ? EndOfTextShadeTop(BodyEditBox) : null;
        if (top == null)
        {
            EndOfTextShade.Visibility = Visibility.Collapsed;
            return;
        }

        EndOfTextShade.Margin = new Thickness(0, top.Value, 0, 0);
        EndOfTextShade.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// 帯の上端。本文の最終行の下端（BodyEditBox の座標）を返す。本文が下まで
    /// 埋まっていて空きが無いときは null で、帯を出さない。
    /// </summary>
    internal static double? EndOfTextShadeTop(System.Windows.Controls.TextBox box)
    {
        if (box.ActualHeight <= 0) return null;

        var end = box.GetRectFromCharacterIndex(box.Text.Length, true);
        if (end.IsEmpty || double.IsInfinity(end.Bottom) || double.IsNaN(end.Bottom)) return null;
        if (end.Bottom >= box.ActualHeight) return null;
        // 本文の終わりより上までスクロールしている間は、見えているところが丸ごと
        // 本文の外なので上端から塗る。
        return Math.Max(0, end.Bottom);
    }

    /// <summary>
    /// 帯の位置合わせを、いまの入力が片付いてからにする。編集に入った直後や
    /// 字の大きさを変えた直後は、まだ本文の行が組み上がっていないため。
    /// </summary>
    private void QueueEndOfTextShadeUpdate()
        => Dispatcher.BeginInvoke(new Action(UpdateEndOfTextShade), System.Windows.Threading.DispatcherPriority.Background);

    /// <summary>
    /// 最終行の下に帯を空ける。空けないと、最終行は「編集中」や確定ボタンの
    /// 下に隠れてクリックしにくい。ただし小さな付箋では帯のぶん本文の欄が潰れて
    /// 編集できなくなるので、最低でも3行ぶんの高さは本文に残す。
    /// </summary>
    private void UpdateEditorBottomReserve()
    {
        var keep = ViewModel.FontSize * 1.5 * 3
                   + ViewModel.NoteTextPadding.Top
                   + BodyEditBox.BorderThickness.Top * 2;
        ViewModel.SetEditorBottomReserve(Math.Clamp(BodyEditBox.ActualHeight - keep, 0, EditorBottomReserve));
    }

    /// <summary>
    /// 縦スクロールバーが出ている間は、その幅ぶんオーバーレイを左へ寄せる。
    /// どちらも本文の右上にあるので、そのままだとアイコンがつまみに重なる。
    /// </summary>
    private void UpdateTitleBarOverlayOffset()
    {
        var scrollViewer = FindVisualChild<ScrollViewer>(IsBodyEditing() ? (DependencyObject)BodyEditBox : ContentBox);
        var barHeight = 0.0;
        if (scrollViewer?.ComputedHorizontalScrollBarVisibility == Visibility.Visible)
        {
            var bar = scrollViewer.Template.FindName("PART_HorizontalScrollBar", scrollViewer) as System.Windows.Controls.Primitives.ScrollBar;
            barHeight = bar?.ActualHeight > 0 ? bar.ActualHeight : SystemParameters.HorizontalScrollBarHeight;
        }
        var badgeMargin = EditingBadge.Margin;
        var bottom = 6 + barHeight;
        if (Math.Abs(badgeMargin.Bottom - bottom) >= 0.5)
            EditingBadge.Margin = new Thickness(badgeMargin.Left, badgeMargin.Top, badgeMargin.Right, bottom);

        var barWidth = !ViewModel.IsFolded && scrollViewer?.IsVisible == true &&
            scrollViewer.ComputedVerticalScrollBarVisibility == Visibility.Visible
            ? SystemParameters.VerticalScrollBarWidth
            : 0;

        // 確定ボタンも本文の隅にあるので、スクロールバーが出ている間はそのぶん
        // 内側へ寄せる（つまみに重ならないように）。空けた帯は本文の領域だけを
        // 縮めるもので、スクロールバーは付箋の縁に残る。
        var doneMargin = DoneEditingButton.Margin;
        var doneBottom = DoneButtonInset + barHeight;
        var doneRight = DoneButtonInset + barWidth;
        if (Math.Abs(doneMargin.Bottom - doneBottom) >= 0.5 || Math.Abs(doneMargin.Right - doneRight) >= 0.5)
            DoneEditingButton.Margin = new Thickness(doneMargin.Left, doneMargin.Top, doneRight, doneBottom);

        var margin = TitleBarOverlay.Margin;
        var right = TitleBarOverlayRightMargin + barWidth;
        if (Math.Abs(margin.Right - right) < 0.5)
            return;

        TitleBarOverlay.Margin = new Thickness(margin.Left, margin.Top, right, margin.Bottom);
    }

    /// <summary>
    /// スクロールバーは本文の量やウィンドウの大きさで出入りするので、
    /// そのたびにオーバーレイの位置を合わせ直す。
    /// </summary>
    private void Content_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        UpdateTitleBarOverlayOffset();
        UpdateEndOfTextShade();
        if (FormatToolbarPopup?.IsOpen == true)
            QueueFormatToolbarUpdate();
    }

    private void KeepInsideWorkArea(double targetWidth, double targetHeight)
    {
        var screen = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle);
        var (dpiX, dpiY) = GetDpi();
        double workBottom = screen.WorkingArea.Bottom / dpiY;
        double workTop    = screen.WorkingArea.Top    / dpiY;
        double workRight  = screen.WorkingArea.Right  / dpiX;
        double workLeft   = screen.WorkingArea.Left   / dpiX;

        if (Top + targetHeight > workBottom)
            Top = Math.Max(workTop, workBottom - targetHeight);
        if (Top < workTop)
            Top = workTop;
        if (Left + targetWidth > workRight)
            Left = Math.Max(workLeft, workRight - targetWidth);
        if (Left < workLeft)
            Left = workLeft;
    }

    // View モード: クリックでリンクを直接開く / 非リンクならEdit モードへ
    // Edit モード: Ctrl+クリックでリンクを開く
    /// <summary>
    /// タイトルバーを隠して畳んでいるときの本文は、1行目を装飾なしで見せている
    /// だけの「見出し」で、編集も選択もする場所ではない。一方そのままだと掴む所が
    /// アイコン脇の数十pxしか無い。この状態の本文はタイトルバーそのものとして扱い、
    /// 移動も折りたたみ切り替えも、タイトルバーと同じ操作・同じ設定
    /// （シングル/ダブルクリック）で行えるようにする。
    /// </summary>
    private bool BodyActsAsTitleBar
        => !_isEditMode && ViewModel.IsFolded && ViewModel.IsTitleBarHidden;

    private void ContentBox_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_isEditMode && IsDescendantOfType<WpfCheckBox>(e.OriginalSource as DependencyObject))
            return;

        var target = GetHyperlinkAt(e.GetPosition(ContentBox));

        if (_isEditMode && ContentBox.IsReadOnly && !ViewModel.IsFolded)
        {
            EnterEditMode();
            return;
        }

        if (!_isEditMode)
        {
            if (target != null)
            {
                OpenTarget(target);
                e.Handled = true;
                return;
            }

            // 置いたファイルの札は、リンクと同じくシングルクリックで開く。
            // 編集モードに入るのがダブルクリックなので、札もそれに合わせると
            // 開くより先に編集が始まってしまう。二度目の押下は握り潰す
            // （同じ札を二重に開かず、編集モードにも入らない）。
            if (TryGetFileChipAt(e.OriginalSource, out var chip))
            {
                e.Handled = true;
                if (e.ClickCount == 1)
                    OpenDroppedFile(chip.Path, chip.IsFolder);
                return;
            }

            // シングルクリックでは編集モードに入らない。誤って文字を
            // 選択しただけで編集が始まるのを避けるため、ダブルクリックを要求する。
            if (e.ClickCount == 1 && IsDescendantOfType<WpfImage>(e.OriginalSource as DependencyObject))
            {
                // Do not move the RichTextBox caret to the start of a tall image.
                e.Handled = true;
                return;
            }
            if (e.ClickCount == 2)
                EnterEditMode();
        }
        else if (target != null && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            OpenTarget(target);
            e.Handled = true;
        }
    }

    private void ContentBox_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        // 本文がスクロールしないときはここで抜けるので、先に拾っておく。
        CaptureContextMenuImage(e.OriginalSource);
        CaptureContextMenuFileChip(e.OriginalSource);
        CaptureContextMenuLink(e.OriginalSource, e.GetPosition(ContentBox));

        var scrollViewer = FindVisualChild<ScrollViewer>(ContentBox);
        if (scrollViewer == null ||
            scrollViewer.ScrollableWidth <= 0 && scrollViewer.ScrollableHeight <= 0)
        {
            return;
        }

        _isPaneScrollDragPending = true;
        _paneScrollStartPoint = e.GetPosition(ContentBox);
        _paneScrollStartHorizontalOffset = scrollViewer.HorizontalOffset;
        _paneScrollStartVerticalOffset = scrollViewer.VerticalOffset;
    }

    private void ContentBox_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isPaneScrollDragging)
        {
            _isPaneScrollDragPending = false;
            return;
        }

        EndPaneScrollDrag();
        e.Handled = true;
    }

    // View モードでハイパーリンク上にカーソルが来たら Hand に切り替え
    private void ContentBox_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_isPaneScrollDragging)
        {
            UpdatePaneScrollDrag(e.GetPosition(ContentBox));
            e.Handled = true;
            return;
        }

        if (_isPaneScrollDragPending && e.RightButton == MouseButtonState.Pressed)
        {
            var current = e.GetPosition(ContentBox);
            if (Math.Abs(current.X - _paneScrollStartPoint.X) >= SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(current.Y - _paneScrollStartPoint.Y) >= SystemParameters.MinimumVerticalDragDistance)
            {
                BeginPaneScrollDrag(_paneScrollStartPoint);
                UpdatePaneScrollDrag(current);
                e.Handled = true;
                return;
            }
        }
        else
        {
            _isPaneScrollDragPending = false;
        }

        if (_isEditMode) return;
        var target = GetHyperlinkAt(e.GetPosition(ContentBox));
        // 畳んだ1行表示でも通常の矢印のままにする。掴んで動かせる状態ではあるが、
        // 本文の上に十字カーソルが出ると付箋の見た目を損なうため。
        ContentBox.Cursor = target != null ? WpfCursors.Hand : WpfCursors.Arrow;
    }

    /// <summary>
    private void ContentBox_LostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e)
        => EndPaneScrollDrag();

    private void ContentBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        // フォーカスが外れても編集モードは維持する。本文の確定は明示操作で行う。
    }

    private void BodyEditBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        // フォーカスが外れても編集モードは維持する。本文の確定は明示操作で行う。
    }

    private void TitleEditBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_suppressViewMode) return;
        if (IsDescendantOf(e.NewFocus as DependencyObject, StatusBar)) return;
        if (IsDescendantOf(e.NewFocus as DependencyObject, ContentBox))
        {
            if (!ViewModel.IsFolded)
                EnterEditMode();
            return;
        }
        if (IsDescendantOf(e.NewFocus as DependencyObject, BodyEditBox))
            return;
        // フォーカスが外れても編集モードは維持する。タイトルの確定は明示操作で行う。
    }

    private static bool IsDescendantOf(DependencyObject? child, DependencyObject? ancestor)
    {
        while (child != null)
        {
            if (child == ancestor) return true;
            child = GetParentObject(child);
        }
        return false;
    }

    private static bool IsDescendantOfType<T>(DependencyObject? child)
        where T : DependencyObject
    {
        while (child != null)
        {
            if (child is T) return true;
            child = GetParentObject(child);
        }
        return false;
    }

    private static DependencyObject? GetParentObject(DependencyObject child)
    {
        if (child is Visual or System.Windows.Media.Media3D.Visual3D)
            return VisualTreeHelper.GetParent(child);

        if (child is FrameworkContentElement fce)
            return fce.Parent;

        return LogicalTreeHelper.GetParent(child);
    }

    private void ContentBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter &&
            (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control &&
            _isEditMode)
        {
            EnterViewMode();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Z &&
            (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control &&
            TryUndoLastContentChange(sender))
        {
            e.Handled = true;
            return;
        }

        if (sender == BodyEditBox &&
            e.Key == Key.V &&
            (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            PasteFromClipboard();
            e.Handled = true;
            return;
        }

        if (sender == BodyEditBox && e.Key == Key.Enter &&
            Keyboard.Modifiers == ModifierKeys.None &&
            BodyEditBox.SelectionLength == 0 &&
            !IsContentReadOnly() &&
            MarkdownIndentation.ContinueList(BodyEditBox.Text, BodyEditBox.CaretIndex, Environment.NewLine) is { } listEdit)
        {
            BodyEditBox.Select(listEdit.Start, listEdit.Length);
            BodyEditBox.SelectedText = listEdit.Replacement;
            BodyEditBox.Select(listEdit.SelectionStart, listEdit.SelectionLength);
            e.Handled = true;
            return;
        }

        if (sender == BodyEditBox && e.Key == Key.Tab &&
            (Keyboard.Modifiers & ~ModifierKeys.Shift) == ModifierKeys.None &&
            !IsContentReadOnly())
        {
            var outdent = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
            var edit = outdent
                ? MarkdownIndentation.Outdent(BodyEditBox.Text, BodyEditBox.SelectionStart, BodyEditBox.SelectionLength)
                : MarkdownIndentation.Indent(BodyEditBox.Text, BodyEditBox.SelectionStart, BodyEditBox.SelectionLength);
            if (edit is { } change)
            {
                // 選択を置き換える形にすると、元に戻す（Ctrl+Z）1回で戻せる。
                BodyEditBox.Select(change.Start, change.Length);
                BodyEditBox.SelectedText = change.Replacement;
                BodyEditBox.Select(change.SelectionStart, change.SelectionLength);
            }
            // Shift+Tab は戻すものが無くても、フォーカスを前の欄へ移さない。
            e.Handled = outdent || edit != null;
            if (e.Handled) return;
        }

        if (sender == TitleEditBox && e.Key == Key.Enter && _isEditMode)
        {
            TitleEditBox.GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
            RequestSave();
            FlushPendingSave();
            EnterViewMode();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && _isEditMode)
        {
            EnterViewMode();
            e.Handled = true;
        }
    }

    private bool TryUndoLastContentChange(object sender)
    {
        if (sender == BodyEditBox && BodyEditBox.CanUndo)
            return false;
        if (sender == TitleEditBox && TitleEditBox.CanUndo)
            return false;
        if (_contentUndoStack.Count == 0)
            return false;

        var entry = _contentUndoStack.Peek();
        if (!string.Equals(ViewModel.Content, entry.After, StringComparison.Ordinal))
            return false;

        _contentUndoStack.Pop();
        ViewModel.Content = entry.Before;
        RequestSave();
        if (IsBodyEditing())
        {
            BodyEditBox.Text = entry.Before;
            BodyEditBox.Select(BodyEditBox.Text.Length, 0);
        }
        else
        {
            LoadContent(ViewModel.Content);
            ContentBox.Focus();
        }
        return true;
    }

    // テキストポインタを辿りハイパーリンクを探す（ヒットテストのコア）
    private string? GetHyperlinkAt(System.Windows.Point pt)
    {
        var tp = ContentBox.GetPositionFromPoint(pt, snapToText: false);
        if (tp == null) return null;
        var el = tp.Parent as TextElement;
        while (el != null)
        {
            if (el is Hyperlink h && h.Tag is string t) return t;
            el = el.Parent as TextElement;
        }
        return null;
    }

    // ─── テキスト変更 ────────────────────────────────────────────

    private void ContentBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressTextChange) return;
        if (_isTaskCheckboxUpdatePending) return;
        if (!_isEditMode || ContentBox.IsReadOnly) return;
        try
        {
            if (!TrySetNoteContent(GetPlainText()))
                LoadPlainContent(ViewModel.Content);
        }
        catch (Exception ex)
        {
            ErrorReporter.ReportNonFatal("Content text changed", ex);
        }
    }

    private void BodyEditBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressTextChange) return;
        if (!_isEditMode || BodyEditBox.Visibility != Visibility.Visible) return;

        if (!TrySetNoteContent(BodyEditBox.Text))
            RevertBodyEditBoxToCurrentContent();
        UpdateEndOfTextShade();
    }

    private bool TrySetNoteContent(string text)
    {
        var normalized = NormalizeLineEndings(text);
        if (!CanAcceptNoteContent(normalized))
        {
            ShowSizeOverlay(string.Format(
                LocalizationService.T("NoteContentTooLarge"),
                FormatByteSize(Settings.MaxNoteContentBytes)));
            return false;
        }

        KeepHistoryBeforeChange(normalized);
        ViewModel.Content = normalized;
        RequestSave();
        return true;
    }

    private bool CanAcceptNoteContent(string text)
    {
        var nextBytes = Encoding.UTF8.GetByteCount(NormalizeLineEndings(text));
        if (nextBytes <= Settings.MaxNoteContentBytes)
            return true;

        var currentBytes = Encoding.UTF8.GetByteCount(NormalizeLineEndings(ViewModel.Content));
        return currentBytes > Settings.MaxNoteContentBytes && nextBytes <= currentBytes;
    }

    private void RevertBodyEditBoxToCurrentContent()
    {
        var caret = Math.Min(BodyEditBox.SelectionStart, ViewModel.Content.Length);
        _suppressTextChange = true;
        try
        {
            BodyEditBox.Text = ViewModel.Content;
            BodyEditBox.Select(caret, 0);
        }
        finally
        {
            _suppressTextChange = false;
        }
    }

    internal static string FormatByteSize(int bytes)
    {
        if (bytes >= 1024 * 1024)
            return FormattableString.Invariant($"{bytes / 1024.0 / 1024.0:0.#} MB");
        if (bytes >= 1024)
            return FormattableString.Invariant($"{bytes / 1024.0:0.#} KB");
        return FormattableString.Invariant($"{bytes} B");
    }

    // Title 自体の値は TwoWay バインディングが更新するので、ここでは保存の予約だけ行う
    private void TitleEditBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsContentReadOnly())
            RequestSave();
    }

}
