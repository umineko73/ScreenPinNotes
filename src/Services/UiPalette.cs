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
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace ScreenPinNotes.Services;

/// <summary>
/// 付箋そのものの色を除く、画面の色と角の丸みを決める唯一の場所。メニュー・ピッカー・ツールバー・
/// 設定・一覧・ダイアログはここから色を取る。ダークは「地 → 浮く面 → 操作部品」の順に明るくなる。
/// </summary>
public sealed class UiPalette
{
    /// <summary>ダイアログの地。</summary>
    public required Color Window { get; init; }
    /// <summary>設定や一覧のように、カードを浮かせる画面の地。</summary>
    public required Color Page { get; init; }
    /// <summary>浮く面。メニュー・ピッカー・ツールバー・カード・通知・ツールチップ。</summary>
    public required Color Card { get; init; }
    public required Color CardBorder { get; init; }
    /// <summary>ボタン・入力欄の地。</summary>
    public required Color Control { get; init; }
    /// <summary>カードの上に置くボタン・入力欄の地。</summary>
    public required Color ControlOnCard { get; init; }
    /// <summary>操作部品と浮く面の縁。</summary>
    public required Color Border { get; init; }
    public required Color Divider { get; init; }
    public required Color Hover { get; init; }
    public required Color Footer { get; init; }
    public required Color Text { get; init; }
    public required Color Muted { get; init; }
    public required Color Accent { get; init; }
    public required Color OnAccent { get; init; }
    public required Color Danger { get; init; }
    public required Color Thumb { get; init; }
    public required Color SwitchOff { get; init; }

    public static UiPalette Dark { get; } = new()
    {
        Window = Rgb(0x202020), Page = Rgb(0x202020), Card = Rgb(0x2B2B2B), CardBorder = Rgb(0x1D1D1D),
        Control = Rgb(0x373737), ControlOnCard = Rgb(0x373737), Border = Rgb(0x4A4A4A), Divider = Rgb(0x3A3A3A),
        Hover = Rgb(0x444444), Footer = Rgb(0x1C1C1C), Text = Rgb(0xEEEEEE), Muted = Rgb(0xABABAB),
        Accent = Rgb(0x4CC2FF), OnAccent = Rgb(0x000000), Danger = Rgb(0xD13438),
        Thumb = Rgb(0x929292), SwitchOff = Rgb(0xCFCFCF),
    };

    public static UiPalette Light { get; } = new()
    {
        Window = Rgb(0xFFFFFF), Page = Rgb(0xF3F3F3), Card = Rgb(0xFFFFFF), CardBorder = Rgb(0xE5E5E5),
        Control = Rgb(0xFFFFFF), ControlOnCard = Rgb(0xFBFBFB), Border = Rgb(0xD1D1D1), Divider = Rgb(0xEAEAEA),
        Hover = Rgb(0xF0F0F0), Footer = Rgb(0xF0F0F0), Text = Rgb(0x1B1B1B), Muted = Rgb(0x616161),
        Accent = Rgb(0x005FB8), OnAccent = Rgb(0xFFFFFF), Danger = Rgb(0xC42B1C),
        Thumb = Rgb(0x777777), SwitchOff = Rgb(0x5D5D5D),
    };

    public static UiPalette For(bool dark) => dark ? Dark : Light;

    /// <summary>ボタン・入力欄・メニューの行など、押したり入力したりする部品の角。</summary>
    public static CornerRadius ControlRadius { get; } = new(4);
    /// <summary>メニュー・カード・ピッカー・通知など、浮く面の角。付箋本体の角は設定で決まる。</summary>
    public static CornerRadius FlyoutRadius { get; } = new(8);

    public static SolidColorBrush Brush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Color Rgb(int value) => Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
}
