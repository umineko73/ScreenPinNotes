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

public partial class StickyNoteWindow : Window
{
    private readonly AppSettings _settings;
    private AppSettings Settings => _settings;
    private readonly INoteWindowHost? _host;

    /// <summary>
    /// 折りたたんだときのウィンドウ高さ（枠線込み）。通常はタイトルバーだけを残すが、
    /// タイトルバーを隠す設定のときは畳む先が無いので、本文の1行目だけを残す。
    /// </summary>
    private double FoldedHeight => ViewModel.IsTitleBarHidden
        ? FirstBodyLineHeight
        : ViewModel.TitleBarHeight + Settings.Layout.RootBorderThickness * 2;

    /// <summary>本文1行ぶんの高さ（本文の余白と枠線込み）。</summary>
    private double FirstBodyLineHeight
    {
        get
        {
            // 行送りは書体ごとに違うので、フォント側の値から出す。
            // 未知の書体名は WPF 側でフォールバックされ、その行送りが返る。
            var lineSpacing = new WpfFontFamily(ViewModel.FontFamily).LineSpacing;
            if (!double.IsFinite(lineSpacing) || lineSpacing <= 0) lineSpacing = 1.3;
            // ここは「タイトルバーを隠して畳んだときの高さ」を計算しているので、
            // 実際にまだ畳んでいなくても常にタイトル文字サイズを基準にする。
            // 見出しであっても拡大せず、タイトル文字サイズをそのまま優先する。
            var fontSize = MarkdownRenderer.GetFirstLineFontSize(
                ViewModel.Content, ViewModel.TitleFontSize, ignoreHeadingSize: true);
            // 畳んだ1行表示は必ず文字なので、文字のときの余白で測る。
            // ContentBox.Padding をそのまま読むと、開く操作の途中で画像用に
            // 詰まった値を拾ってしまい、アニメーションの開始位置がずれる。
            var padding = ViewModel.NoteTextPadding;
            return Math.Ceiling(lineSpacing * fontSize)
                 + padding.Top + padding.Bottom
                 + Settings.Layout.RootBorderThickness * 2;
        }
    }

    private readonly NoteGeometryState _geometry;
    // コンストラクタ〜Loaded の初期値設定中は true。
    // その間の SizeChanged/LocationChanged はモデルへ書き戻さない。
    private bool       _isInitializing;
    private FadingPopup? _colorPopup;
    private FadingPopup? _fontPopup;
    private bool       _isDragging;
    private bool       _dragSeparatesFoldedPosition;
    private double     _dragOffsetX, _dragOffsetY;
    private bool       _dragMoved;               // しきい値を超えて実際に動かしたか
    private bool       _isDraggingSpine;         // 左の帯を掴んでのドラッグか
    private bool       _isFittingWindowToImages; // 付箋を画像に合わせている最中か
    private System.Drawing.Point _dragStartCursor; // ドラッグ開始時のカーソル位置（しきい値判定用）
    private bool       _suppressTextChange;
    private bool       _suppressWindowBoundsSave;
    private readonly NoteDisplayState _displayState;
    private bool _isEditMode => _displayState.IsEditing;
    public NoteDisplayMode DisplayMode => _displayState.Mode;
    private bool       _suppressViewMode;
    private bool       _isTaskCheckboxUpdatePending;
    private bool       _isContentContextMenuOpen;
    private bool       _isFoldAnimationRunning;
    private double     _requiredMarkdownPageWidth;
    private PendingMarkdownImageResize? _pendingMarkdownImageResize;
    private bool       _isMarkdownImageResizeQueued;
    private bool       _isPaneScrollDragPending;
    private bool       _isPaneScrollDragging;
    private bool       _suppressNextContentContextMenu;
    private bool       _isClosed;
    private ExternalFileMonitor? _externalContentMonitor;
    private System.Windows.Point _paneScrollStartPoint;
    private double     _paneScrollStartHorizontalOffset;
    private double     _paneScrollStartVerticalOffset;
    private readonly Dictionary<WpfImage, MarkdownImageContext> _markdownImageContexts = [];
    private readonly Dictionary<string, (DateTime WriteTimeUtc, System.Windows.Media.Imaging.BitmapSource Bitmap)> _normalizedImageCache = [];
    // 暗い付箋で draw.io の図に台紙を敷いた画像。図でない・透けていない画像は null（台紙なし）として覚える。
    private readonly Dictionary<string, (DateTime WriteTimeUtc, System.Windows.Media.Imaging.BitmapSource? Bitmap)> _diagramPlateCache = [];
    private readonly Stack<ContentUndoEntry> _contentUndoStack = [];
    private WrapPanel? _colorPanel;

