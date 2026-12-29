// ScreenPinNotes - a desktop sticky notes app for Windows 11
// Copyright (C) 2026 umineko73
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, version 3 of the License.

using System.Globalization;

namespace ScreenPinNotes.Models;

/// <summary>アプリケーション全体に関する設定。</summary>
public sealed class AppSettings
{
    public bool StartWithWindows { get; set; }
    /// <summary>
    /// 起動時に付箋を表示せず、タスクトレイだけで待機するか。付箋ごとの
    /// 非表示（<see cref="StickyNote.IsHidden"/>）は書き換えないので、
    /// 「すべて表示」で普段どおりに戻る。
    /// </summary>
    public bool StartHidden { get; set; }
    /// <summary>
    /// 不具合調査用の記録（logs\trace.log）を書くか。画面には出さず、
    /// settings.json を直接書き換えて使う。
    /// </summary>
    public bool EnableDiagnosticTrace { get; set; }
    public bool ShowTitlePreviewTooltip { get; set; }
    public bool EnableFoldAnimation { get; set; }
    public bool ShowFoldButton { get; set; }
    /// <summary>
    /// 開いた位置と畳んだ位置を分けた付箋を開いているあいだ、畳んだときの置き場所に
    /// 灰色の影を出すか。影はクリックでその場所へ畳み、ドラッグで畳んだ位置を動かせる。
    /// </summary>
    public bool ShowFoldedPositionGhost { get; set; } = true;

    /// <summary>
    /// 付箋に置いた画像やファイルの札が指すファイルを、変更通知で監視するか（settings.json のみ）。
    /// true ならほかのアプリで保存し直した絵がすぐに貼り直される。既定では監視しない
    /// （付箋を開き直すか、表示し直したときに読み直す）。外部ファイルの付箋と
    /// 絵として貼った draw.io の図（PNG）は、この設定に関係なく常に監視する。
    /// </summary>
    public bool WatchReferencedFiles { get; set; }
    /// <summary>タイトルバーを隠している付箋の左端に、見分けのための帯を出すかどうか。</summary>
    public bool ShowTitleBarHiddenSpine { get; set; } = true;
    /// <summary>
    /// 帯の置き方。<see cref="SpineStyleInset"/> は端から
    /// <see cref="LayoutSettings.TitleBarHiddenSpineInset"/> だけ離し、角の丸みに
    /// 食われないよう上下も詰めて、太さの変わらない1本の縦線として描く。
    /// <see cref="SpineStyleEdge"/> は従来どおり左端いっぱいに敷く
    /// （角を丸めていると、その分だけ端が細く見える）。
    /// </summary>
    public string TitleBarHiddenSpineStyle { get; set; } = SpineStyleInset;

    /// <summary>左端に貼り付ける従来の帯。</summary>
    public const string SpineStyleEdge = "Edge";
    /// <summary>端から少し離し、本文との間に浮かせる帯。</summary>
    public const string SpineStyleInset = "Inset";

    /// <summary>
    /// 本文が画像1枚だけの付箋で、帯をどう置くか。画像は縁まで広げるので、
    /// 帯の居場所が文字のときと違って残らない。
    /// </summary>
    public string ImageOnlySpineStyle { get; set; } = ImageSpineGutter;

    /// <summary>帯のぶんだけ画像を右へ寄せ、帯と画像を並べる。</summary>
    public const string ImageSpineGutter = "Gutter";
    /// <summary>画像を縁まで広げ、帯はその上に重ねて描く。</summary>
    public const string ImageSpineOverlay = "Overlay";
    /// <summary>画像1枚だけの付箋では帯を出さない。</summary>
    public const string ImageSpineHidden = "Hidden";
    /// <summary>
    /// 付箋の外枠の色。<see cref="NoteBorderNone"/> / <see cref="NoteBorderGray"/> /
    /// <see cref="NoteBorderNoteColor"/> /
    /// <see cref="NoteBorderBlend"/>、または "#RRGGBB" 形式の色。
    /// </summary>
    public string NoteBorderColor { get; set; } = NoteBorderNone;

