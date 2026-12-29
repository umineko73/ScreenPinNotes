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

using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ScreenPinNotes.Models;
using ScreenPinNotes.Services;
using ScreenPinNotes.ViewModels;
using ScreenPinNotes.Views;

namespace ScreenPinNotes.Tests;

public class MotionTests
{
    /// <summary>終わったら、テスト全体の決まり（動かす）へ戻す。</summary>
    private sealed class MotionScope : IDisposable
    {
        private readonly Func<bool>? _previous = Motion.Override;
        public MotionScope(bool enabled) => Motion.Override = () => enabled;
        public void Dispose() => Motion.Override = _previous;
    }

    [WpfTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Animate_JumpsToTheEndWhenMotionIsOff(bool enabled)
    {
        using var _ = new MotionScope(enabled);
        var border = new Border { Opacity = 1 };
        var completed = 0;
        Motion.Animate(border, UIElement.OpacityProperty, 1, 0, TimeSpan.FromSeconds(30), () => completed++);
        Assert.Equal(enabled, border.HasAnimatedProperties);
        Assert.Equal(enabled ? 0 : 1, completed);
        Assert.Equal(enabled ? 1.0 : 0.0, border.Opacity);
    }

    // 途中で設定がオフになっても、前の動きを残さず終わりの値にする。
    [WpfFact]
    public void Animate_ReplacesARunningAnimationWhenMotionTurnsOff()
    {
        using var _ = new MotionScope(true);
        var scale = new ScaleTransform(1, 1);
        Motion.Animate(scale, ScaleTransform.ScaleXProperty, null, 2, TimeSpan.FromSeconds(30));
        Assert.True(scale.HasAnimatedProperties);
        Motion.Override = () => false;
        Motion.Animate(scale, ScaleTransform.ScaleXProperty, null, 1.5, TimeSpan.FromSeconds(30));
        Assert.False(scale.HasAnimatedProperties);
        Assert.Equal(1.5, scale.ScaleX);
    }

    // 折りたたみの設定がオンでも、Windows の設定がオフならすぐに終わる。
    [WpfFact]
    public void Folding_FinishesAtOnceWhenMotionIsOff()
    {
        WpfApplicationFixture.Ensure();
        using var _ = new MotionScope(false);
        using var note = new NoteScope(new StickyNote { Width = 320, Height = 260 });
        note.Call("ToggleFold", [null]);
        Assert.True(note.Window.ViewModel.IsFolded);
        Assert.False((bool)note.Field("_isFoldAnimationRunning")!);
        Assert.True(note.Window.Height < 100);
        note.Call("ToggleFold", [null]);
        Assert.False((bool)note.Field("_isFoldAnimationRunning")!);
        Assert.Equal(260, note.Window.Height, 1.0);
        Assert.Equal(260, note.Window.ViewModel.Model.Height, 1.0);
    }

    // 数回だけ色が動いて静まり、縁・ベル・薄い色は止めるまで残る。動きがオフなら初めから静まった姿にする。
    [WpfTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReminderHighlight_SettlesAndStaysUntilStopped(bool enabled)
    {
        WpfApplicationFixture.Ensure();
        using var _ = new MotionScope(enabled);
        using var note = new NoteScope(new StickyNote());
        var flash = (Border)note.Window.FindName("ReminderFlashBorder");
        var tint = (Border)note.Window.FindName("ReminderTint");
        note.Window.FlashForReminder();
        var seen = new List<double>();
        for (var i = 0; i < 12; i++) { await Task.Delay(50); seen.Add(tint.Opacity); }
        if (enabled) Assert.True(seen.Max() - seen.Min() > 0.1, string.Join(" ", seen));
        else Assert.All(seen, opacity => Assert.Equal(StickyNoteWindow.ReminderTintRest, opacity));
        await Task.Delay(enabled ? 2600 : 0);
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal((StickyNoteWindow.ReminderTintRest, 1.0), (tint.Opacity, flash.Opacity));
            await Task.Delay(50);
        }
        note.Call("StopFlashes");
        Assert.False(flash.HasAnimatedProperties);
        Assert.Equal((0.0, 0.0), (tint.Opacity, flash.Opacity));
    }

    [WpfTheory]
    [InlineData(true, PopupAnimation.Fade)]
    [InlineData(false, PopupAnimation.None)]
    public void Submenus_FadeOnlyWhenMotionIsOn(bool enabled, PopupAnimation expected)
    {
        WpfApplicationFixture.Ensure();
        using var _ = new MotionScope(enabled);
        var menu = TrayMenu.Build([new TrayMenuEntry("Item", () => { })], dark: true);
        menu.IsOpen = true;
        try
        {
            menu.UpdateLayout();
            var item = menu.Items.OfType<MenuItem>().First();
            item.ApplyTemplate();
            Assert.Equal(expected, ((Popup)item.Template.FindName("PART_Popup", item)).PopupAnimation);
        }
        finally { menu.IsOpen = false; }
    }

    // つまみは切り替えたときだけ滑る。画面を開いた直後と、動きがオフのときは動かない。
    [WpfTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SwitchKnob_SlidesOnlyWhenToggled(bool enabled)
    {
        WpfApplicationFixture.Ensure();
        using var _ = new MotionScope(enabled);
        var window = new Window { Width = 200, Height = 120, ShowActivated = false };
        window.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/ScreenPinNotes;component/Resources/SettingsStyles.xaml"),
        });
        ControlTheme.Apply(window, false);
        var box = new CheckBox { Content = new TextBlock { Text = "x" }, IsChecked = true };
        box.SetResourceReference(FrameworkElement.StyleProperty, "SettingsSwitch");
        window.Content = box;
        try
        {
            window.Show();
            window.UpdateLayout();
            await Task.Delay(50);
            var knob = (FrameworkElement)box.Template.FindName("Knob", box);
            bool Moving() => knob.RenderTransform is TranslateTransform { HasAnimatedProperties: true };
            double Left() => knob.TranslatePoint(new Point(0, 0), box).X;
            Assert.False(Moving());
            var on = Left();

            // 描かれる瞬間ごとの位置を集める。値は描画の直前に決まるので、切り替えた直後には読まない。
            var drawn = new List<double>();
            EventHandler record = (_, _) => drawn.Add(Left());
            box.IsChecked = false;
            window.UpdateLayout();
            Assert.Equal(enabled, Moving());
            CompositionTarget.Rendering += record;
            try { await Task.Delay(Motion.Fast); }
            finally { CompositionTarget.Rendering -= record; }
            // 動くときは、今までいた場所の近くから始まる（一瞬で反対側へ飛ばない）。
            Assert.NotEmpty(drawn);
            if (enabled) Assert.True(drawn[0] > on - 10, string.Join(" ", drawn));
            else Assert.All(drawn, x => Assert.Equal(on - 16, x, 0.5));
            await Task.Delay(Motion.Fast + TimeSpan.FromMilliseconds(150));
            Assert.Equal(on - 16, Left(), 0.5);
        }
        finally { window.Close(); }
    }

