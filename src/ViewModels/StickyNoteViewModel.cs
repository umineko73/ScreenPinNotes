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

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using ScreenPinNotes.Models;
using ScreenPinNotes.Services;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;

namespace ScreenPinNotes.ViewModels;

public class StickyNoteViewModel : INotifyPropertyChanged
{
    public static IReadOnlyDictionary<string, (string Bg, string Header)> ColorPresets => NoteAppearance.Presets;

    private readonly StickyNote _model;
    private readonly AppSettings _settings;
    private bool _forceOpaque;
    private bool _isHovered;
    public StickyNote Model => _model;
    public AppSettings Settings => _settings;

    public StickyNoteViewModel(StickyNote model, AppSettings settings)
    {
        _model = model;
        _settings = settings;
        UpdateBrushes();
        RefreshReminderTime();
    }

    public string Content
    {
        get => _model.Content;
        set
        {
            _model.Content = value;
            _model.UpdatedAt = DateTime.Now;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FirstLine));
            OnPropertyChanged(nameof(DisplayTitle));
            OnPropertyChanged(nameof(TitleBarDisplayText));
            // 外部ファイルのツールチップにも最終更新の時刻を出している。
            OnPropertyChanged(nameof(TitleIconTooltip));
            OnPropertyChanged(nameof(TitleTooltip));
            // 画像1枚だけかどうかで本文の余白と、設定によっては帯の有無も変わる。
            OnPropertyChanged(nameof(IsImageOnlyContent));
            OnPropertyChanged(nameof(NoteContentPadding));
            OnPropertyChanged(nameof(TitleSpineHandleWidth));
            OnPropertyChanged(nameof(TitleSpineVisibility));
        }
    }

    public string FirstLine
    {
        get
        {
            var line = _model.Content.Split('\n').FirstOrDefault(l => l.Trim().Length > 0)?.Trim() ?? "";
            return line.Length > 0 ? line : LocalizationService.T("NoMemo");
        }
    }

    /// <summary>タイトルバーに直接入力する文字列。空なら本文の1行目にフォールバックする。</summary>
    public string Title
    {
        get => _model.Title ?? "";
        set
        {
            _model.Title = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayTitle));
            OnPropertyChanged(nameof(TitleBarDisplayText));
        }
    }

    /// <summary>タイトルバーに実際に表示する文字列（Title が空なら FirstLine）。</summary>
    public string DisplayTitle =>
        string.IsNullOrWhiteSpace(_model.Title) ? MarkdownSyntax.GetImageOnlyTarget(Content) ?? FirstLine : _model.Title!;

    /// <summary>
    /// タイトルバーの表示用テキスト。外部ファイル連動中は末尾に直近の取得日時を
    /// 添え、自動更新がいつ効いたか一目で分かるようにする（tail 監視向け）。
    /// タスクバー・トレイ・リマインダーなど他の用途では従来どおり
    /// <see cref="DisplayTitle"/> を使うので、ここでは変えない。
    /// </summary>
    public string TitleBarDisplayText =>
        _model.IsExternalContent
            ? $"{DisplayTitle} ({_model.UpdatedAt:HH:mm:ss})"
            : DisplayTitle;

    public string ColorKey
    {
        get => _model.ColorKey;
        set { _model.ColorKey = value; UpdateBrushes(); OnPropertyChanged(); }
    }

    /// <summary>カスタム配色に切り替える。null の色は今の配色から引き継ぐ。</summary>
    public void SetCustomColors(string? background, string? accent)
    {
        var (currentBackground, currentAccent) = NoteAppearance.ResolveColors(_model);
        _model.CustomBackgroundColor = NoteAppearance.NormalizeHex(background) ?? NoteAppearance.ToHex(currentBackground);
        _model.CustomAccentColor = NoteAppearance.NormalizeHex(accent) ?? NoteAppearance.ToHex(currentAccent);
        ColorKey = NoteAppearance.CustomColorKey;
    }

    /// <summary>タイトルバーに表示する絵文字。空文字ならアイコンなし。</summary>
    public string Icon
    {
        get => _model.Icon;
        set
        {
            _model.Icon = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IconVisibility));
        }
    }

    public Visibility IconVisibility =>
        string.IsNullOrEmpty(_model.Icon) ? Visibility.Collapsed : Visibility.Visible;

    public string? TitleIconTooltip =>
        _model.IsExternalContent && !string.IsNullOrWhiteSpace(_model.ExternalContentPath)
            ? $"{T("ExternalFile")} ({T("ExternalFileAutoRefresh")}):\n" +
              $"{_model.ExternalContentPath}\n" +
              $"{T("ExternalFileLastRefreshed")}: {_model.UpdatedAt:HH:mm:ss}" +
              (_isExternalPolling ? $"\n● {T("ExternalFilePolling")}" : "")
            : null;

    public string? TitleTooltip => TitleIconTooltip;

    private bool _isExternalPolling;

    /// <summary>
    /// 外部ファイルの長さと更新日時を、共有タイマーで確かめている最中か。
    /// タイトル右端の小さな丸とツールチップで知らせる。
    /// </summary>
    public bool IsExternalPolling
    {
        get => _isExternalPolling;
        set
        {
            if (_isExternalPolling == value) return;
            _isExternalPolling = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TitleIconTooltip));
            OnPropertyChanged(nameof(TitleTooltip));
        }
    }

    /// <summary>
    /// 確認中を知らせる丸の場所。外部ファイルの付箋では確認していない間も場所を空けておき、
    /// 丸が出たり消えたりしてもタイトルの文字がずれないようにする。
    /// </summary>
    public Visibility ExternalPollingIndicatorVisibility =>
        _model.IsExternalContent ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>タイトルの余白。外部ファイルの付箋では右側に丸のぶんを空ける。</summary>
    public Thickness TitleTextMargin =>
        new(4, 0, _model.IsExternalContent ? 4 + ExternalPollingIndicatorSpace : 4, 0);

    /// <summary>丸（直径6）とタイトルとの間の空きを合わせた幅。</summary>
    public const double ExternalPollingIndicatorSpace = 12;

    public Visibility ReminderVisibility =>
        _model.HasReminder ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// リマインダーの設定内容。付箋のどこをホバーしても同じものが出る。
    /// 設定が無ければ null で、ツールチップ自体が出ない。
    /// </summary>
    public string? ReminderTooltip
    {
        get
        {
            var summary = ReminderSummary.Describe(_model.Reminder, _settings.Language);
            return summary == null ? null : $"{T("ReminderStatusOn")}\n{summary}";
        }
    }

    public bool IsTopmost
    {
        get => _model.IsTopmost;
        set { _model.IsTopmost = value; OnPropertyChanged(); }
    }

    public bool IsReadOnly
    {
        get => _model.IsReadOnly;
        set
        {
            _model.IsReadOnly = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EditLockVisibility));
        }
    }

    public Visibility EditLockVisibility =>
        _model.IsReadOnly || _model.IsExternalContent ? Visibility.Visible : Visibility.Collapsed;

    public bool IsPositionSeparated
    {
        get => _model.IsPositionSeparated;
        set
        {
            _model.IsPositionSeparated = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PositionSeparatedVisibility));
        }
    }

    public Visibility PositionSeparatedVisibility =>
        _model.IsPositionSeparated ? Visibility.Visible : Visibility.Collapsed;

    public bool IsExternalContent => _model.IsExternalContent;

    /// <summary>外部ファイルを末尾追従（tail）で表示しているか。</summary>
    public bool IsExternalTailMode
    {
        get => _model.ExternalTailMode;
        set
        {
            _model.ExternalTailMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TailModeVisibility));
            OnPropertyChanged(nameof(TailModeTooltip));
        }
    }

    /// <summary>tail 表示中であることを示すタイトルバーの状態表示。</summary>
    public Visibility TailModeVisibility =>
        _model.IsExternalContent && _model.ExternalTailMode ? Visibility.Visible : Visibility.Collapsed;

    public string? TailModeTooltip =>
        _model.IsExternalContent && _model.ExternalTailMode
            ? $"{TailModeLabel()}\n{string.Format(TailModeLineCountFormat(), _settings.ExternalFile.TailLineCount)}"
            : null;

    public void ClearExternalContentPath()
    {
        _model.ExternalContentPath = null;
        _model.ExternalTailMode = false;
        _model.ExternalImageWidthOverrides.Clear();
        _isExternalPolling = false;
        OnPropertyChanged(nameof(IsExternalPolling));
        OnPropertyChanged(nameof(ExternalPollingIndicatorVisibility));
        OnPropertyChanged(nameof(TitleTextMargin));
        OnPropertyChanged(nameof(IsExternalContent));
        OnPropertyChanged(nameof(IsExternalTailMode));
        OnPropertyChanged(nameof(TailModeVisibility));
        OnPropertyChanged(nameof(TailModeTooltip));
        OnPropertyChanged(nameof(EditLockVisibility));
        OnPropertyChanged(nameof(TitleIconTooltip));
        OnPropertyChanged(nameof(TitleTooltip));
        // 言語が変わるとリマインダーの読み方も変わる。
        OnPropertyChanged(nameof(ReminderTooltip));
        OnPropertyChanged(nameof(TitleBarDisplayText));
    }

    public void SetReminder(DateTime? nextAt)
    {
        if (nextAt == null)
        {
            _model.Reminder = null;
        }
        else
        {
            _model.Reminder ??= new ReminderSettings();
            _model.Reminder.NextAt = nextAt;
            _model.Reminder.Recurrence = "None";
            _model.Reminder.LastTriggeredAt = null;
        }

        _model.UpdatedAt = DateTime.Now;
        RefreshReminder();
    }

    public void RefreshReminder()
    {
        OnPropertyChanged(nameof(ReminderVisibility));
        OnPropertyChanged(nameof(ReminderTooltip));
        RefreshReminderTime();
    }

    private string _reminderTimeText = "";
    /// <summary>時計の印の横に出す、次の予定の短い日時。リマインダーが無ければ空。</summary>
    public string ReminderTimeText => _reminderTimeText;

    private DateTime? _remindedAt;
    private string _remindedTimeText = "";
    /// <summary>知らせたあとベルの横に残す、その回の日時。1回だけのリマインダーは予定が消えるので別に持つ。</summary>
    public string RemindedTimeText => _remindedTimeText;

    public void SetRemindedAt(DateTime? at)
    {
        _remindedAt = at;
        RefreshReminderTime();
    }

    /// <summary>日時の文字を作り直す。「明日」は日付が変わると変わるので、時々呼ぶ。</summary>
    public void RefreshReminderTime()
    {
        string Short(DateTime? at) => at is { } time ? ReminderSummary.DescribeShort(time, DateTime.Now, _settings.Language) : "";
        var next = Short(_model.HasReminder ? _model.Reminder?.NextAt : null);
        if (next != _reminderTimeText)
        {
            _reminderTimeText = next;
            OnPropertyChanged(nameof(ReminderTimeText));
        }
        var reminded = Short(_remindedAt);
        if (reminded == _remindedTimeText) return;
        _remindedTimeText = reminded;
        OnPropertyChanged(nameof(RemindedTimeText));
    }

    public bool IsFolded
    {
        get => _model.IsFolded;
        set
        {
            _model.IsFolded = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FoldIcon));
            OnPropertyChanged(nameof(UsesTightImageLayout));
            OnPropertyChanged(nameof(NoteContentPadding));
            OnPropertyChanged(nameof(TitleSpineHandleWidth));
            OnPropertyChanged(nameof(ContentFontSize));
        }
    }

    public string FoldIcon => IsFolded ? UiIcons.ChevronDown : UiIcons.ChevronUp;

    public bool IsTitleBarHidden
    {
        get => _model.IsTitleBarHidden;
        set
        {
            _model.IsTitleBarHidden = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TitleBarVisibility));
            OnPropertyChanged(nameof(TitleSpineVisibility));
            OnPropertyChanged(nameof(NoteContentPadding));
            OnPropertyChanged(nameof(TitleSpineHandleWidth));
            OnPropertyChanged(nameof(NoteEditorPadding));
            OnPropertyChanged(nameof(ContentFontSize));
        }
    }

    /// <summary>
    /// 常時表示のタイトルバー。隠す設定のときは場所ごと消し、
    /// 代わりに右上のホバーオーバーレイがボタンを引き受ける。
    /// </summary>
    public Visibility TitleBarVisibility =>
        IsTitleBarHidden ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>
    /// タイトルバーを隠している付箋の左端に出す縦線。畳むとタイトルバーを
    /// 出している付箋との違いがアイコンの左右だけになり、見分けが付かない。
    /// 色や不透明度に左右されない形の手掛かりとして、TitleBarVisibility の裏返しで出す。
    /// 目印が要らない人は設定で消せる。
    /// </summary>
    public Visibility TitleSpineVisibility =>
        IsTitleBarHidden && _settings.ShowTitleBarHiddenSpine && !HidesSpineOverImage
            ? Visibility.Visible
            : Visibility.Collapsed;

    /// <summary>画像1枚だけの付箋で帯を出さない設定か。</summary>
    private bool HidesSpineOverImage =>
        IsImageOnlyContent && MatchesImageSpineStyle(AppSettings.ImageSpineHidden);

    /// <summary>画像1枚だけの付箋で、帯のぶんだけ画像を右へ寄せる設定か。</summary>
    private bool ReservesSpineGutterOverImage =>
        !IsImageOnlyContent || MatchesImageSpineStyle(AppSettings.ImageSpineGutter);

    private bool MatchesImageSpineStyle(string style) =>
        string.Equals(_settings.ImageOnlySpineStyle, style, StringComparison.OrdinalIgnoreCase);

    /// <summary>左端の縦線の太さ。設定で変えられる。</summary>
    public double TitleSpineWidth => _settings.Layout.TitleBarHiddenSpineWidth;

    /// <summary>
    /// 縦線の角の丸み。太さの半分にして両端を半円にする。端から離して置く
    /// ときだけ丸める。端に貼り付ける従来の置き方では、丸めても付箋の縁に
    /// 隠れて見えないうえ、以前の見た目をそのまま残しておきたい。
    /// </summary>
    public double TitleSpineCornerRadius =>
        UsesInsetSpine ? _settings.Layout.TitleBarHiddenSpineWidth / 2 : 0;

    /// <summary>付箋の外枠。XAML の RootBorder.BorderThickness と合わせてある。</summary>
    private const double RootBorderThickness = 1;

    /// <summary>
    /// 縦線の置き場所。従来（Edge）は左端に貼り付けるだけなので余白は要らない。
    /// Inset のときは設定ぶん右へずらし、上下も同じだけ空けて、四方に等しい
    /// 余白を持つ1本の線にする。角を大きく丸めていて、それだけでは
    /// RootBorder の角丸クリップに端が削られてしまうときは、削られる高さまで
    /// 上下を広げる（削られると端に行くほど細く見え、太さが一定にならない）。
    /// </summary>
    public Thickness TitleSpineMargin
    {
        get
        {
            if (!UsesInsetSpine) return default;

            var inset = _settings.Layout.TitleBarHiddenSpineInset;
            var vertical = Math.Max(
                inset,
                CornerClipDepth(_settings.Layout.NoteCornerRadius, RootBorderThickness + inset));
            return new Thickness(inset, vertical, 0, vertical);
        }
    }

    /// <summary>帯に重ねる持ち手（つまみ）の幅。XAML の TitleBarHiddenSpineGrip と合わせてある。</summary>
    public const double SpineGripWidth = 8;

    /// <summary>
    /// 帯にマウスが乗ったときに出す持ち手の置き場所。帯の中心に合わせ、上下は帯と同じだけ空ける。
    /// 帯だけでは「掴める所」に見えないので、点を並べたつまみで示す。
    /// </summary>
    public Thickness TitleSpineGripMargin
    {
        get
        {
            var spine = TitleSpineMargin;
            var center = SpineInset + (_settings.Layout.TitleBarHiddenSpineWidth / 2);
            var vertical = Math.Max(spine.Top, 3);
            return new Thickness(Math.Max(0, center - (SpineGripWidth / 2)), vertical, 0, vertical);
        }
    }

    /// <summary>本文の文字の手前まで、帯と左右の余白をまとめて持ち手にする。</summary>
    public double TitleSpineHandleWidth =>
        Math.Max(SpineExtent, UsesTightImageLayout
            ? NoteContentPadding.Left
            : NoteTextPadding.Left + (UsesInsetSpine ? TextInnerMargin : 0));

    private bool UsesInsetSpine =>
        !string.Equals(_settings.TitleBarHiddenSpineStyle, AppSettings.SpineStyleEdge,
            StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 半径 <paramref name="radius"/> の角丸から左へ <paramref name="x"/> の位置で、
    /// 上端が何ピクセル削られるかを返す。円弧の中心は (radius, radius) にあるので、
    /// そこからの高さの差がそのまま削られる量になる。角の外（x >= radius）なら0。
    /// </summary>
    private static double CornerClipDepth(double radius, double x)
    {
        if (radius <= 0 || x >= radius) return 0;
        // クリップは RootBorder の内側なので、外枠の分を引いた位置で見る。
        var depth = radius - Math.Sqrt((radius * radius) - ((radius - x) * (radius - x)));
        return Math.Max(0, depth - RootBorderThickness);
    }

    /// <summary>帯が出ていないときの本文の余白。XAML の既定値と合わせてある。</summary>
    private const double DefaultContentPadding = 8;

    /// <summary>
    /// 本文が画像1枚だけか。余白の詰め方が変わる。ファイルを1つ置いただけの付箋は
    /// 同じ記法でも札が本文の端に貼り付いてしまうので、画像に限る。
    /// </summary>
    public bool IsImageOnlyContent =>
        MarkdownSyntax.GetImageOnlyTarget(Content) is { } target &&
        LinkDetector.IsRenderableImageTarget(target);

    /// <summary>
    /// 画像を縁まで広げる表示か。畳んで1行になると画像ではなく画像パスの文字が
    /// 出るので、そのときは詰めない。詰めると文字が縁に貼り付き、1行ぶんの
    /// 高さも余白のぶんだけ低くなって、他の付箋と並びが揃わなくなる。
    /// </summary>
    public bool UsesTightImageLayout => IsImageOnlyContent && !IsFolded;

    /// <summary>帯の右端までの幅。帯を出していないときは0。</summary>
    private double SpineExtent =>
        TitleSpineVisibility != Visibility.Visible
            ? 0
            : SpineInset + _settings.Layout.TitleBarHiddenSpineWidth;

    private double SpineInset =>
        UsesInsetSpine ? _settings.Layout.TitleBarHiddenSpineInset : 0;

    /// <summary>
    /// 本文の余白。帯を出しているときは、帯とその手前の余白ぶんだけ左を広げ、
    /// 帯の右側にも余白と同じ間隔を残す。広げないと帯と文字が数ピクセルまで
    /// 近づき、目印ではなく本文の飾り罫のように見えてしまう。
    ///
    /// ただし本文が画像1枚だけのときは、余白を詰めて画像を目一杯見せる。
    /// 文字と違って画像は余白の中で読むものではなく、付箋を画像の額縁として
    /// 使うことのほうが多い。帯を出しているときだけ、帯とその左右の隙間ぶんを残す。
    /// </summary>
    public Thickness NoteContentPadding
    {
        get
        {
            if (UsesTightImageLayout)
            {
                // 帯の場所を空けるのは「並べる」設定のときだけ。重ねる・出さない
                // なら避けるものが無いので、四方とも縁まで詰める。
                var gutter = SpineExtent > 0 && ReservesSpineGutterOverImage
                    ? SpineExtent + SpineInset
                    : 0;
                return new Thickness(gutter, 0, 0, 0);
            }

            return NoteTextPadding;
        }
    }

    /// <summary>
    /// 本文が文字のときの余白。画像以外の本文、編集中、畳んだ1行表示で使う。
    /// </summary>
    public Thickness NoteTextPadding => new(
        SpineExtent + SpineTextGap,
        DefaultContentPadding, DefaultContentPadding, DefaultContentPadding);

    /// <summary>
    /// 帯から本文の欄までの間隔。端から離す置き方では、見た目で「付箋の端から帯まで」と
    /// 「帯から文字まで」が同じになるようにする。本文の文字は欄の内側にさらに
    /// <see cref="TextInnerMargin"/> 入って描かれるので、そのぶんを引く。
    /// 端に付ける置き方と帯が無いときは、ふだんの余白。
    /// </summary>
    private double SpineTextGap =>
        SpineExtent > 0 && UsesInsetSpine
            ? Math.Max(0, SpineInset - TextInnerMargin)
            : DefaultContentPadding;

    /// <summary>
    /// 本文の欄の内側の余白。表示中の文書の PagePadding（StickyNoteWindow の
    /// DefaultDocumentPagePadding）と、畳んだ1行の文字の Margin に合わせてある。
    /// </summary>
    private const double TextInnerMargin = 5;

    /// <summary>
    /// 編集欄の余白。編集中は画像も生の Markdown 文字列なので、本文が画像1枚でも
    /// 詰めない。詰めると文字が付箋の縁に貼り付いて読めなくなる。
    /// </summary>
    public Thickness NoteEditorPadding
    {
        get
        {
            var padding = NoteTextPadding;
            return new Thickness(padding.Left, padding.Top, padding.Right,
                Math.Max(padding.Bottom, _editorBottomReserve));
        }
    }

    private double _editorBottomReserve;

    /// <summary>
    /// 編集中、最終行の下に空ける帯の高さを決める。「編集中」と確定ボタンの置き場で、
    /// 最終行がそれらの下に隠れて選べなくなるのを防ぐ。小さな付箋では本文の欄が
    /// 潰れないよう、ウィンドウ側が減らして渡す。
    /// </summary>
    public void SetEditorBottomReserve(double value)
    {
        value = Math.Max(0, value);
        if (Math.Abs(_editorBottomReserve - value) < 0.5)
            return;

        _editorBottomReserve = value;
        OnPropertyChanged(nameof(NoteEditorPadding));
    }

    /// <summary>付箋の四隅の丸み。0 なら角のまま。</summary>
    public CornerRadius NoteCornerRadius => new(_settings.Layout.NoteCornerRadius);

    /// <summary>
    /// リマインダーの明滅枠は外枠の内側をなぞるので、そのぶん丸みを小さくする。
    /// 同じ値だと角で外枠からはみ出して見える。
    /// </summary>
    public CornerRadius NoteFlashCornerRadius =>
        new(Math.Max(0, _settings.Layout.NoteCornerRadius - 1));

    public string FontFamily
    {
        get => _model.FontFamily;
        set { _model.FontFamily = value; OnPropertyChanged(); }
    }

    public double FontSize
    {
        get => _model.FontSize;
        set
        {
            _model.FontSize = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ContentFontSize));
        }
    }

    /// <summary>タイトルバーに表示する文字のサイズ。</summary>
    public double TitleFontSize
    {
        get => _model.TitleFontSize;
        set
        {
            _model.TitleFontSize = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TitleBarHeight));
            OnPropertyChanged(nameof(TitleIconSize));
            OnPropertyChanged(nameof(ContentFontSize));
        }
    }

    /// <summary>
    /// 本文コントロールに実際に適用するフォントサイズ。
    /// タイトルバーを隠していて折りたたんだ状態では、本文の1行目が
    /// タイトルバーの代わりになるので、見た目をタイトル文字サイズに揃える。
    /// </summary>
    public double ContentFontSize =>
        IsFolded && IsTitleBarHidden ? TitleFontSize : FontSize;

    public double TitleIconSize =>
        Math.Clamp(Math.Ceiling(_model.TitleFontSize * 1.5), 20, 54);

    public int OpacityPercent
    {
        get => Math.Clamp(_model.OpacityPercent, 10, 100);
        set
        {
            _model.OpacityPercent = Math.Clamp(value, 10, 100);
            UpdateBrushes();
            OnPropertyChanged();
        }
    }

    public void SetForceOpaque(bool forceOpaque)
    {
        if (_forceOpaque == forceOpaque) return;
        _forceOpaque = forceOpaque;
        UpdateBrushes();
    }

    public void SetHovered(bool isHovered)
    {
        if (_isHovered == isHovered) return;
        _isHovered = isHovered;
        UpdateBrushes();
    }

    /// <summary>
    /// タイトルバーの高さ。文字を大きくしても切れないよう追従させる。
    /// 折りたたみ時のウィンドウ高さもこの値になる。
    /// </summary>
    public double TitleBarHeight =>
        Math.Max(28, Math.Ceiling(_model.TitleFontSize * 1.9));

    private WpfBrush _backgroundBrush = WpfBrushes.White;
    public WpfBrush BackgroundBrush
    {
        get => _backgroundBrush;
        private set { _backgroundBrush = value; OnPropertyChanged(); }
    }

    private WpfBrush _headerBrush = WpfBrushes.Orange;
    public WpfBrush HeaderBrush
    {
        get => _headerBrush;
        private set { _headerBrush = value; OnPropertyChanged(); }
    }

    // タイトルバー専用の色。HeaderBrush をそのまま帯として敷くと目立ちすぎるため、
    // 背景色へ寄せて弱めた色を使う。付箋の外枠（RootBorder）は引き続き
    // HeaderBrush そのままなので、色の手掛かり自体は失われない。
    private WpfBrush _titleBarBrush = WpfBrushes.Orange;
    public WpfBrush TitleBarBrush
    {
        get => _titleBarBrush;
        private set { _titleBarBrush = value; OnPropertyChanged(); }
    }

    // 明るくなったタイトルバーでも読めるよう、ヘッダー色を黒へ寄せた文字色
    private WpfBrush _titleBarForeground = WpfBrushes.Black;
    public WpfBrush TitleBarForeground
    {
        get => _titleBarForeground;
        private set { _titleBarForeground = value; OnPropertyChanged(); }
    }

    // 付箋の外枠。設定で「なし」「グレー」「付箋の色」または任意の色を選べる。
    private WpfBrush _noteBorderBrush = WpfBrushes.Transparent;
    public WpfBrush NoteBorderBrush
    {
        get => _noteBorderBrush;
        private set { _noteBorderBrush = value; OnPropertyChanged(); }
    }

    // リマインダーの知らせの色（NoteAppearance.ReminderBrush）と、その上のベルの色。
    private WpfBrush _reminderBrush = WpfBrushes.Transparent;
    public WpfBrush ReminderBrush
    {
        get => _reminderBrush;
        private set { _reminderBrush = value; OnPropertyChanged(); }
    }

    private WpfBrush _reminderGlyphBrush = WpfBrushes.Transparent;
    public WpfBrush ReminderGlyphBrush
    {
        get => _reminderGlyphBrush;
        private set { _reminderGlyphBrush = value; OnPropertyChanged(); }
    }

    // ホバーで出る縁。枠の色が「なじむ色」のときは付箋の外枠とそろえる。
    private bool UsesBlendBorder => string.Equals(
        _settings.NoteBorderColor, AppSettings.NoteBorderBlend, StringComparison.OrdinalIgnoreCase);
    public WpfBrush HoverButtonBorderBrush => UsesBlendBorder ? NoteBorderBrush : TitleBarForeground;
    public WpfBrush HoverOverlayBorderBrush => UsesBlendBorder ? NoteBorderBrush : HeaderBrush;

    private WpfBrush _textForeground = WpfBrushes.Black;
    public WpfBrush TextForeground
    {
        get => _textForeground;
        private set { _textForeground = value; OnPropertyChanged(); }
    }

    // スクロールバーのつまみ。付箋の色は自由に変えられるので、決め打ちの灰色ではなく
    // 本文の色を薄めて使う。地に馴染みつつ、どの配色でも輪郭が見える。
    private WpfBrush _scrollThumbBrush = WpfBrushes.Transparent;
    public WpfBrush ScrollThumbBrush
    {
        get => _scrollThumbBrush;
        private set { _scrollThumbBrush = value; OnPropertyChanged(); }
    }

    private WpfBrush _scrollThumbHoverBrush = WpfBrushes.Transparent;
    public WpfBrush ScrollThumbHoverBrush
    {
        get => _scrollThumbHoverBrush;
        private set { _scrollThumbHoverBrush = value; OnPropertyChanged(); }
    }

    // 付箋に置いたファイルの札の地。付箋の色は自由に変えられるので、決め打ちの灰色ではなく
    // 本文の色をごく薄めて使う。文字より少しだけ浮いて、どの配色でも札に見える。
    private WpfBrush _fileChipBackground = WpfBrushes.Transparent;
    public WpfBrush FileChipBackground
    {
        get => _fileChipBackground;
        private set { _fileChipBackground = value; OnPropertyChanged(); }
    }

    // 編集中、本文の終わりから下を少しだけ濃くする色。付箋の色は自由に選べるので、
    // 決め打ちの灰色ではなく黒をごく薄く重ねる。明るい配色では 0x14 だとクリーム色が
    // 灰色がかって見えるほど差が付いたので、その半分以下に留める。暗い配色は
    // 同じ濃さでは差が出ないので濃いめにする。
    private WpfBrush _endOfTextShadeBrush = WpfBrushes.Transparent;
    public WpfBrush EndOfTextShadeBrush
    {
        get => _endOfTextShadeBrush;
        private set { _endOfTextShadeBrush = value; OnPropertyChanged(); }
    }

    private WpfBrush EndOfTextShade()
    {
        var shade = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromArgb(UsesDarkNoteColors ? (byte)0x31 : (byte)0x0A, 0, 0, 0));
        shade.Freeze();
        return shade;
    }

    private static WpfBrush Fade(WpfBrush source, byte alpha)
    {
        if (source is not System.Windows.Media.SolidColorBrush solid)
            return source;

        var color = solid.Color;
        color.A = alpha;
        var faded = new System.Windows.Media.SolidColorBrush(color);
        faded.Freeze();
        return faded;
    }

    public void RefreshSettings()
    {
        UpdateBrushes();
        RefreshReminderTime();
        OnPropertyChanged(nameof(TitleSpineVisibility));
        OnPropertyChanged(nameof(TitleSpineWidth));
        OnPropertyChanged(nameof(TitleSpineCornerRadius));
        OnPropertyChanged(nameof(TitleSpineMargin));
        OnPropertyChanged(nameof(TitleSpineGripMargin));
        OnPropertyChanged(nameof(TitleSpineHandleWidth));
        OnPropertyChanged(nameof(NoteContentPadding));
        OnPropertyChanged(nameof(NoteEditorPadding));
        OnPropertyChanged(nameof(NoteCornerRadius));
        OnPropertyChanged(nameof(NoteFlashCornerRadius));
        OnPropertyChanged(nameof(FirstLine));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(TitleBarDisplayText));
        OnPropertyChanged(nameof(TitleIconTooltip));
        OnPropertyChanged(nameof(TitleTooltip));
        // 言語と末尾行数の設定が変わると読み方が変わる。
        OnPropertyChanged(nameof(TailModeTooltip));
    }

    private void UpdateBrushes()
    {
        var appearance = new NoteAppearance(_model, _settings, _forceOpaque, _isHovered);
        BackgroundBrush = appearance.BackgroundBrush;
        HeaderBrush = appearance.HeaderBrush;
        TitleBarBrush = appearance.TitleBarBrush;
        TitleBarForeground = appearance.TitleBarForeground;
        TextForeground = appearance.TextForeground;
        NoteBorderBrush = appearance.NoteBorderBrush;
        ReminderBrush = appearance.ReminderBrush;
        ReminderGlyphBrush = appearance.ReminderGlyphBrush;
        OnPropertyChanged(nameof(HoverButtonBorderBrush));
        OnPropertyChanged(nameof(HoverOverlayBorderBrush));
        EndOfTextShadeBrush = EndOfTextShade();
        ScrollThumbBrush = Fade(appearance.TextForeground, 0x4D);
        ScrollThumbHoverBrush = Fade(appearance.TextForeground, 0x99);
        FileChipBackground = Fade(appearance.TextForeground, 0x1F);
    }

    public bool UsesDarkNoteColors => NoteAppearance.UsesDarkColors(_model);

    private string T(string key)
        => LocalizationService.T(key, _settings.Language);

    private string TailModeLabel()
        => LocalizationService.T("ExternalTailMode", _settings.Language);

    private string TailModeLineCountFormat()
        => LocalizationService.T("ExternalTailModeLineCount", _settings.Language);

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