    /// <summary>色の設定ダイアログの「作成した色」（Win32 の COLORREF、0x00BBGGRR）。</summary>
    public List<int> ColorDialogCustomColors { get; set; } = [];
    /// <summary>付箋のアイコンを色を抜いて描くかどうか。</summary>
    public bool MonochromeIcons { get; set; }
    /// <summary>
    /// Markdown で続けて書いた行を1つの段落として折り返すか。既定は1行ずつ表示する
    /// （行ごとに書いたメモが横につながって見えないように）。
    /// </summary>
    public bool JoinMarkdownLines { get; set; }
    /// <summary>
    /// 編集中の長い行を付箋の幅で折り返すか。オフなら横にスクロールする
    /// （幅の広い表も列がそろったまま書ける）。表示だけで、本文に改行は入らない。
    /// </summary>
    public bool WrapLinesWhileEditing { get; set; } = true;
    /// <summary>付箋ごとに残す、編集する前の本文の数。編集1回につき1つ。0 なら残さない。</summary>
    public int NoteHistoryCount { get; set; } = 3;
    public const int MaxNoteHistoryCount = 10;
    /// <summary>
    /// リマインダーで付箋を目立たせるとき、その付箋を他のアプリの窓より前に出すか。
    /// 外部ファイルの更新を知らせる点滅では前に出さない。
    /// </summary>
    public bool BringReminderNoteToFront { get; set; } = true;
    /// <summary>
    /// 非表示にした付箋のリマインダーも知らせるか。オフの間に時間が過ぎた分は捨てず、付箋を表示したときに知らせる。
    /// 「すべて隠す」や「起動時に付箋を表示しない」で見えないだけの付箋は、これに関係なく知らせる。
    /// </summary>
    public bool NotifyHiddenNotes { get; set; } = true;
    /// <summary>リマインダーの Windows の通知に付箋の本文を出すか。オフなら時刻とタイトルだけ。</summary>
    public bool ShowNoteTextInNotifications { get; set; } = true;
    /// <summary>
    /// リマインダーで鳴らす音。Windows のサウンド（%WINDIR%\Media の .wav）のファイル名か、
    /// settings.json に直接書いた .wav の絶対パス。鳴らすかどうかはリマインダーごとに決める。
    /// </summary>
    public string ReminderSound { get; set; } = ScreenPinNotes.Services.ReminderSound.DefaultSound;
    /// <summary>
    /// リマインダーの音を繰り返す長さ（秒）。付箋のクリックやキー入力で途中で止まる。
    /// </summary>
    public int ReminderAlertSeconds { get; set; } = DefaultReminderAlertSeconds;
    public const int DefaultReminderAlertSeconds = 30;
    public const int MaxReminderAlertSeconds = 600;

    public const string NoteBorderNone = "None";
    public const string NoteBorderGray = "Gray";
    public const string NoteBorderNoteColor = "NoteColor";
    public const string NoteBorderBlend = "Blend";

    /// <summary>既定の外枠の色。設定が「グレー」のときに使う。</summary>
    public const string DefaultNoteBorderHex = "#9A9A9A";
    /// <summary>「なじむ色」の枠。半透明の薄い黒。枠は地の色の外側に描かれるので、後ろの壁紙や窓が透ける。</summary>
    public const string BlendNoteBorderHex = "#28000000";
    public bool DoubleClickToToggleView { get; set; } = true;
    /// <summary>各付箋のウィンドウをタスクバーにも表示するかどうか。</summary>
    public bool ShowNotesInTaskbar { get; set; }
    /// <summary>タスクトレイアイコンを左クリックしたときの動作。
    /// "ToggleAll"（全付箋の表示・非表示切り替え）または "NewNote"（新規付箋を追加）。</summary>
    public string TrayClickAction { get; set; } = "ToggleAll";
    public int HoverOpacityBoostPercent { get; set; } = 10;
    public int MaxNoteContentBytes { get; set; } = 1024 * 1024;
    public string StorageRoot { get; set; } = "";
    public string NotesRoot { get; set; } = "";
    public string Language { get; set; } = "ja";
    /// <summary>"Light"・"Dark"・"System"（Windows のアプリの色に合わせる）。</summary>
    public string Theme { get; set; } = "Light";