    private readonly System.Windows.Threading.DispatcherTimer _overlayTimer =
        new();
    private readonly System.Windows.Threading.DispatcherTimer _toolbarHideTimer =
        new();
    private readonly System.Windows.Threading.DispatcherTimer _hoverButtonTimer = new();
    private readonly System.Windows.Threading.DispatcherTimer _titleBarButtonTimer = new();
    private bool _titleBarButtonsReady; // 同じく、タイトルバーのボタンを出してよいか
    private bool _hoverButtonsReady;   // 乗せてから待ち時間が過ぎ、ホバーボタンを出してよいか
    private readonly System.Windows.Threading.DispatcherTimer _titlePreviewTimer =
        new();
    private FadingPopup? _iconPopup;
    private string?   _contextMenuLinkTarget;
    private MenuItem   _openLinkItem  = new();
    private MenuItem   _copyLinkItem  = new();
    private Separator  _linkMenuSeparator = new();
    private MenuItem   _convertLinkItem = new();
    private MenuItem   _pasteMarkdownLinkItem = new();
    private MenuItem   _pasteExcelTableItem = new();
    private MenuItem   _copyExcelTableItem = new();
    private MenuItem   _fitWindowToImagesItem = new();
    // 右クリックが画像の上だったときだけ本文メニューの先頭に出す一式。
    // 画像ごとに別のメニューを持たせると通常の項目が出せなくなるので、
    // 本文のメニューに畳み込み、対象の画像だけを開くたびに差し替える。
    private MarkdownImageContext? _contextMenuImage;
    private MenuItem   _editImageInDrawioItem = new();
    private MenuItem   _copyImageItem = new();
    private MenuItem   _copyImageFileItem = new();
    private MenuItem   _imageSizeItem = new();
    private MenuItem   _removeImageWidthItem = new();
    private MenuItem   _fitWindowToImageItem = new();
    private MenuItem   _detachImageItem = new();
    private MenuItem   _deleteImageFileItem = new();
    private Separator  _imageMenuSeparator = new();
    private Separator  _fitWindowToImagesSeparator = new();
    private readonly StorageService _storage;
    private readonly System.Windows.Threading.Dispatcher _uiDispatcher;

    public StickyNoteViewModel ViewModel => (StickyNoteViewModel)DataContext;

    public System.Windows.Media.Brush ToolbarBackground => PopupBackgroundBrush();

    // Keep the toolbar edge identical to context-menu edges in every theme.
    public System.Windows.Media.Brush ToolbarBorderBrush => PopupBorderBrush();

    public string PositionSeparatedTooltip => LocalizationService.T("PositionSeparatedTooltip");

    public string MoveNoteTooltip => LocalizationService.T("MoveNoteTooltip");
    public string SpineHandleTooltip => LocalizationService.T("SpineHandleTooltip");

    private sealed record ContentUndoEntry(string Before, string After);

