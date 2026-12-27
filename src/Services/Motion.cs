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
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using CheckBox = System.Windows.Controls.CheckBox;

namespace ScreenPinNotes.Services;

/// <summary>
/// 画面の動きの決まりを置く唯一の場所。時間は役割ごとの3種類、緩急は1種類だけを使う。
/// Windows の「アニメーション効果」がオフのときは動かさず、すぐ終わりの状態にする。
/// </summary>
public static class Motion
{
    /// <summary>小さな部品の反応（アイコンの拡大、スイッチのつまみ）。</summary>
    public static TimeSpan Fast { get; } = TimeSpan.FromMilliseconds(110);
    /// <summary>面や付箋そのものの変化（折りたたみ・展開、出入り）。</summary>
    public static TimeSpan Normal { get; } = TimeSpan.FromMilliseconds(150);
    /// <summary>読み終えたお知らせが薄れて消えるまで。</summary>
    public static TimeSpan Slow { get; } = TimeSpan.FromMilliseconds(350);

    /// <summary>動き出しが速く、終わりで緩む。</summary>
    public static IEasingFunction Ease { get; } = CreateEase();

    /// <summary>テストで Windows の設定を変えずに切り替えるための差し替え口。</summary>
    internal static Func<bool>? Override { get; set; }

    /// <summary>Windows の設定 → アクセシビリティ → 視覚効果 → アニメーション効果。</summary>
    public static bool Enabled => Override?.Invoke() ?? SystemParameters.ClientAreaAnimation;

    /// <summary>
    /// 値を <paramref name="to"/> まで動かす。<paramref name="from"/> を省くと今の値から動く。
    /// 動きがオフなら、その場で終わりの値にして <paramref name="completed"/> を呼ぶ。
    /// </summary>
    public static void Animate(IAnimatable target, DependencyProperty property, double? from, double to,
        TimeSpan duration, Action? completed = null)
    {
        if (!Enabled)
        {
            target.BeginAnimation(property, null);
            ((DependencyObject)target).SetCurrentValue(property, to);
            completed?.Invoke();
            return;
        }
        var animation = new DoubleAnimation { From = from, To = to, Duration = duration, EasingFunction = Ease };
        // Completed は BeginAnimation の前に購読しないと発火しない（始めた時点で凍結される）。
        if (completed != null) animation.Completed += (_, _) => completed();
        target.BeginAnimation(property, animation);
    }

    private static IEasingFunction CreateEase()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        ease.Freeze(); // 画面のスレッドが違っても使えるようにする
        return ease;
    }

    // ─── スイッチのつまみ ────────────────────────────────────────

    /// <summary>
    /// スイッチのつまみに付けると、切り替えたときに反対側から滑る。置き場所はテンプレートの
    /// トリガーが決め、ここでは見た目のずれだけを動かすので、途中で止まっても位置は狂わない。
    /// </summary>
    public static readonly DependencyProperty SlideWithSwitchProperty = DependencyProperty.RegisterAttached(
        "SlideWithSwitch", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnSlideWithSwitchChanged));

    public static bool GetSlideWithSwitch(DependencyObject target) => (bool)target.GetValue(SlideWithSwitchProperty);
    public static void SetSlideWithSwitch(DependencyObject target, bool value) => target.SetValue(SlideWithSwitchProperty, value);

    private static void OnSlideWithSwitchChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not FrameworkElement knob || e.NewValue is not true) return;
        RoutedEventHandler slide = (_, _) => SlideKnob(knob);
        // 画面に出てから切り替えを見る。開いた直後の値の設定では動かない。
        knob.Loaded += (_, _) =>
        {
            if (knob.TemplatedParent is not CheckBox box) return;
            box.Checked -= slide;
            box.Unchecked -= slide;
            box.Checked += slide;
            box.Unchecked += slide;
        };
    }

    private static void SlideKnob(FrameworkElement knob)
    {
        if (knob.TemplatedParent is not CheckBox box || VisualTreeHelper.GetParent(knob) is not FrameworkElement track) return;
        if (knob.RenderTransform is not TranslateTransform { IsFrozen: false } shift)
            knob.RenderTransform = shift = new TranslateTransform();
        // 左右の余白は同じ。止まる場所どうしの間隔だけずらした所から、0 へ戻す。
        var inset = Math.Max(knob.Margin.Left, knob.Margin.Right);
        var travel = track.ActualWidth - 2 * inset - knob.ActualWidth;
        if (!knob.IsVisible || travel <= 0) return;
        Animate(shift, TranslateTransform.XProperty, shift.X + (box.IsChecked == true ? -travel : travel), 0, Fast);
    }
}

/// <summary>メニューの出入りの動き。Windows の設定が変わると、開いたままの画面にも効く。</summary>
public sealed class PopupMotionConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Motion.Enabled ? PopupAnimation.Fade : PopupAnimation.None;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