    /// <summary>
    /// 色のパレット（<see cref="ScreenPinNotes.Services.NoteAppearance.Palettes"/> の Id）。
    /// 付箋の色ピッカーと新しい付箋の既定色の見本に、このパレットの色を並べる。
    /// </summary>
    public string ColorPalette { get; set; } = ScreenPinNotes.Services.NoteAppearance.PaletteClassic;

    public const string ThemeLight = "Light";
    public const string ThemeDark = "Dark";
    public const string ThemeSystem = "System";

    /// <summary>
    /// いま暗い配色で描くか。"System" のときは Windows の「アプリ モード」を読む。
    /// 画面を描くところはどこもここを見る（Theme の文字列を直接比べない）。
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsDarkTheme => Theme switch
    {
        ThemeDark => true,
        ThemeSystem => ScreenPinNotes.Services.SystemTheme.AppsUseDarkTheme(),
        _ => false,
    };
    public string NewNoteHotkey { get; set; } = ScreenPinNotes.Services.GlobalNoteHotkey.DefaultGesture;
    /// <summary>クリップボードの内容から付箋を作るショートカット。空なら無効。</summary>
    public string ClipboardNoteHotkey { get; set; } = ScreenPinNotes.Services.GlobalNoteHotkey.DefaultClipboardGesture;
    public List<string> SearchHistory { get; set; } = new();
    public Dictionary<string, int> FontUsage { get; set; } = new();
    public TimingSettings Timings { get; set; } = new();
    public const int MaxHoverButtonDelayMs = 5000;
    public InteractionSettings Interaction { get; set; } = new();
    public LayoutSettings Layout { get; set; } = new();
    public ExternalFileSettings ExternalFile { get; set; } = new();

    // タイトルバーに付けられるアイコンパレット。「アイコンなし」は常に先頭に
    // 別途表示するのでここには含めない。settings.json で好きな絵文字に
    // 差し替えられる。
    /// <summary>
    /// 新しく作る付箋の初期値。既存の付箋の「＋」から増やしたときは、
    /// そちらの書式を引き継ぐのでこの値は使わない。
    /// </summary>
    public NoteDefaultSettings NoteDefaults { get; set; } = new();

    /// <summary>
    /// draw.io 本体の場所。空なら既定の場所（Program Files など）から探す。
    /// 持ち運び版を使っている人が settings.json で指し直せるようにしてある。
    /// </summary>
    public string DrawioPath { get; set; } = "";

    public bool SkipRegisteredFileWarnings { get; set; }
    public Dictionary<string, string> RegisteredFileHashes { get; set; } = [];

    public List<string> IconPalette { get; set; } = DefaultIconPalette();
    public int IconPaletteVersion { get; set; }

    public List<string> FavoriteIcons { get; set; } = DefaultFavoriteIcons();

    /// <summary>アイコンピッカーを開いてすぐ選べる、よく使うアイコンの初期値（1列に収まる10個）。</summary>
    public static List<string> DefaultFavoriteIcons()
        => ["📌", "📝", "⭐", "❗", "✅", "⏳", "💡", "📅", "🔥", "🐱"];

    /// <summary>1列のクイックバーになる前の初期値。手を付けていない人だけ新しい初期値へ移す。</summary>
    private static List<string> LegacyFavoriteIcons()
        => ["📝", "❗", "⭐", "☐", "🔄", "⏳", "✅", "💡", "📅", "🔍", "🐛", "🏠",
            "🐶", "🐱", "🐰", "🐧"];