    // 出すときはすぐ押せて、消えかけのときは押せない。終わったら元の不透明度に戻る。
    [WpfFact]
    public async Task SetVisible_FadesAndIgnoresClicksWhileLeaving()
    {
        using var _ = new MotionScope(true);
        var button = new Button { Content = "x", Opacity = 0.5, Visibility = Visibility.Collapsed };
        var window = new Window { Width = 200, Height = 120, ShowActivated = false, Content = new Grid { Children = { button } } };
        try
        {
            window.Show();
            Motion.SetVisible(button, true);
            Assert.Equal(Visibility.Visible, button.Visibility);
            Assert.True(button.IsHitTestVisible);
            Assert.True(button.HasAnimatedProperties);
            ReminderSoundTests.PumpUntil(() => !button.HasAnimatedProperties, TimeSpan.FromSeconds(5));
            Assert.Equal(0.5, button.Opacity);

            Motion.SetVisible(button, false);
            Assert.Equal(Visibility.Visible, button.Visibility);
            Assert.False(button.IsHitTestVisible);

            // 消えかけで戻ってきたら、そのまま出し直す。前の「消し終わり」に消されない。
            await Task.Delay(30);
            Motion.SetVisible(button, true);
            Assert.True(button.IsHitTestVisible);
            await Task.Delay(400);
            Assert.Equal(Visibility.Visible, button.Visibility);
            Assert.Equal(0.5, button.Opacity);

            Motion.SetVisible(button, false);
            ReminderSoundTests.PumpUntil(() => button.Visibility == Visibility.Collapsed, TimeSpan.FromSeconds(5));
            Assert.Equal(Visibility.Collapsed, button.Visibility);

            Motion.Override = () => false;
            Motion.SetVisible(button, true);
            Assert.False(button.HasAnimatedProperties);
            Assert.Equal(0.5, button.Opacity);
            Motion.SetVisible(button, false);
            Assert.Equal(Visibility.Collapsed, button.Visibility);
        }
        finally { window.Close(); }
    }

