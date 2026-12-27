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

    // ─── 部品の出入り ────────────────────────────────────────────

    /// <summary>出し入れの途中かどうかを見分ける印。向きを変えるたびに新しいものへ替える。</summary>
    private sealed record Fade(bool Visible);

    private static readonly DependencyProperty FadeProperty = DependencyProperty.RegisterAttached(
        "Fade", typeof(Fade), typeof(Motion), new PropertyMetadata(null));

    /// <summary>
    /// 部品を短いフェードで出し入れする。出すときはすぐ押せて、消えかけのときは押せない。
    /// 消し終わるまで Visibility は変えない（場所も空けたまま）。親が画面に出ていないとき、
    /// 動きがオフのとき、<paramref name="animate"/> が false のときは、その場で切り替える。
    /// </summary>
    public static void SetVisible(UIElement element, bool visible, bool animate = true)
    {
        var current = (Fade?)element.GetValue(FadeProperty);
        var was = current?.Visible ?? element.Visibility == Visibility.Visible;
        if (!animate || !Enabled || VisualTreeHelper.GetParent(element) is not UIElement { IsVisible: true })
        {
            element.SetValue(FadeProperty, new Fade(visible));
            FinishFade(element, visible);
            return;
        }
        if (was == visible) return; // 同じ向きなら、途中の動きを続ける

        var fade = new Fade(visible);
        element.SetValue(FadeProperty, fade);
        var full = (double)element.GetAnimationBaseValue(UIElement.OpacityProperty);
        var from = element.Visibility == Visibility.Visible ? element.Opacity : 0;
        element.IsHitTestVisible = visible;
        if (visible) element.Visibility = Visibility.Visible;
        Animate(element, UIElement.OpacityProperty, from, visible ? full : 0, Fast, () =>
        {
            if (ReferenceEquals(element.GetValue(FadeProperty), fade)) FinishFade(element, visible);
        });
    }

    private static void FinishFade(UIElement element, bool visible)
    {
        element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        element.IsHitTestVisible = visible;
        element.BeginAnimation(UIElement.OpacityProperty, null); // 元の不透明度（スタイルの値）へ戻す
    }

    /// <summary>
    /// 右クリックメニューとツールチップの出入りを、この決まりに合わせる。WPF が自分で作る
    /// ポップアップは、このキーのリソースから動きを決める。
    /// </summary>
    public static void ApplyToMenus(ResourceDictionary resources)
    {
        var animation = Enabled ? PopupAnimation.Fade : PopupAnimation.None;
        resources[SystemParameters.MenuPopupAnimationKey] = animation;
        resources[SystemParameters.ToolTipPopupAnimationKey] = animation;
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
    public static PopupMotionConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Motion.Enabled ? PopupAnimation.Fade : PopupAnimation.None;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// 短いフェードで出入りするポップアップ。<see cref="Popup.Closed"/> は消え終わってから届くので、
/// 後始末や入力先の戻しは、閉じ始めに届く <see cref="Dismissed"/> で行う（続けて打った文字を落とさない）。
/// </summary>
public sealed class FadingPopup : Popup
{
    public event EventHandler? Dismissed;

    public FadingPopup()
    {
        AllowsTransparency = true;
        SetBinding(PopupAnimationProperty, new System.Windows.Data.Binding
        {
            Path = new PropertyPath("(0)", typeof(SystemParameters).GetProperty(nameof(SystemParameters.ClientAreaAnimation))),
            Converter = PopupMotionConverter.Instance,
        });
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == IsOpenProperty && e.NewValue is false) Dismissed?.Invoke(this, EventArgs.Empty);
    }
}