    /// <summary>
    /// 外枠の色の設定を読める値にそろえる。決め打ちの3種類は表記ゆれを吸収し、
    /// それ以外は "#RRGGBB" 形式の色として通す（settings.json を直接書く人向け）。
    /// どちらでもなければグレーに戻す。既定の「なし」へ倒すと枠が消えるだけで、
    /// 書き損じたことに気付けないため、直すべき状態が見える色を選ぶ。
    /// </summary>
    public static string NormalizeNoteBorderColor(string? value)
    {
        var text = (value ?? "").Trim();
        foreach (var known in new[] { NoteBorderNone, NoteBorderGray, NoteBorderNoteColor, NoteBorderBlend })
            if (string.Equals(text, known, StringComparison.OrdinalIgnoreCase))
                return known;
        return IsHexColor(text) ? text.ToUpperInvariant() : NoteBorderGray;
    }

    private static bool IsHexColor(string text)
    {
        if (text.Length is not (4 or 7 or 9) || text[0] != '#') return false;
        for (var i = 1; i < text.Length; i++)
            if (!Uri.IsHexDigit(text[i]))
                return false;
        return true;
    }

    public static AppSettings CreateDefault()
        => new() { Language = GetDefaultLanguage(CultureInfo.CurrentUICulture) };

    public static string GetDefaultLanguage(CultureInfo culture)
        => ScreenPinNotes.Services.LocalizationService.ResolveLanguage(culture.Name);

    public static readonly (string Key, string[] Icons)[] IconGroups =
    [
        ("IconColors", ["🔴", "🟠", "🟡", "🟢", "🔵", "🟣", "🟤", "⚫", "⚪", "🟥", "🟧", "🟨", "🟩", "🟦", "🟪", "🟫", "⬛", "⬜"]),
        ("IconPriority", ["🔥", "🚨", "⚠", "❗", "‼", "⭐", "🚩"]),
        ("IconStatus", ["☐", "✅", "☑", "🔄", "⏳", "💤", "⏸", "🚧", "🏁"]),
        ("IconNotes", ["📌", "📝", "📋", "📎", "📁", "📚", "🌐"]),
        ("IconIdeas", ["💡", "🔍", "❓", "💭", "🎯", "🧪"]),
        ("IconSchedule", ["📅", "⏰", "🔔", "✉", "📞", "💬", "👤", "👥", "🗓"]),
        ("IconWork", ["💼", "🐛", "🔧", "⚙", "💻", "🖥", "🚀", "✏"]),
        ("IconDaily", ["🏠", "🛒", "📦", "💰", "☕", "🎁", "❤", "🍽", "🎵", "🔑", "🔒", "👍", "🎉", "🌟", "🌱"]),
        ("IconAnimals", ["🐶", "🐱", "🐈", "🐰", "🦊", "🐻", "🐼", "🐨", "🦦", "🐸", "🐧", "🐓", "🦉", "🦜", "🐢", "🐙", "🐝", "🦋", "🦄"]),
    ];

    public static List<string> DefaultIconPalette()
        => IconGroups.SelectMany(group => group.Icons).Distinct().ToList();

    private static List<string> LegacyIconPalette() =>
    [
        "📌", "⭐", "❗", "❓", "✅", "🔥", "💡", "📝",
        "📋", "📅", "⏰", "🔔", "🎯", "🚀", "💼", "🏠",
        "🛒", "🍽", "☕", "🎵", "📚", "✏", "🔧", "🐛",
        "💰", "📞", "✉", "🔑", "🔒", "❤", "👍", "🎉",
        "🎁", "🌟", "⚠", "🚨", "📦", "🗓", "🧪", "🌱",
    ];

