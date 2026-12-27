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

    // 知らせそのものは消さない。点滅させずに色を出したままにし、クリックで止められる。
    [WpfTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReminderFlash_StaysLitInsteadOfPulsingWhenMotionIsOff(bool enabled)
    {
        WpfApplicationFixture.Ensure();
        using var _ = new MotionScope(enabled);
        using var note = new NoteScope(new StickyNote());
        var flash = (Border)note.Window.FindName("ReminderFlashBorder");
        note.Window.FlashForReminder(TimeSpan.FromSeconds(30));
        var seen = new List<double>();
        for (var i = 0; i < 12; i++) { await Task.Delay(50); seen.Add(flash.Opacity); }
        if (enabled) Assert.True(seen.Max() - seen.Min() > 0.3, string.Join(" ", seen));
        else Assert.All(seen, opacity => Assert.Equal(1.0, opacity));
        note.Call("StopFlashes");
        Assert.False(flash.HasAnimatedProperties);
        Assert.Equal(0.0, flash.Opacity);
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
        public object? Field(string name) => typeof(StickyNoteWindow).GetField(name, Private)!.GetValue(Window);

        public void Dispose()
        {
            Window.Close();
            if (System.IO.Directory.Exists(_root)) System.IO.Directory.Delete(_root, true);
        }
    }
}