    // タイトルバーを隠した付箋のアイコンは、ボタンが出入りしている間も出たまま。
    [WpfTheory]
    [InlineData("🦊")]
    [InlineData("")]
    public async Task HoverButtons_FadeWhileTheIconStays(string icon)
    {
        WpfApplicationFixture.Ensure();
        using var _ = new MotionScope(true);
        using var note = new NoteScope(new StickyNote { IsTitleBarHidden = true, Icon = icon, Width = 320, Height = 200 });
        var overlay = (Grid)note.Window.FindName("TitleBarOverlay");
        var actions = (StackPanel)note.Window.FindName("TitleBarOverlayActions");
        void Hover(bool on)
        {
            // 本物のマウスの代わりに、掴んでいる印でボタンを出す条件をそろえる。
            note.Set("_hoverButtonsReady", on);
            note.Set("_isDragging", on);
            note.Call("UpdateTitleBarOverlayVisibility");
        }
        void IconStays()
        {
            if (icon.Length == 0) return;
            Assert.Equal(Visibility.Visible, overlay.Visibility);
            Assert.Equal(1.0, overlay.Opacity);
            Assert.True(overlay.IsHitTestVisible);
        }

        Hover(true);
        Assert.Equal(Visibility.Visible, overlay.Visibility);
        Assert.True(actions.HasAnimatedProperties);
        IconStays();
        await Task.Delay(400);
        Assert.Equal(1.0, actions.Opacity);
        Assert.Equal(1.0, overlay.Opacity);

        Hover(false);
        Assert.False(actions.IsHitTestVisible);
        Assert.Equal(icon.Length > 0, overlay.IsHitTestVisible);
        IconStays();
        await Task.Delay(400);
        Assert.Equal(Visibility.Collapsed, actions.Visibility);
        Assert.Equal(icon.Length > 0 ? Visibility.Visible : Visibility.Collapsed, overlay.Visibility);
        IconStays();
    }

    // 閉じ始めた時点で後始末ができ、消えかけのうちに開き直しても開いたままになる。
    [WpfFact]
    public async Task FadingPopup_ReportsDismissalAtOnceAndCanBeReopened()
    {
        WpfApplicationFixture.Ensure();
        using var _ = new MotionScope(true);
        var popup = new FadingPopup { Child = new Border { Width = 40, Height = 40 }, StaysOpen = true };
        int dismissed = 0, closed = 0;
        popup.Dismissed += (_, _) => dismissed++;
        popup.Closed += (_, _) => closed++;
        Assert.Equal(PopupAnimation.Fade, popup.PopupAnimation);
        popup.IsOpen = true;
        await Task.Delay(300);
        popup.IsOpen = false;
        Assert.Equal(1, dismissed);
        Assert.Equal(0, closed);
        popup.IsOpen = true;
        await Task.Delay(400);
        Assert.True(popup.IsOpen);
        Assert.NotNull(PresentationSource.FromVisual(popup.Child));
        popup.IsOpen = false;
        await Task.Delay(400);
        Assert.Equal(2, dismissed);
        Assert.Null(PresentationSource.FromVisual(popup.Child));
    }