    public void Normalize()
    {
        Language = ScreenPinNotes.Services.LocalizationService.ResolveLanguage(Language, "ja");
        ColorPalette = ScreenPinNotes.Services.NoteAppearance.PaletteFor(ColorPalette).Id;
        Theme = string.Equals(Theme, ThemeDark, StringComparison.OrdinalIgnoreCase) ? ThemeDark
            : string.Equals(Theme, ThemeSystem, StringComparison.OrdinalIgnoreCase) ? ThemeSystem
            : ThemeLight;
        TrayClickAction = string.Equals(TrayClickAction, "NewNote", StringComparison.OrdinalIgnoreCase) ? "NewNote" : "ToggleAll";
        RegisteredFileHashes ??= [];
        ColorDialogCustomColors ??= [];
        StorageRoot = StorageRoot?.Trim() ?? "";
        NotesRoot = NotesRoot?.Trim() ?? "";
        ReminderSound = string.IsNullOrWhiteSpace(ReminderSound) ? ScreenPinNotes.Services.ReminderSound.DefaultSound : ReminderSound.Trim();

        Timings ??= new TimingSettings();
        Interaction ??= new InteractionSettings();
        Layout ??= new LayoutSettings();
        ExternalFile ??= new ExternalFileSettings();
        FontUsage ??= new();
        NewNoteHotkey = ScreenPinNotes.Services.GlobalNoteHotkey.TryParse(NewNoteHotkey, out _, out _, out var hotkey) ? hotkey : ScreenPinNotes.Services.GlobalNoteHotkey.DefaultGesture;
        ClipboardNoteHotkey = ScreenPinNotes.Services.GlobalNoteHotkey.TryParse(ClipboardNoteHotkey, out _, out _, out var clipboardHotkey) ? clipboardHotkey : ScreenPinNotes.Services.GlobalNoteHotkey.DefaultClipboardGesture;
        SearchHistory = (SearchHistory ?? []).Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim()).Distinct(StringComparer.Ordinal).Take(30).ToList();
        if (IconPalette == null || IconPalette.Count == 0 || IconPalette.SequenceEqual(LegacyIconPalette()))
            IconPalette = DefaultIconPalette();
        // Reserve the chain symbol for external-file status, including saved palettes.
        IconPalette = IconPalette.Select(icon => icon is "🔗" or "🔗️" ? "🌐" : icon).Distinct().ToList();
        // 動物を増やすたびにここを上げる。保存済みパレットに不足分だけ配り、
        // Distinct で既にある分は二重にならない。
        if (IconPaletteVersion < 2)
        {
            IconPalette = IconPalette.Concat(IconGroups.Single(group => group.Key == "IconAnimals").Icons).Distinct().ToList();
            IconPaletteVersion = 2;
        }

        // An empty list is intentional: do not restore removed favorites.
        if (FavoriteIcons != null && FavoriteIcons.SequenceEqual(LegacyFavoriteIcons()))
            FavoriteIcons = DefaultFavoriteIcons();
        FavoriteIcons = (FavoriteIcons ?? DefaultFavoriteIcons())
            .Where(icon => !string.IsNullOrWhiteSpace(icon))
            .Select(icon => icon is "🔗" or "🔗️" ? "🌐" : icon)
            .Distinct(StringComparer.Ordinal).ToList();

        Timings.TitlePreviewDelayMs = Math.Max(0, Timings.TitlePreviewDelayMs);
        Timings.HoverButtonDelayMs = Math.Clamp(Timings.HoverButtonDelayMs, 0, MaxHoverButtonDelayMs);
        Timings.ToolbarHideDelayMs = Math.Max(0, Timings.ToolbarHideDelayMs);
        Timings.SizeOverlayDurationMs = Math.Max(0, Timings.SizeOverlayDurationMs);
        Timings.SaveDebounceMs = Math.Max(0, Timings.SaveDebounceMs);
        Timings.ContentTooltipDurationMs = Math.Max(500, Timings.ContentTooltipDurationMs);