    public StickyNoteWindow(StickyNoteViewModel vm, StorageService? storage = null, INoteWindowHost? host = null)
    {
        _settings = vm.Settings;
        _host = host ?? System.Windows.Application.Current as INoteWindowHost;
        _displayState = new NoteDisplayState(vm.IsFolded);
        _geometry = new NoteGeometryState(vm.Model, CurrentPositionContext);
        InitializeComponent();
        SetFontSizeButtonContent(FontLargerButton, "A", 1);
        SetFontSizeButtonContent(FontSmallerButton, "A", -1);
        SetFontSizeButtonContent(TitleLargerButton, "T", 1);
        SetFontSizeButtonContent(TitleSmallerButton, "T", -1);
        _uiDispatcher = Dispatcher;
        DataContext = vm;
        InitializeFormatToolbar();
        InitializeViewModeCopy();
        ContentBox.SizeChanged += (_, _) => UpdateImagePathPreview();
        FoldedPreviewHost.SizeChanged += (_, _) => UpdateImagePathPreview();
        TitleText.SizeChanged += (_, _) => { UpdateReminderTimeVisibility(); UpdateImagePathPreview(); };
        _storage = storage ?? new StorageService();
        _deferredSave = new DeferredNoteSave(() => _storage.SaveNote(ViewModel.Model),
            () => Settings.Timings.SaveDebounceMs, Dispatcher);
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(StickyNoteViewModel.IsFolded) or null)
                _displayState.SetFolded(vm.IsFolded);
            InvalidateTaskbarPreview();
            if (e.PropertyName is nameof(StickyNoteViewModel.Icon) or null)
            {
                UpdateIconImage();
                // アイコンの予約幅が変わるため、パスの省略表示と折りたたみ幅を更新する。
                UpdateImagePathPreview();
                FitFoldedWidth();
            }
            if (e.PropertyName is nameof(StickyNoteViewModel.TitleFontSize) or nameof(StickyNoteViewModel.FontFamily)
                || (e.PropertyName == nameof(StickyNoteViewModel.DisplayTitle) && !ViewModel.IsTitleBarHidden))
                FitFoldedWidth();
            if (e.PropertyName is nameof(StickyNoteViewModel.IsReadOnly) or null)
                ApplyReadOnlyState();
            if (e.PropertyName is nameof(StickyNoteViewModel.ReminderTooltip) or null)
                RefreshContentBoxTooltip();
            if (e.PropertyName is nameof(StickyNoteViewModel.IsFolded) or nameof(StickyNoteViewModel.IsPositionSeparated)
                or nameof(StickyNoteViewModel.DisplayTitle) or nameof(StickyNoteViewModel.Icon)
                or nameof(StickyNoteViewModel.TitleFontSize) or nameof(StickyNoteViewModel.IsTopmost)
                or nameof(StickyNoteViewModel.IsTitleBarHidden) or null)
                QueueFoldedGhostUpdate();
        };
        UpdateIconImage();

        // コンストラクタ・Loaded での初期値設定は SizeChanged/LocationChanged を
        // 発火させる。ガードしないと、例えば閉じた表示で起動したときに
        // 「Width = vm.Model.Width（開いた表示の幅）」という初期代入だけで
        // SizeChanged が走り、IsFolded==true 判定から Model.FoldedWidth が
        // 開いた表示の幅で上書きされてしまう（初期化の途中でモデルを汚染する）。
        _isInitializing = true;

        Left    = vm.IsFolded ? vm.Model.FoldedX ?? vm.Model.X : vm.Model.X;
        Top     = vm.IsFolded ? vm.Model.FoldedY ?? vm.Model.Y : vm.Model.Y;
        Width   = vm.IsFolded ? vm.Model.FoldedWidth ?? vm.Model.Width : vm.Model.Width;
        // 閉じた表示の高さはここで決めきる。Loaded まで開いた表示の高さのままだと、
        // ウィンドウが先にその高さで表示されてから縮むため、起動時に縦長の枠が
        // 一瞬見える。本文も同じ理由でここで畳んでおく。
        Height  = vm.IsFolded ? FoldedHeight : vm.Model.Height;
        Topmost = vm.IsTopmost;
        ShowInTaskbar = Settings.ShowNotesInTaskbar;
        // バインディングは DispatcherPriority.DataBind で後から反映されるので、
        // Show() より前のここで決めきる。任せると初回フレームで一瞬見えてしまう。
        ApplyTitleBarVisibility();
        if (vm.IsFolded)
        {
            ApplyFoldedContentPresentation();
            BodyEditBox.Visibility = Visibility.Collapsed;
        }

        ConfigurePopups();
        IsVisibleChanged += (_, _) =>
        {
            // 隠しているあいだにモニタ構成が変わっていることがあるので、
            // 表示に戻るときは置き場所を確かめ直す。
            if (!IsVisible)
                HideTransientPopups();
            else
                ReconcileScreenPlacement();
            QueueFoldedGhostUpdate();
        };
        StateChanged += (_, _) => QueueFoldedGhostUpdate();
        ApplySettings();
        FitFoldedWidth();
        ApplyLocalizedText();
        ConfigureContextMenus();
        TitleText.ContextMenuOpening += TitleContextMenuOpening;
        TitleEditBox.ContextMenuOpening += TitleContextMenuOpening;
        System.Windows.DataObject.AddPastingHandler(ContentBox, OnPaste);
        System.Windows.DataObject.AddSettingDataHandler(ContentBox, OnCopyFormat);
        System.Windows.DataObject.AddPastingHandler(BodyEditBox, OnPaste);
        // エクスプローラーからの画像ファイルは、本文コントロール自身のドロップ処理より先に
        // ウィンドウで受け取る（トンネルイベント）。AllowDrop は子要素に継承される。
        AllowDrop = true;
        PreviewDragEnter += OnImageFileDragEnter;
        PreviewDragOver += OnImageFileDragOver;
        PreviewDrop += OnImageFileDrop;

        // ポップアップ・コンテキストメニューは別HWNDのため開くとウィンドウが
        // 非アクティブになり、フォーカスもそちらへ移る。ContentBox 自身の
        // 右クリックメニュー（切り取り/コピー/貼り付け）を素通りさせてしまうと、
        // メニューを開いただけで EnterViewMode() が発火して LoadContent() が
        // ドキュメントを再構築し、IsReadOnly も true に戻る。結果、右クリックの
        // 「貼り付け」がキャレット位置を失って機能しない（貼り付け先が末尾に
        // ずれて見える）。開いている間はビューモードへの移行を抑止する。
        // handlers are attached by ConfigurePopups().
        // ContextMenu.Opened では遅い（開く際のフォーカス移動が先に起きて
        // LostKeyboardFocus が発火してしまう）ため、開く"前"に呼ばれる
        // FrameworkElement.ContextMenuOpening（ContentBox_ContextMenuOpening）
        // 側でフラグを立てる。閉じたときの解除だけ Closed で行う。

        _overlayTimer.Tick += (_, _) => FadeOutSizeOverlay();
        _toolbarHideTimer.Tick += (_, _) =>
        {
            _toolbarHideTimer.Stop();
            if (!ShouldKeepEditToolbarOpen())
                HideEditToolbar();
        };
        _hoverButtonTimer.Tick += (_, _) => HoverButtonTimerElapsed();
        _titleBarButtonTimer.Tick += (_, _) => TitleBarButtonTimerElapsed();
        _titlePreviewTimer.Tick += (_, _) =>
        {
            _titlePreviewTimer.Stop();
            UpdateTitlePreviewVisibility();
        };

        Loaded += (_, _) =>
        {
            LoadContent(vm.Content);
            if (vm.Model.ExternalTailMode)
                ContentBox.ScrollToEnd();
            ConfigureExternalContentWatcher();
            // 開いた表示でも必ず通す。ここを通さないと WindowChrome が
            // XAML の初期値（全辺 5px）のままになり、タイトルバー上端が
            // リサイズ枠として残ってしまう。
            SetResizeEnabled(!vm.IsFolded);
            ApplyReadOnlyState();
            UpdateTitleBarButtonsVisibility();
            // 初期値設定はここまで。以降の SizeChanged/LocationChanged は
            // 通常どおりモデルに書き戻してよい。
            _isInitializing = false;
            InvalidateTaskbarPreview();
            // 置き場所は最後にもう一度確かめる。ここまでに WPF 自身の初期配置と
            // 画像に合わせたサイズ調整が済んでいる。
            ReconcileScreenPlacement();
        };
        Closed += (_, _) =>
        {
            StopFlashes();
            _isClosed = true;
            _deferredSave.Dispose();
            CloseFoldedGhost();
            DisposeExternalContentWatcher();
            DisposeReferencedFileWatches();
        };
        PreviewMouseDown += (_, _) => StopFlashes();
        PreviewKeyDown += (_, _) => StopFlashes();
        IsVisibleChanged += (_, _) => { if (!IsVisible) StopFlashes(); };
    }

    public void RefreshSettings()
    {
        ViewModel.RefreshSettings();
        ConfigurePopups();
        ApplySettings();
        ApplyLocalizedText();
        ConfigureContextMenus();
        if (!_isEditMode)
            LoadContent(ViewModel.Content);
        QueueFoldedGhostUpdate();
    }

    private void ConfigureContextMenus()
    {
        if (ContentBox.ContextMenu != null)
            ContentBox.ContextMenu.Closed -= ContentContextMenu_Closed;
        if (BodyEditBox.ContextMenu != null)
            BodyEditBox.ContextMenu.Closed -= ContentContextMenu_Closed;

        ContentBox.ContextMenu = BuildContentContextMenu();
        ContentBox.ContextMenu.Closed += ContentContextMenu_Closed;
        BodyEditBox.ContextMenu = BuildBodyEditContextMenu();
        BodyEditBox.ContextMenu.Closed += ContentContextMenu_Closed;

        var titleContextMenu = BuildTitleContextMenu();
        TitleText.ContextMenu = titleContextMenu;
        FoldedPreviewHost.ContextMenu = titleContextMenu;
        TitleEditBox.ContextMenu = titleContextMenu;
    }

    private void ConfigurePopups()
    {
        ClosePopup(_colorPopup);
        ClosePopup(_fontPopup);
        ClosePopup(_iconPopup);

        _colorPopup = BuildColorPopup();
        _fontPopup  = BuildFontPopup();
        _iconPopup  = BuildIconPopup();

        foreach (var popup in new[] { _colorPopup, _fontPopup, _iconPopup })
        {
            popup.Opened += Popup_Opened;
            popup.Dismissed += Popup_Dismissed;
        }
        // Keep the picker open through the toolbar's mouse-down. Its Click handler
        // can then toggle the actual open state, without WPF dismissing it first.
        _colorPopup.StaysOpen = true;
        _iconPopup.StaysOpen = true;
        _fontPopup.StaysOpen = true;
    }

    private bool _watchingPickerInput;

    private void Picker_PreProcessInput(object sender, PreProcessInputEventArgs e)
    {
        if (e.StagingItem.Input is not MouseButtonEventArgs mouse ||
            mouse.RoutedEvent != Mouse.PreviewMouseDownEvent) return;

        foreach (var popup in new[] { _colorPopup, _fontPopup, _iconPopup })
        {
            if (popup?.IsOpen != true) continue;
            // 影の余白ではなくカード本体で内外を判断する（付箋の上に重ねて開くので、
            // カードのすぐ横を押したら閉じてほしい）。
            if (PickerCard(popup) is { } card &&
                new Rect(card.RenderSize).Contains(mouse.GetPosition(card))) continue;
            // 開いたボタンを押したときは、そのボタンの Click が閉じる。
            if (popup.Tag is WpfButton button &&
                new Rect(button.RenderSize).Contains(mouse.GetPosition(button))) continue;
            popup.IsOpen = false;
        }
    }

    private static void ClosePopup(Popup? popup)
    {
        if (popup != null)
            popup.IsOpen = false;
    }

    private void Popup_Opened(object? sender, EventArgs e)
    {
        _suppressViewMode = true;
        if (!_watchingPickerInput)
        {
            InputManager.Current.PreProcessInput += Picker_PreProcessInput;
            _watchingPickerInput = true;
        }
        ShowEditToolbar();
        RaisePickerPopups();
    }

    internal void RaisePickerPopups()
    {
        foreach (var popup in new[] { _colorPopup, _fontPopup, _iconPopup })
        {
            if (popup?.IsOpen != true || PresentationSource.FromVisual(popup.Child) is not HwndSource source)
                continue;
            SetWindowPos(source.Handle, new IntPtr(-1), 0, 0, 0, 0,
                SetWindowPosFlags.NoMove | SetWindowPosFlags.NoSize | SetWindowPosFlags.NoActivate);
        }
    }

    private void Popup_Dismissed(object? sender, EventArgs e)
    {
        if (_watchingPickerInput && !new[] { _colorPopup, _fontPopup, _iconPopup }.Any(p => p?.IsOpen == true))
        {
            InputManager.Current.PreProcessInput -= Picker_PreProcessInput;
            _watchingPickerInput = false;
        }
        _suppressViewMode = new[] { _colorPopup, _fontPopup, _iconPopup }.Any(p => p?.IsOpen == true);
        if (_isEditMode && IsVisible) Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed || !IsActive || _suppressViewMode) return;
            if (IsBodyEditing()) BodyEditBox.Focus();
            else TitleEditBox.Focus();
        });
        ScheduleHideEditToolbar();
    }

    // Popup は別ウィンドウなので、親の付箋を Hide しても自動では消えない。
    private void HideTransientPopups()
    {
        _toolbarHideTimer.Stop();
        ClosePopup(_colorPopup);
        ClosePopup(_fontPopup);
        ClosePopup(_iconPopup);
        TitlePreviewPopup.IsOpen = false;
        EditToolbarPopup.IsOpen = false;
    }

    private void ContentContextMenu_Closed(object? sender, RoutedEventArgs e)
    {
        _isContentContextMenuOpen = false;
        _suppressViewMode = false;
        ShowEditToolbar();
        if (_isEditMode) Dispatcher.BeginInvoke(() =>
        {
            if (!_isClosed && IsActive && !_isContentContextMenuOpen)
                ContentBox.Focus();
        });
        ScheduleHideEditToolbar();
    }

    private void ApplySettings()
    {
        ControlTheme.Apply(this, IsDarkTheme());

        _overlayTimer.Interval = TimeSpan.FromMilliseconds(Settings.Timings.SizeOverlayDurationMs);
        _toolbarHideTimer.Interval = TimeSpan.FromMilliseconds(Settings.Timings.ToolbarHideDelayMs);
        _titlePreviewTimer.Interval = TimeSpan.FromMilliseconds(Settings.Timings.TitlePreviewDelayMs);
        TitleBarEndGap.Width = new GridLength(TitleBarEndGapWidth);
        ShowInTaskbar = Settings.ShowNotesInTaskbar;
        UpdateIconImage();      // アイコンの色（カラー/モノクロ）の設定を反映する
        RefreshCornerClips();   // 角の丸みの設定を反映する
        ConfigureTaskbarPreview();
        ApplyEditorWrapping();
    }

    /// <summary>編集欄の折り返しの設定を反映する。編集している最中に切り替えてもよい。</summary>
    private void ApplyEditorWrapping()
    {
        var wrap = Settings.WrapLinesWhileEditing;
        BodyEditBox.TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
        // Auto のままだと、折り返していても幅の端数で横のバーが出ることがある。
        BodyEditBox.HorizontalScrollBarVisibility = wrap ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        QueueEndOfTextShadeUpdate(); // 行数が変わるので、本文の終わりを測り直す
    }

    private void ApplyLocalizedText()
    {
        TitleEditBox.ToolTip = LocalizationService.T("TitleFallbackTooltip");
        AddNoteButton.ToolTip = LocalizationService.T("AddNoteTooltip");
        PinButton.ToolTip = LocalizationService.T("TopmostTooltip");
        FoldButton.ToolTip = LocalizationService.T("FoldTooltip");
        ContentBox.ToolTip = GetContentBoxTooltip();
        ToolTipService.SetShowDuration(ContentBox, Settings.Timings.ContentTooltipDurationMs);
        UpdateToolbarTooltips();
    }

    /// <summary>
    /// 本文のツールチップ。リマインダーを設定してあるときは、その内容を先に出す。
    /// 付箋のどこをホバーしても設定を読めるようにするためで、本文そのものの案内
    /// （ダブルクリックで編集）はその後ろに続ける。
    /// </summary>
    private string GetContentBoxTooltip()
    {
        var hint = IsContentReadOnly()
            ? LocalizationService.T("EditLockBodyTooltip")
            : LocalizationService.T("EditBodyTooltip");
        return ViewModel.ReminderTooltip is string reminder ? reminder + "\n\n" + hint : hint;
    }

    /// <summary>
    /// 本文のツールチップを貼り直す。リマインダーを設定・解除したときに、
    /// 付箋を開き直さなくても内容が変わるようにする。編集中は案内を出さないので触らない。
    /// </summary>
    private void RefreshContentBoxTooltip()
    {
        if (_isEditMode && BodyEditBox.Visibility == Visibility.Visible) return;
        ContentBox.ToolTip = GetContentBoxTooltip();
    }

    private void ApplyReadOnlyState()
    {
        if (!IsContentReadOnly())
        {
            ContentBox.ToolTip = GetContentBoxTooltip();
            return;
        }

        ContentBox.IsReadOnly = true;
        BodyEditBox.Visibility = Visibility.Collapsed;
        ApplyFoldedContentPresentation();
        ContentBox.Cursor = WpfCursors.Arrow;
        ContentBox.BorderThickness = new Thickness(0);
        ContentBox.BorderBrush = WpfBrushes.Transparent;
        TitleText.Visibility = Visibility.Visible;
        TitleEditBox.Visibility = Visibility.Collapsed;
        ApplyTitleBarVisibility();   // タイトル編集のために出していた場合に戻す
        ContentBox.ToolTip = GetContentBoxTooltip();
        HideEditToolbar();
        FinishEditHistory();
        _displayState.EndEditing(ViewModel.IsFolded);
        DoneEditingButton.Visibility = Visibility.Collapsed;
        ViewModel.SetForceOpaque(false);
        LoadContent(ViewModel.Content);
        Keyboard.ClearFocus();
    }

    private bool IsContentReadOnly()
        => ViewModel.IsReadOnly || ViewModel.Model.IsExternalContent;

    private void UpdateToolbarTooltips()
    {
        FontSmallerButton.ToolTip = string.Format(LocalizationService.T("FontSmallerTooltip"), ViewModel.FontSize);
        FontLargerButton.ToolTip = string.Format(LocalizationService.T("FontLargerTooltip"), ViewModel.FontSize);
        TitleSmallerButton.ToolTip = string.Format(LocalizationService.T("TitleSmallerTooltip"), ViewModel.TitleFontSize);
        TitleLargerButton.ToolTip = string.Format(LocalizationService.T("TitleLargerTooltip"), ViewModel.TitleFontSize);
        FontButton.ToolTip = LocalizationService.T("FontTooltip");
        IconButton.ToolTip = LocalizationService.T("IconTooltip");
        ColorButton.ToolTip = LocalizationService.T("ColorTooltip");
        UndoButton.ToolTip = LocalizationService.T("UndoTooltip");
        RedoButton.ToolTip = LocalizationService.T("RedoTooltip");
        DoneEditingButton.ToolTip = LocalizationService.T("DoneEditingTooltip");
        EditingBadgeText.Text = LocalizationService.T("EditingBadge");
        BodySizeLabel.Text = LocalizationService.T("SizeGroupBody");
        TitleSizeLabel.Text = LocalizationService.T("SizeGroupTitle");
    }

    // WPFはSegoe UI Emojiのカラーフォントを直接描画できないため、
    // あらかじめPNGに焼いた絵文字をImageとして表示する。
    private void UpdateIconImage()
    {
        IconImage.Source = RenderEmoji(ViewModel.Icon);
        OverlayIconImage.Source = IconImage.Source;
        // アイコンの有無で、畳んでいるときに帯を出すかどうかが変わる。
        UpdateTitleBarOverlayVisibility();
    }

    // 絵文字の画像化は設定画面とも共有する。実装は Services/EmojiRenderer.cs。
    private ImageSource? RenderEmoji(string icon)
        => EmojiRenderer.Render(icon, Settings.MonochromeIcons);

    // ─── ウィンドウイベント ──────────────────────────────────────

    private System.Windows.Threading.DispatcherOperation? _resizeContentRefresh;

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (DiagnosticTrace.Enabled)
            Trace($"SizeChanged {e.PreviousSize.Width:0.#}x{e.PreviousSize.Height:0.#} -> {e.NewSize.Width:0.#}x{e.NewSize.Height:0.#} " +
                  $"init={_isInitializing} suppress={_suppressWindowBoundsSave} fromCurrent={IsSizeFromCurrentPresentation} state={WindowState}");
        if (_isInitializing) return; // コンストラクタ〜Loaded の初期値設定はモデルに書き戻さない
        if (_suppressWindowBoundsSave) return;
        if (_isFoldAnimationRunning) return; // アニメーション途中の高さを開いた表示サイズとして保存しない
        // 最大化中の Width/Height は保存対象の通常サイズではなく、OS が
        // 一時的に設定した作業領域サイズ。これを折りたたみ幅／展開幅へ
        // 書き戻すと、最大化から戻したときに1行表示の幅が展開サイズに
        // なってしまうことがある。
        var isNormalWindow = WindowState == WindowState.Normal;
        if (isNormalWindow && IsSizeFromCurrentPresentation)
        {
            var (dpiX, dpiY) = GetDpi();
            _geometry.StoreSize(Width, Height, _isEditMode, dpiX, dpiY);
        }
        if (_isEditMode && !ViewModel.IsFolded)
        {
            RequestSave();
            return;
        }
        if (isNormalWindow && (e.WidthChanged || (e.HeightChanged && ViewModel.UsesTightImageLayout)) && !_isEditMode && !ViewModel.IsFolded &&
            _resizeContentRefresh?.Status != System.Windows.Threading.DispatcherOperationStatus.Pending)
            _resizeContentRefresh = Dispatcher.BeginInvoke(() =>
            {
                // 実行時点で編集モードに入っている可能性があるため再確認する
                // （そうでないと編集中の内容が描画済みドキュメントで上書きされる）。
                if (!_isClosed && !_isEditMode && !ViewModel.IsFolded && !_isFoldAnimationRunning)
                    LoadContent(ViewModel.Content);
            }, System.Windows.Threading.DispatcherPriority.Background);
        RequestSave();
    }

    private void Window_LocationChanged(object? sender, EventArgs e)
    {
        if (_isFoldAnimationRunning) return; // 途中の場所は保存しない。影と道具は動き終わりに合わせ直す
        if (EditToolbarPopup?.IsOpen == true)
            UpdateEditToolbarPlacement();
        if (FormatToolbarPopup?.IsOpen == true)
            QueueFormatToolbarUpdate();
        QueueFoldedGhostUpdate(); // 影と同じ場所まで動かしたら影を消す
        if (_isDragging || _isInitializing) return;
        if (_suppressWindowBoundsSave) return;
        // 編集モードの位置は SizeChanged 側の大きさと同じく一時的なもの。
        // 左辺・上辺のリサイズでもここへ来るので、書き戻すと閲覧へ戻したときに
        // 大きさだけ戻って位置がずれる。意図して動かしたぶんは、ドラッグの
        // 終わりに TitleBar_MouseLeftButtonUp が別途保存している。
        if (_isEditMode && !ViewModel.IsFolded) return;
        SaveCurrentPositionToModel();
        RequestSave();
    }

    private void SuppressWindowBoundsSave(Action action)
    {
        var previous = _suppressWindowBoundsSave;
        _suppressWindowBoundsSave = true;
        try
        {
            action();
        }
        finally
        {
            _suppressWindowBoundsSave = previous;
        }
    }

    /// <summary>
    /// ユーザーの操作で動いた結果を書き戻す。Ctrl 押しは「この状態の位置だけ
    /// 動かす」という合図なので、ここで位置分離へ切り替える。
    /// </summary>
    private void SaveCurrentPositionToModel()
    {
        if (_dragSeparatesFoldedPosition || IsControlPressed())
            ViewModel.IsPositionSeparated = true;
        StoreCurrentPositionInModel();
    }

    /// <summary>
    /// 現在の左上をモデルへ書き戻す。分離していなければもう一方の状態にも同じ値を入れる。
    /// ユーザーの操作かどうかを判定しないので、アプリ都合で動かしたぶんを記録するときは
    /// こちらを使う（Ctrl+Enter で編集を終えただけで位置分離が始まるのを避ける）。
    /// </summary>
    private void StoreCurrentPositionInModel() => _geometry.StorePosition(Left, Top);

    private void MarkPositionSeparatedIfOpenViewMovedAwayFromClosedView()
    {
        if (ViewModel.IsFolded || ViewModel.IsPositionSeparated)
            return;
        if (!ViewModel.Model.FoldedX.HasValue || !ViewModel.Model.FoldedY.HasValue)
            return;

        const double PositionTolerance = 0.5;
        if (Math.Abs(ViewModel.Model.FoldedX.Value - Left) > PositionTolerance ||
            Math.Abs(ViewModel.Model.FoldedY.Value - Top) > PositionTolerance)
        {
            ViewModel.IsPositionSeparated = true;
        }
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        FlushPendingSave();
        // タスクバーの×や Alt+F4 のように、アプリを通さずウィンドウだけ閉じられた
        // ときは、付箋を削除せず非表示にして閉じるのを取りやめる。閉じてしまうと
        // 一覧には残るのに Show() できない状態になり、全表示で例外になる。
        if (_host?.HideNoteOnWindowClose(this) == true)
        {
            e.Cancel = true;
            return;
        }
        // 編集したままアプリを終えると、編集の終わりを通らない。
        FinishEditHistory();
    }

    // ─── 自動保存（デバウンス） ──────────────────────────────────

    private readonly DeferredNoteSave _deferredSave;

    private void RequestSave()
    {
        InvalidateTaskbarPreview();
        if (!_isClosed) _deferredSave.Request();
    }

    public void FlushPendingSave() => _deferredSave.Flush();

    internal void SaveNote() => _deferredSave.Save();

    /// <summary>付箋のフォルダを削除・取り込みで入れ替えるときに呼ぶ。以後は本文も履歴も触らない。</summary>
    internal void DisableSaving()
    {
        _deferredSave.Dispose();
        _editHistoryPath = null; // 閉じるときの片付けで、取り込んだ履歴を消さない
    }
}