    [WpfTheory]
    [InlineData(true, PopupAnimation.Fade)]
    [InlineData(false, PopupAnimation.None)]
    public void Popups_FollowTheMotionSetting(bool enabled, PopupAnimation expected)
    {
        WpfApplicationFixture.Ensure();
        using var _ = new MotionScope(enabled);
        using var note = new NoteScope(new StickyNote());
        foreach (var name in new[] { "EditToolbarPopup", "FormatToolbarPopup", "TitlePreviewPopup" })
            Assert.Equal(expected, ((Popup)note.Window.FindName(name)).PopupAnimation);
        foreach (var name in new[] { "_colorPopup", "_fontPopup", "_iconPopup" })
            Assert.Equal(expected, ((Popup)note.Field(name)!).PopupAnimation);

        var menu = TrayMenu.Build([new TrayMenuEntry("Item", () => { })], dark: false);
        // 本体と同じくアプリ全体のリソースに置く。メニュー自身のリソースは見てもらえない。
        var resources = Application.Current.Resources;
        Motion.ApplyToMenus(resources);
        menu.IsOpen = true;
        try
        {
            var popup = (Popup)typeof(ContextMenu).GetField("_parentPopup", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(menu)!;
            Assert.Equal(expected, popup.PopupAnimation);
        }
        finally
        {
            menu.IsOpen = false;
            resources.Remove(SystemParameters.MenuPopupAnimationKey);
            resources.Remove(SystemParameters.ToolTipPopupAnimationKey);
        }
    }

    // 取り消しは消えるのを待たずに行い、消えかけの通知は押せない。
    [WpfTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void UndoToast_RunsTheActionBeforeItHasFadedOut(bool enabled)
    {
        WpfApplicationFixture.Ensure();
        using var _ = new MotionScope(enabled);
        int undone = 0, closed = 0;
        var toast = UndoToast.Show("deleted", "Undo", () => undone++, dark: true);
        // 見えるのは角の丸いカードだけ。周りの影の余白は透けている。
        Assert.Equal(Colors.Transparent, Assert.IsType<SolidColorBrush>(toast.Background).Color);
        toast.Closed += (_, _) => closed++;
        toast.ActionButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal(1, undone);
        Assert.Null(UndoToast.Current);
        Assert.Equal(enabled ? 0 : 1, closed);
        Assert.False(((UIElement)toast.Content).IsHitTestVisible);
        ReminderSoundTests.PumpUntil(() => closed == 1, TimeSpan.FromSeconds(5));
        Assert.Equal(1, closed);
    }

    private sealed class NoteScope : IDisposable
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly string _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "spn-motion-" + Guid.NewGuid().ToString("N"));
        public StickyNoteWindow Window { get; }

        public NoteScope(StickyNote note)
        {
            Window = new StickyNoteWindow(new StickyNoteViewModel(note, new AppSettings { EnableFoldAnimation = true }), new StorageService(_root));
            Window.Show();
            Window.UpdateLayout();
        }

        public void Call(string method, object?[]? args = null) => typeof(StickyNoteWindow).GetMethod(method, Private)!.Invoke(Window, args);
        public void Set(string name, object? value) => typeof(StickyNoteWindow).GetField(name, Private)!.SetValue(Window, value);
        public object? Field(string name) => typeof(StickyNoteWindow).GetField(name, Private)!.GetValue(Window);

        public void Dispose()
        {
            Window.Close();
            if (System.IO.Directory.Exists(_root)) System.IO.Directory.Delete(_root, true);
        }
    }
}