        // 0 は「間隔を空けず毎回反映」を意味する。上限は、更新の取りこぼしが
        // 目に見えて気になり始める程度（1分）に置く。
        ExternalFile.MinRefreshIntervalMs = Math.Clamp(ExternalFile.MinRefreshIntervalMs, 0, 60_000);
        // 上限はログ1画面分としては十分すぎる行数。0だと tail の意味がなくなるため下限は1。
        ExternalFile.TailLineCount = Math.Clamp(ExternalFile.TailLineCount, 1, 100_000);
        // 下限はファイルを開いて長さを見るだけの確認を、詰めすぎない程度に置く。
        ExternalFile.PollIntervalMs = Math.Clamp(ExternalFile.PollIntervalMs, 200, 60_000);
        // 確認を止めるまでの時間。短すぎると追記の合間ごとに止まってしまう。
        ExternalFile.PollStopAfterMs = Math.Clamp(ExternalFile.PollStopAfterMs, 1000, 3_600_000);
        ExternalFile.WatcherRetryMs = Math.Clamp(ExternalFile.WatcherRetryMs, 500, 600_000);
        ExternalFile.BackgroundCheckIntervalMs = ExternalFile.BackgroundCheckIntervalMs <= 0
            ? 0 : Math.Clamp(ExternalFile.BackgroundCheckIntervalMs, 1000, 3_600_000);

        HoverOpacityBoostPercent = Math.Clamp(HoverOpacityBoostPercent, 0, 90);
        // 0 だと音が一瞬で終わり、気付けない。上限は止め忘れても鳴り続けない程度の10分。
        ReminderAlertSeconds = Math.Clamp(ReminderAlertSeconds, 1, MaxReminderAlertSeconds);
        NoteHistoryCount = Math.Clamp(NoteHistoryCount, 0, MaxNoteHistoryCount);
        MaxNoteContentBytes = Math.Max(1024, MaxNoteContentBytes);

        Interaction.SnapDistance = Math.Max(0, Interaction.SnapDistance);
        Interaction.ClickDragThresholdPx = Math.Max(0, Interaction.ClickDragThresholdPx);

        Layout.UnfoldedMinWidth = Math.Max(80, Layout.UnfoldedMinWidth);
        Layout.ResizeBorder = Math.Max(0, Layout.ResizeBorder);
        Layout.RootBorderThickness = Math.Max(0, Layout.RootBorderThickness);
        // 上限は最小幅140pxの付箋でも本文を圧迫しない範囲。0は「出さない」と
        // 見分けが付かなくなるので、消したいときは ShowTitleBarHiddenSpine を使う。
        Layout.TitleBarHiddenSpineWidth = Math.Clamp(Layout.TitleBarHiddenSpineWidth, 1, 12);
        // 上限は本文の左余白（Padding 8px）を大きく越えない範囲。これ以上ずらすと
        // 帯が本文の下に潜り込み、目印として読めなくなる。
        Layout.TitleBarHiddenSpineInset = Math.Clamp(Layout.TitleBarHiddenSpineInset, 0, 12);
        TitleBarHiddenSpineStyle = NormalizeSpineStyle(TitleBarHiddenSpineStyle);
        ImageOnlySpineStyle = NormalizeImageOnlySpineStyle(ImageOnlySpineStyle);
        // 上限は付箋の高さが最小のとき（畳んだ1行）でも輪郭が破綻しない範囲。
        Layout.NoteCornerRadius = Math.Clamp(Layout.NoteCornerRadius, 0, 16);
        NoteBorderColor = NormalizeNoteBorderColor(NoteBorderColor);
        // 新規付箋の幅の既定値を 260 から 540 に広げた。settings.json には旧既定値も
        // 保存されているので、手を入れていない 260 だけを新しい既定値へ移す。
        if (Layout.DefaultsVersion < 1)
        {
            if (Layout.DefaultNoteWidth == 260)
                Layout.DefaultNoteWidth = 540;
            Layout.DefaultsVersion = 1;
        }
        Layout.DefaultNoteWidth = Math.Max(Layout.UnfoldedMinWidth, Layout.DefaultNoteWidth);
        Layout.DefaultNoteHeight = Math.Max(80, Layout.DefaultNoteHeight);

