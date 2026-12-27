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
    // 非アクティブな開いた付箋を最初にクリックしたときは、まず前面化だけを行う。
    // 同じマウス操作を折りたたみクリックとしても処理すると、裏にあった付箋を
    // 確認しただけで畳まれてしまう。畳んだ付箋は1回のクリックで開く。
    private bool _mouseActivating;
    private bool _suppressTitleAction;
    private bool _titleClickFocusesEditor;

    // ─── ドラッグ & スナップ ─────────────────────────────────────
    //
    // タイトルバーは「動かさなければクリック、動かせばドラッグ」で
    // 意味が変わる。押した瞬間はまだどちらか分からないので、
    // MouseMove でしきい値を超えて初めてドラッグ確定として扱い、
    // 超えなければ MouseUp 時点で閉じた表示/開いた表示を切り替える。
    //   クリックまたはダブルクリック → 閉じた表示/開いた表示（設定で選択）
    //   ドラッグ → ウィンドウ移動（従来どおり）

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DiagnosticTrace.Enabled) Trace($"TitleBar down via={(sender as FrameworkElement)?.Name} clicks={e.ClickCount} suppress={_suppressTitleAction} source={e.OriginalSource?.GetType().Name}");
        // タイトル編集欄をクリックしたときは、キャレット配置をそのまま
        // TextBox に任せる。ドラッグ開始・畳み判定もスキップし、
        // ウィンドウが動いたり編集欄が閉じたりしないようにする。
        if (_isEditMode && e.OriginalSource is DependencyObject src && IsDescendantOf(src, TitleEditBox))
            return;

        // 編集中、入力欄の外でタイトルバーの地の所（ボタンの間など）を押したとき。
        // 動かせば移動、動かさなければ入力欄へのフォーカス（畳みはしない。
        // 編集中に押して畳まれると驚く）。入力欄そのものは列いっぱいに広げて
        // あるので、タイトルの文字の上と右は上の return で文字の選択になる。
        _titleClickFocusesEditor = _isEditMode &&
            TitleEditBox.Visibility == Visibility.Visible &&
            ReferenceEquals(sender, TitleBar) &&
            ReferenceEquals(e.OriginalSource, TitleBar);

        if (!_titleClickFocusesEditor && ShouldToggleViewOnMouseDown(e.ClickCount))
        {
            _isDragging = false;
            _dragMoved = false;
            _dragSeparatesFoldedPosition = false;
            // ダブルクリックの1回目でキャプチャを取っているので、ここで返す前に
            // 返しておく。持ったままにすると以降のマウス操作が全部この要素へ
            // 流れ続け、他の場所を押しても掴めず、近い位置の連打が
            // ダブルクリック扱いになって勝手に開閉してしまう。
            ((UIElement)sender).ReleaseMouseCapture();
            e.Handled = true;
            ToggleFoldFromTitleBar();
            return;
        }

        _isDragging      = true;
        _dragMoved       = false;
        _dragSeparatesFoldedPosition = IsControlPressed();
        var (dpiX, dpiY) = GetDpi();
        var cur = System.Windows.Forms.Cursor.Position;
        _dragOffsetX     = cur.X / dpiX - Left;
        _dragOffsetY     = cur.Y / dpiY - Top;
        _dragStartCursor = cur;
        ((UIElement)sender).CaptureMouse();
    }

    private void TitleBar_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging) return;
        var cur = System.Windows.Forms.Cursor.Position;
        _dragSeparatesFoldedPosition |= IsControlPressed();

        if (!_dragMoved)
        {
            if (Math.Abs(cur.X - _dragStartCursor.X) < Settings.Interaction.ClickDragThresholdPx &&
                Math.Abs(cur.Y - _dragStartCursor.Y) < Settings.Interaction.ClickDragThresholdPx)
                return; // まだクリックの範囲内。ドラッグ確定まで動かさない
            _dragMoved = true;
            _titlePreviewTimer.Stop();
            TitlePreviewPopup.IsOpen = false;
            ShowDragMoveOverlay();
        }

        var (dpiX, dpiY) = GetDpi();
        Left = cur.X / dpiX - _dragOffsetX;
        Top  = cur.Y / dpiY - _dragOffsetY;
        SnapToAll();
        ShowDragMoveOverlay();
    }

    private void TitleBar_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (DiagnosticTrace.Enabled) Trace($"TitleBar up via={(sender as FrameworkElement)?.Name} clicks={e.ClickCount} dragging={_isDragging} moved={_dragMoved} suppress={_suppressTitleAction}");
        // ドラッグ扱いでなかった場合も含め、キャプチャは必ず手放す。
        ((UIElement)sender).ReleaseMouseCapture();
        if (!_isDragging) return;
        _isDragging = false;

        if (_dragMoved)
        {
            // 自分で置き直したのだから、今のモニタ構成での位置として覚えてよい。
            AdoptCurrentLayoutAsHome();
            SaveCurrentPositionToModel();
            RequestSave();
            _dragSeparatesFoldedPosition = false;
            return;
        }

        _dragSeparatesFoldedPosition = false;
        if (_titleClickFocusesEditor)
        {
            _titleClickFocusesEditor = false;
            FocusTitleEditBoxAtEnd();
            return;
        }
        if (ShouldToggleViewOnMouseUp(e.ClickCount))
            ToggleFoldFromTitleBar();
    }

    /// <summary>
    /// タイトルバーを押して開閉する。畳むと幅が縮み、右端のボタンが押した場所へ寄ってくるので、
    /// 畳んだときはボタンをいったん消し、乗せたときと同じだけ待ってから出し直す。
    /// </summary>
    private void ToggleFoldFromTitleBar()
    {
        ToggleFold();
        if (ViewModel.IsFolded && !ViewModel.IsTitleBarHidden)
            ScheduleTitleBarButtons();
    }

    private void FocusTitleEditBoxAtEnd()
    {
        if (!_isEditMode || TitleEditBox.Visibility != Visibility.Visible) return;
        TitleEditBox.Focus();
        Keyboard.Focus(TitleEditBox);
        TitleEditBox.Select(TitleEditBox.Text.Length, 0);
    }

    // 続けて押すと回数は3、4と増える。2回ごとに切り替えないと、畳んだ直後の
    // ダブルクリックが3回目で開き、4回目でまた閉じてしまう。
    private bool ShouldToggleViewOnMouseDown(int clickCount)
        => !_suppressTitleAction && Settings.DoubleClickToToggleView && clickCount >= 2 && clickCount % 2 == 0;

    private bool ShouldToggleViewOnMouseUp(int clickCount)
        => !_suppressTitleAction && !Settings.DoubleClickToToggleView && clickCount == 1;

    private void TitleBar_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control)
            return;

        e.Handled = true;
        var delta = e.Delta > 0 ? 1 : -1;
        SetTitleFontSize(ViewModel.TitleFontSize + delta);
    }

    private void TitleBar_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        ScheduleTitleBarButtons();
        ScheduleTitlePreview();
    }

    private void TitleBar_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _titleBarButtonTimer.Stop();
        _titleBarButtonsReady = false;
        UpdateTitleBarButtonsVisibility();
        _titlePreviewTimer.Stop();
        TitlePreviewPopup.IsOpen = false;
    }

    private void ScheduleTitlePreview()
    {
        _titlePreviewTimer.Stop();
        TitlePreviewPopup.IsOpen = false;
        // タイトルバーを隠しているときは畳むと本文の1行目がその代わりになるので、
        // TitleBar 自体ではなくウィンドウ全体のホバーで判定する。
        if (Settings.ShowTitlePreviewTooltip &&
            ViewModel.IsFolded && !_isEditMode &&
            !string.IsNullOrWhiteSpace(ViewModel.Content) && IsMouseOver)
            _titlePreviewTimer.Start();
    }

    private void UpdateTitlePreviewVisibility()
    {
        TitlePreviewPopup.IsOpen = Settings.ShowTitlePreviewTooltip &&
            ViewModel.IsFolded &&
            !_isEditMode &&
            !string.IsNullOrWhiteSpace(ViewModel.Content) &&
            IsMouseOver;
    }

    // 畳んだタイトルバー無しの本文を掴んで動かす経路。
    //
    // ContentBox 側の PreviewMouseLeftButtonDown で受けると、RichTextBox の
    // クラスハンドラ（テキスト選択）が先に走ってマウスキャプチャを持って
    // いってしまい、こちらのキャプチャが即座に外れてドラッグが始まらない。
    // トンネリングは親から子へ流れるので、親の RootBorder で先に捕まえて
    // Handled にすれば、そもそも RichTextBox まで届かない。
    // ここで受け持つのは本文から始めたドラッグだけ。タイトルバーのドラッグは
    // TitleBar 自身がキャプチャを持っているので、こちらが横取りして
    // Handled にすると、あちらがキャプチャを手放せなくなる（そのまま握られると
    // 以降の右クリックまで TitleBar へ流れ、コンテキストメニューが出なくなる）。
    private bool _isDraggingBody;

    private void RootBorder_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!BodyActsAsTitleBar) return;
        if (e.OriginalSource is not DependencyObject source ||
            (!IsDescendantOf(source, ContentBox) && !IsDescendantOf(source, FoldedPreviewHost))) return;

        TitleBar_MouseLeftButtonDown(RootBorder, e);
        // 折りたたみ切り替えの経路を通ったときはドラッグにならない。
        _isDraggingBody = _isDragging;
        e.Handled = true;
    }

    private void RootBorder_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDraggingBody) return;
        _isDraggingBody = false;
        TitleBar_MouseLeftButtonUp(RootBorder, e);
        e.Handled = true;
    }

    private void RootBorder_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDraggingBody) return;
        TitleBar_MouseMove(RootBorder, e);
        e.Handled = true;
    }

    private void RootBorder_LostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e)
    {
        // キャプチャを外されたまま _isDragging が残ると、次に触れただけで動く。
        if (!_isDraggingBody) return;
        _isDraggingBody = false;
        _isDragging = false;
        _dragMoved = false;
        _dragSeparatesFoldedPosition = false;
    }

    // タイトルバーを隠していると、掴んで動かせる場所が本文しかない
    // （しかも畳んでいるときだけ）。左の帯もタイトルバーと同じ持ち手にする。
    // 帯の下に敷いた透明な板が受け取り、処理はタイトルバーへそのまま渡す。
    private void SpineHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        TitleBar_MouseLeftButtonDown(sender, e);
        // 折りたたみ切り替えの経路を通ったときはドラッグにならない。
        _isDraggingSpine = _isDragging;
        e.Handled = true;
    }

    private void SpineHandle_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDraggingSpine) return;
        TitleBar_MouseMove(sender, e);
        e.Handled = true;
    }

    // 先に降ろしておく。TitleBar_MouseLeftButtonUp がキャプチャを返した時点で
    // LostMouseCapture が同期的に飛び、位置を保存する前に _isDragging を
    // 落とされてしまうため。
    private void SpineHandle_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _isDraggingSpine = false;
        TitleBar_MouseLeftButtonUp(sender, e);
        e.Handled = true;
    }

    private void SpineHandle_LostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e)
    {
        // キャプチャを外されたまま _isDragging が残ると、次に触れただけで動く。
        if (!_isDraggingSpine) return;
        _isDraggingSpine = false;
        _isDragging = false;
        _dragMoved = false;
        _dragSeparatesFoldedPosition = false;
    }

    // 活性化だけでは足りない。すでに入力先になっている付箋を押しても
    // Activated は飛ばないので、奥に沈んだままクリックだけが通ってしまう。
    private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        // WM_MOUSEACTIVATE precedes WPF Activated and PreviewMouseDown. By the
        // time this handler runs IsActive alone no longer identifies that click.
        if (DiagnosticTrace.Enabled) Trace($"PreviewMouseDown {e.ChangedButton} clicks={e.ClickCount} mouseActivating={_mouseActivating} source={e.OriginalSource?.GetType().Name}");
        if (e.ChangedButton == MouseButton.Left)
        {
            // 畳んだ付箋は開くために触るものなので、前面化と同じクリックで開く。
            // 抑えるのは開いた付箋だけ（裏から前に出すつもりのクリックで畳まない）。
            _suppressTitleAction = (_mouseActivating || !IsActive) && !ViewModel.IsFolded;
            _mouseActivating = false;
        }
        App.Current?.NoteTouched(this);
    }

    private void RootBorder_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        ViewModel.SetHovered(true);
        WakeExternalContentMonitor();
        ShowEditToolbar();
        ScheduleHoverButtons();
        ScheduleTitlePreview();
    }

    private void RootBorder_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        ViewModel.SetHovered(false);
        ScheduleHideEditToolbar();
        _hoverButtonTimer.Stop();
        // ドラッグ中に消すと、掴んでいる要素ごと消えてキャプチャが外れる。
        if (!_isDragging) _hoverButtonsReady = false;
        UpdateTitleBarOverlayVisibility();
        _titlePreviewTimer.Stop();
        TitlePreviewPopup.IsOpen = false;
    }

    /// <summary>
    /// ホバーボタンは少し待ってから出す。乗せた瞬間に出すと、付箋を掴もうとした
    /// 場所に割り込み、移動のつもりのクリックでボタンを押してしまう。
    /// </summary>
    private void ScheduleHoverButtons()
    {
        _hoverButtonTimer.Stop();
        var delay = Settings.Timings.HoverButtonDelayMs;
        if (!_isDragging) _hoverButtonsReady = delay <= 0;
        if (!_hoverButtonsReady)
        {
            _hoverButtonTimer.Interval = TimeSpan.FromMilliseconds(delay);
            _hoverButtonTimer.Start();
        }
        UpdateTitleBarOverlayVisibility();
    }

    private void HoverButtonTimerElapsed()
    {
        // 掴んで動かしている最中は出さず、離してからもう一度待つ。
        if (_isDragging || Mouse.LeftButton == MouseButtonState.Pressed) return;
        _hoverButtonTimer.Stop();
        _hoverButtonsReady = true;
        UpdateTitleBarOverlayVisibility();
    }

    /// <summary>
    /// タイトルバーのボタンも同じだけ待つ。付箋全体ではなくタイトルバーに乗せた
    /// 時点から数え、本文に置いていたマウスで掴みに行ったときにも効くようにする。
    /// </summary>
    private void ScheduleTitleBarButtons()
    {
        _titleBarButtonTimer.Stop();
        var delay = Settings.Timings.HoverButtonDelayMs;
        _titleBarButtonsReady = delay <= 0;
        if (!_titleBarButtonsReady)
        {
            _titleBarButtonTimer.Interval = TimeSpan.FromMilliseconds(delay);
            _titleBarButtonTimer.Start();
        }
        UpdateTitleBarButtonsVisibility();
    }

    private void TitleBarButtonTimerElapsed()
    {
        // 畳む動きの途中でも出さない（ボタンの場所が定まっていない）。
        if (_isDragging || _isFoldAnimationRunning || Mouse.LeftButton == MouseButtonState.Pressed) return;
        _titleBarButtonTimer.Stop();
        _titleBarButtonsReady = true;
        UpdateTitleBarButtonsVisibility();
    }

    private void EditToolbar_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        => ShowEditToolbar();

    private void EditToolbar_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        => ScheduleHideEditToolbar();

    private (double dpiX, double dpiY) GetDpi()
    {
        var src = PresentationSource.FromVisual(this);
        return (
            src?.CompositionTarget?.TransformToDevice.M11 ?? 1.0,
            src?.CompositionTarget?.TransformToDevice.M22 ?? 1.0
        );
    }

    // ─── スナップ ────────────────────────────────────────────────

    private void SnapToAll()
    {
        if (IsAltPressed()) return;

        var hwnd   = new WindowInteropHelper(this).Handle;
        var screen = System.Windows.Forms.Screen.FromHandle(hwnd);
        var wa     = screen.WorkingArea;

        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget == null) return;
        double dpiX = source.CompositionTarget.TransformToDevice.M11;
        double dpiY = source.CompositionTarget.TransformToDevice.M22;

        double waL = wa.Left / dpiX, waT = wa.Top    / dpiY;
        double waR = wa.Right / dpiX, waB = wa.Bottom / dpiY;

        double? bestLeft = null, bestTop = null;
        double  minLD = Settings.Interaction.SnapDistance, minTD = Settings.Interaction.SnapDistance;

        TrySnap(Left,         waL, ref bestLeft, ref minLD, waL);
        TrySnap(Left + Width, waR, ref bestLeft, ref minLD, waR - Width);
        TrySnap(Top,          waT, ref bestTop,  ref minTD, waT);
        TrySnap(Top + Height, waB, ref bestTop,  ref minTD, waB - Height);

        foreach (var other in App.Current.NoteWindows)
        {
            if (other == this || !other.IsVisible) continue;
            double oL = other.Left, oT = other.Top;
            double oR = oL + other.Width, oB = oT + other.Height;

            TrySnap(Left,         oL, ref bestLeft, ref minLD, oL);
            // 接する辺には物理1ピクセルの隙間を残す。同じ辺の整列は維持する。
            TrySnap(Left,         oR + 1 / dpiX, ref bestLeft, ref minLD, oR + 1 / dpiX);
            TrySnap(Left + Width, oL - 1 / dpiX, ref bestLeft, ref minLD, oL - 1 / dpiX - Width);
            TrySnap(Left + Width, oR, ref bestLeft, ref minLD, oR - Width);

            TrySnap(Top,          oT, ref bestTop, ref minTD, oT);
            TrySnap(Top,          oB + 1 / dpiY, ref bestTop, ref minTD, oB + 1 / dpiY);
            TrySnap(Top + Height, oT - 1 / dpiY, ref bestTop, ref minTD, oT - 1 / dpiY - Height);
            TrySnap(Top + Height, oB, ref bestTop, ref minTD, oB - Height);
        }

        if (bestLeft.HasValue) Left = bestLeft.Value;
        if (bestTop.HasValue)  Top  = bestTop.Value;
    }

    private static void TrySnap(double myEdge, double target,
        ref double? best, ref double bestDist, double snapTo)
    {
        var d = Math.Abs(myEdge - target);
        if (d < bestDist) { bestDist = d; best = snapTo; }
    }

    // ─── リサイズ中のスナップ（WM_SIZING フック） ────────────────

    private const int WM_SIZING          = 0x0214;
    private const int WM_NCLBUTTONDBLCLK = 0x00A3;
    private const int WM_ENTERSIZEMOVE   = 0x0231;
    private const int WM_EXITSIZEMOVE    = 0x0232;
    private const int WM_WINDOWPOSCHANGED = 0x0047;
    private const int HTTOP              = 12;
    private const int HTBOTTOM           = 15;
    private const int WMSZ_LEFT          = 1;
    private const int WMSZ_RIGHT         = 2;
    private const int WMSZ_TOP           = 3;
    private const int WMSZ_TOPLEFT       = 4;
    private const int WMSZ_TOPRIGHT      = 5;
    private const int WMSZ_BOTTOM        = 6;
    private const int WMSZ_BOTTOMLEFT    = 7;
    private const int WMSZ_BOTTOMRIGHT   = 8;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    /// <summary>辺ドラッグ（WM_ENTERSIZEMOVE〜WM_EXITSIZEMOVE）の最中かどうか。</summary>
    private bool _isSizingGesture;
    /// <summary>その辺ドラッグを1行表示で始めたかどうか。</summary>
    private bool _sizingGestureStartedFolded;
    /// <summary>その辺ドラッグを始めたときの矩形（物理px）。枠をクリックしただけなら何も引き受けない。</summary>
    private RECT _sizingGestureStartRect;

    /// <summary>
    /// 今届いている大きさを、表示状態に対応する保存先へ書いてよいか。
    /// 辺ドラッグの途中で折りたたみ／展開が挟まると、1行表示のときに決めた幅が
    /// 開いた表示の幅として（またはその逆で）保存されてしまう。
    /// </summary>
    private bool IsSizeFromCurrentPresentation
        => !_isSizingGesture || _sizingGestureStartedFolded == ViewModel.IsFolded;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (PresentationSource.FromVisual(this) is HwndSource src)
            src.AddHook(WndProc);
        ApplyWindowAppearance();
        ConfigureTaskbarPreview();
        // 最初の描画より前に置き場所を決める。表示してから動かすと、
        // 前回のモニタ構成の位置に一瞬出てしまう。
        ReconcileScreenPlacement();
    }

    // ─── ウィンドウの影と角丸 ──────────────────────────────────
    //
    // DWM の角丸は標準の影を伴うため使用しない。
    // 角丸は透明ウィンドウ内の RootBorder のクリップで描画する。

    private const int DWMWA_NCRENDERING_POLICY       = 2;
    private const int DWMNCRP_DISABLED               = 1;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_DONOTROUND              = 1;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private void ApplyWindowAppearance()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            // 標準フレームの描画を止め、隣の付箋やデスクトップに影を落とさない。
            // リサイズの当たり判定は WindowChrome で引き続き処理する。
            int renderingPolicy = DWMNCRP_DISABLED;
            DwmSetWindowAttribute(hwnd, DWMWA_NCRENDERING_POLICY,
                ref renderingPolicy, sizeof(int));

            int preference = DWMWCP_DONOTROUND;
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE,
                ref preference, sizeof(int));
        }
        catch
        {
            // DWM が利用できない環境では既定の外観を使用する。
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (DiagnosticTrace.Enabled) TraceMessage(msg, wParam, lParam);
        if (msg == WM_WINDOWPOSCHANGED)
            KeepFoldedGhostBehind(hwnd, lParam);
        if (msg == 0x0021) // WM_MOUSEACTIVATE: remember before WPF activates us.
            _mouseActivating = ((lParam.ToInt64() >> 16) & 0xffff) == 0x0201;
        HandleTaskbarMessage(hwnd, msg, wParam, lParam, ref handled);
        if (handled) return IntPtr.Zero;
        // 上下のリサイズ枠をダブルクリックすると Windows が縦方向に最大化する。
        // 付箋では意図しない動きなので握りつぶす（ドラッグでのリサイズは残る）。
        if (msg == WM_NCLBUTTONDBLCLK)
        {
            int hit = wParam.ToInt32();
            if (hit == HTTOP || hit == HTBOTTOM)
            {
                handled = true;
                return IntPtr.Zero;
            }
        }

        // 辺ドラッグの開始と終了。どちらの表示で始めた操作かを覚えておき、
        // 途中で折りたたみ／展開が挟まったときに、その大きさを別の表示の
        // ものとして保存してしまうのを防ぐ（Window_SizeChanged が参照する）。
        if (msg == WM_ENTERSIZEMOVE)
        {
            _isSizingGesture = true;
            _sizingGestureStartedFolded = ViewModel.IsFolded;
            GetWindowRect(hwnd, out _sizingGestureStartRect);
            return IntPtr.Zero;
        }
        if (msg == WM_EXITSIZEMOVE)
        {
            var startedFolded = _sizingGestureStartedFolded;
            _isSizingGesture = false;
            // 辺のリサイズ（とシステムメニューの「移動」）もドラッグと同じく自分で置き直す操作。
            // 左辺・上辺を動かすと左上も変わるので、今の構成の位置として引き受けて書き戻す。
            // そうしないと、寄せている構成のあいだは位置だけ捨てられ、構成が戻ったときに
            // 「新しい大きさ＋元の左上」になって右端・下端がずれる。編集中の位置は一時的なので除く。
            if (startedFolded == ViewModel.IsFolded && !(_isEditMode && !ViewModel.IsFolded) &&
                GetWindowRect(hwnd, out var endRect) && !endRect.Equals(_sizingGestureStartRect))
            {
                AdoptCurrentLayoutAsHome();
                SaveCurrentPositionToModel();
                RequestSave();
            }
            // 途中で表示が切り替わっていたら、今の表示本来の大きさへ戻す。Windows は
            // 掴んだ時点の矩形を基準に大きさを当て続けるので、1行表示で始めた辺ドラッグの
            // 途中で開くと、高さは1行分へ潰される。幅だけ戻すと、開いた付箋が
            // 開いたときの幅のまま1行の高さで残ってしまう。
            if (startedFolded != ViewModel.IsFolded && !_isEditMode)
            {
                CompleteFoldAnimation();
                RestorePresentationBounds();
            }
            return IntPtr.Zero;
        }

        // 閉じた表示でも幅の変更（左右辺）だけは許可している。上下辺は
        // SetResizeEnabled が常に 0 にしているため、閉じた表示中に届く
        // WM_SIZING は自然と左右辺のみになる。
        if (msg != WM_SIZING) return IntPtr.Zero;

        var rect = Marshal.PtrToStructure<RECT>(lParam);
        var snapped = SnapSizingRect(ref rect, wParam.ToInt32());
        // WM_SIZING はユーザーの辺ドラッグ時だけ届く。自動調整やDPI変更を
        // 手動指定として記録しないよう、SizeChanged では判定しない。
        if (ViewModel.IsFolded && !_isFoldAnimationRunning && !_isInitializing)
        {
            var (dpiX, _) = GetDpi();
            ViewModel.Model.ManualFoldedWidth = Math.Max(MinWidth, (rect.Right - rect.Left) / dpiX);
            RequestSave();
        }
        if (snapped)
        {
            Marshal.StructureToPtr(rect, lParam, false);
            handled = true;
            return (IntPtr)1;
        }
        return IntPtr.Zero;
    }

    // ドラッグ中の矩形（デバイスpx）を論理pxに直してスナップ先を探し、書き戻す
    private bool SnapSizingRect(ref RECT r, int edge)
    {
        if (IsAltPressed()) return false;

        var (dpiX, dpiY) = GetDpi();

        double left   = r.Left   / dpiX;
        double top    = r.Top    / dpiY;
        double right  = r.Right  / dpiX;
        double bottom = r.Bottom / dpiY;

        bool movingLeft   = edge is WMSZ_LEFT   or WMSZ_TOPLEFT    or WMSZ_BOTTOMLEFT;
        bool movingRight  = edge is WMSZ_RIGHT  or WMSZ_TOPRIGHT   or WMSZ_BOTTOMRIGHT;
        bool movingTop    = edge is WMSZ_TOP    or WMSZ_TOPLEFT    or WMSZ_TOPRIGHT;
        bool movingBottom = edge is WMSZ_BOTTOM or WMSZ_BOTTOMLEFT or WMSZ_BOTTOMRIGHT;

        var xTargets = new List<double>();
        var yTargets = new List<double>();

        // 画面の作業領域
        var wa = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
        double waL = wa.Left / dpiX, waR = wa.Right  / dpiX;
        double waT = wa.Top  / dpiY, waB = wa.Bottom / dpiY;

        if (movingLeft)   xTargets.Add(waL);
        if (movingRight)  xTargets.Add(waR);
        if (movingTop)    yTargets.Add(waT);
        if (movingBottom) yTargets.Add(waB);

        foreach (var other in App.Current.NoteWindows)
        {
            if (other == this || !other.IsVisible) continue;

            double oL = other.Left, oT = other.Top;
            double oR = oL + other.ActualWidth, oB = oT + other.ActualHeight;

            // 辺を他の付箋の辺に合わせる
            if (movingLeft)   { xTargets.Add(oL); xTargets.Add(oR + 1 / dpiX); }
            if (movingRight)  { xTargets.Add(oL - 1 / dpiX); xTargets.Add(oR); }
            if (movingTop)    { yTargets.Add(oT); yTargets.Add(oB + 1 / dpiY); }
            if (movingBottom) { yTargets.Add(oT - 1 / dpiY); yTargets.Add(oB); }

            // 幅・高さを他の付箋と揃える（サイズスナップ）
            if (other.ViewModel.IsFolded) continue;
            if (movingRight)  xTargets.Add(left   + other.ActualWidth);
            if (movingLeft)   xTargets.Add(right  - other.ActualWidth);
            if (movingBottom) yTargets.Add(top    + other.ActualHeight);
            if (movingTop)    yTargets.Add(bottom - other.ActualHeight);
        }

        bool changed = false;

        if (movingLeft   && TryNearest(left,   xTargets, out var nl)) { left   = nl; changed = true; }
        if (movingRight  && TryNearest(right,  xTargets, out var nr)) { right  = nr; changed = true; }
        if (movingTop    && TryNearest(top,    yTargets, out var nt)) { top    = nt; changed = true; }
        if (movingBottom && TryNearest(bottom, yTargets, out var nb)) { bottom = nb; changed = true; }

        if (!changed) return false;

        // 最小サイズを割り込むスナップは破棄する
        if (right - left < MinWidth || bottom - top < MinHeight) return false;

        r.Left   = (int)Math.Round(left   * dpiX);
        r.Right  = (int)Math.Round(right  * dpiX);
        r.Top    = (int)Math.Round(top    * dpiY);
        r.Bottom = (int)Math.Round(bottom * dpiY);
        return true;
    }

    private const int VK_MENU = 0x12;
    private const int VK_CONTROL = 0x11;
    private static readonly IntPtr HwndTop = new(0);
    private static readonly IntPtr HwndBottom = new(1);

    [Flags]
    private enum SetWindowPosFlags : uint
    {
        NoSize = 0x0001,
        NoMove = 0x0002,
        NoZOrder = 0x0004,
        NoActivate = 0x0010,
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        SetWindowPosFlags uFlags);

    private static bool IsAltPressed()
        => (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;

    private static bool IsControlPressed()
        => (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;

    // 物理ボタンを見るので、左右を入れ替えている人のために両方を調べる。
    private static bool IsMouseButtonPressed()
        => ((GetAsyncKeyState(0x01) | GetAsyncKeyState(0x02)) & 0x8000) != 0;

    /// <summary>
    /// マウスで辺をドラッグしている最中か。この間に表示を切り替えても、Windows が
    /// 掴んだ時点の矩形を当て続けるので、開いた付箋が一瞬見えてすぐ潰れる。
    /// ボタンも見るのは、終わりの通知を取りこぼしても切り替えが効かなくならないように。
    /// </summary>
    private bool IsMouseSizingGesture => _isSizingGesture && IsMouseButtonPressed();

    private static bool TryNearest(double value, List<double> targets, out double snapped)
    {
        snapped = value;
        double best = App.Current.Settings.Interaction.SnapDistance;
        bool found = false;
        foreach (var t in targets)
        {
            var d = Math.Abs(value - t);
            if (d < best) { best = d; snapped = t; found = true; }
        }
        return found;
    }

}