        NoteDefaults ??= new NoteDefaultSettings();
        NoteDefaults.ColorKey = Blank(NoteDefaults.ColorKey) ? "yellow" : NoteDefaults.ColorKey.Trim();
        NoteDefaults.FontFamily = Blank(NoteDefaults.FontFamily) ? "Yu Gothic UI" : NoteDefaults.FontFamily.Trim();
        // 本文サイズの上下限は付箋側の A- / A+ と同じにそろえる。
        NoteDefaults.FontSize = Math.Clamp(NoteDefaults.FontSize, 8, 48);
        NoteDefaults.Icon ??= "";
    }

    private static bool Blank(string? value) => string.IsNullOrWhiteSpace(value);

    // 知らない値は既定（端から離す方）に倒す。settings.json を手で書き替えて
    // 綴りを間違えたときに、帯そのものが消えるより分かりやすい。
    private static string NormalizeSpineStyle(string? value)
        => string.Equals(value?.Trim(), SpineStyleEdge, StringComparison.OrdinalIgnoreCase)
            ? SpineStyleEdge
            : SpineStyleInset;

    // 同じく、知らない値は既定（帯のぶんを空ける）に倒す。
    private static string NormalizeImageOnlySpineStyle(string? value)
    {
        var trimmed = value?.Trim();
        foreach (var known in new[] { ImageSpineOverlay, ImageSpineHidden })
            if (string.Equals(trimmed, known, StringComparison.OrdinalIgnoreCase))
                return known;
        return ImageSpineGutter;
    }
}

/// <summary>新しい付箋の初期値。</summary>
public sealed class NoteDefaultSettings
{
    public string ColorKey { get; set; } = "yellow";
    public string FontFamily { get; set; } = "Yu Gothic UI";
    public double FontSize { get; set; } = 13;
    public string Icon { get; set; } = "";
    public bool TitleBarHidden { get; set; }
}

/// <summary>待ち時間。動きそのものの長さは Services.Motion で決める。</summary>
public sealed class TimingSettings
{
    public int TitlePreviewDelayMs { get; set; } = 500;
    /// <summary>
    /// マウスを乗せてから、タイトルバーのボタンや、タイトルバーを隠した付箋の
    /// ホバーボタンを出すまでの時間。
    /// すぐ出すと、付箋を掴もうとした場所に割り込んで誤って押してしまう。0 ですぐ出す。
    /// </summary>
    public int HoverButtonDelayMs { get; set; } = 500;
    public int ToolbarHideDelayMs { get; set; } = 180;
    public int SizeOverlayDurationMs { get; set; } = 900;
    public int SaveDebounceMs { get; set; } = 800;
    /// <summary>
    /// 本文のツールチップ（「ダブルクリックして編集」）を出しておく時間。WPF の既定では
    /// マウスが本文の上にある間ずっと出たままになり、読んでいる文字を隠してしまう。
    /// </summary>
    public int ContentTooltipDurationMs { get; set; } = 2000;
}

public sealed class InteractionSettings
{
    public double SnapDistance { get; set; } = 10;
    public double ClickDragThresholdPx { get; set; } = 4;
}

/// <summary>外部ファイル連動（自動更新・tail表示）に関する設定。</summary>
public sealed class ExternalFileSettings
{
    /// <summary>
    /// FileSystemWatcher の通知から実際に読み直すまでの最短間隔。
    /// 短時間に何度も書き換わるファイル（保存ソフトの中間状態、育つログなど）を
    /// 見ているときに、間隔より短い連続更新をまとめて1回の読み直しに抑える。
    /// </summary>
    public int MinRefreshIntervalMs { get; set; } = 1000;
    /// <summary>tail 表示のときに末尾から読み込む行数。</summary>
    public int TailLineCount { get; set; } = 200;
    /// <summary>
    /// ファイルの長さと更新日時を確かめる間隔。書き手が開いたまま追記するファイルは、
    /// 閉じるまで FileSystemWatcher に通知が来ないことがあるため、監視と併用する。
    /// </summary>
    public int PollIntervalMs { get; set; } = 1000;
    /// <summary>
    /// この時間ずっと変化が無ければ、その付箋の確認を止める。監視の通知、
    /// 付箋へのマウスオーバー、付箋のアクティブ化で確認を再開する。
    /// ただし <see cref="PollWhileWriterHoldsOpen"/> のとき、書き手がファイルを
    /// 開いたままなら止めない。
    /// </summary>
    public int PollStopAfterMs { get; set; } = 60_000;
    /// <summary>
    /// ほかのプロセスがファイルを開いたままの間は、変化が無くても確認を続ける。
    /// 通知が届かないのはまさにその状態なので、止めると更新に気付けなくなる。
    /// 止めようとするたびに1回だけ Windows に開いているプロセスを尋ねる
    /// （<see cref="ScreenPinNotes.Services.FileHolders"/>）。
    /// </summary>
    public bool PollWhileWriterHoldsOpen { get; set; } = true;
    /// <summary>
    /// 変更の監視が止まったとき（通知があふれた、ネットワークドライブが切れた、
    /// フォルダが無い・消えたなど）に、監視を作り直すまで待つ時間。作り直せるまで繰り返す。
    /// </summary>
    public int WatcherRetryMs { get; set; } = 5000;
    /// <summary>
    /// tail 表示でない外部ファイルも、この間隔で長さと更新日時を確かめる（0 で確かめない）。
    /// 変更通知に対応していないネットワーク共有などでは、監視だけでは更新に気付けないため。
    /// ファイルは開かずにディレクトリの情報だけを読むので、書き手の邪魔をしない。
    /// </summary>
    public int BackgroundCheckIntervalMs { get; set; } = 30_000;
}

public sealed class LayoutSettings
{
    public double UnfoldedMinWidth { get; set; } = 140;
    public double ResizeBorder { get; set; } = 5;
    public double RootBorderThickness { get; set; } = 1;
    /// <summary>タイトルバーを隠している付箋の左端に出す帯の太さ。</summary>
    public double TitleBarHiddenSpineWidth { get; set; } = 3;
    /// <summary>
    /// 帯を付箋の左端から何ピクセル離すか。帯から本文までも同じだけ空け、帯を左右の
    /// 真ん中に置く。既定の8pxは、帯の無い付箋の本文の余白と同じ。
    /// <see cref="AppSettings.SpineStyleInset"/> のときだけ使う。
    /// </summary>
    public double TitleBarHiddenSpineInset { get; set; } = 8;
    /// <summary>
    /// 付箋の四隅の丸み。0 なら角のままにする。既定は Windows 11 の窓に合わせて 8。
    /// 透明な窓なので DWM の角丸と影は使えず、RootBorder の角丸で描く。
    /// </summary>
    public double NoteCornerRadius { get; set; } = 8;
    public double NewNoteBaseX { get; set; } = 150;
    public double NewNoteBaseY { get; set; } = 150;
    public double NewNoteCascadeStep { get; set; } = 20;
    public double NewNoteNearCursorOffset { get; set; } = 12;
    public double DefaultNoteWidth { get; set; } = 540;
    /// <summary>既定値を変えたとき、保存済みの旧既定値を新しい値へ移すための版数。</summary>
    public int DefaultsVersion { get; set; }
    public double DefaultNoteHeight { get; set; } = 220;
}
