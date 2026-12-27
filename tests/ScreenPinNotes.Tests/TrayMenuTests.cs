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
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using ScreenPinNotes.Services;
using ScreenPinNotes.Views;

namespace ScreenPinNotes.Tests;

/// <summary>
/// タスクトレイのメニュー。付箋の右クリックメニューと同じ WPF のメニューで、テーマに従い、
/// 主な項目には線のアイコンが付く。
/// </summary>
public class TrayMenuTests
{
    [WpfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrayMenu_UsesTheNoteMenuStyleAndTheme(bool dark)
    {
        var app = (App)WpfApplicationFixture.Ensure();
        var menu = TrayMenu.Build(app.BuildTrayMenuEntries(), dark);

        Assert.Equal(UiPalette.For(dark).Card, ((SolidColorBrush)menu.Background).Color);
        Assert.Same(menu.Resources["NoteMenuItemStyle"], menu.Resources[typeof(MenuItem)]);

        var items = menu.Items.OfType<MenuItem>().ToList();
        Assert.Contains(items, item => Equals(item.Header, LocalizationService.T("TraySettings")));
        Assert.Contains(items, item => Equals(item.Header, LocalizationService.T("TrayExit")));
        // 子メニューの「非表示の付箋」以外は、どれも線のアイコンを持つ。
        Assert.All(items.Where(item => !Equals(item.Header, LocalizationService.T("TrayHiddenNotes"))),
            item => Assert.IsType<TextBlock>(item.Icon));
        Assert.Contains(menu.Items.OfType<Separator>(), _ => true);
    }

    // メニューの中の区切り線は、型ではなく MenuItem.SeparatorStyleKey のスタイルを使う。
    // 描かれた線の色まで見ないと、標準の明るい線に戻っていても気づけない。
    [WpfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrayMenu_SeparatorIsDrawnInTheBorderColor(bool dark)
    {
        WpfApplicationFixture.Ensure();
        var separator = new Separator();
        var menu = TrayMenu.Build([new TrayMenuEntry("x", () => { }, UiIcons.Add)], dark);
        menu.Items.Add(separator);
        menu.StaysOpen = true;
        menu.IsOpen = true;
        try
        {
            menu.UpdateLayout();
            var line = Assert.IsType<Border>(VisualTreeHelper.GetChild(separator, 0));
            Assert.Equal(1, line.ActualHeight);
            Assert.Equal(UiPalette.For(dark).Border, ((SolidColorBrush)line.Background).Color);
        }
        finally { menu.IsOpen = false; }
    }

    [WpfFact]
    public void TrayMenuEntry_RunsItsActionWhenClicked()
    {
        WpfApplicationFixture.Ensure();
        var ran = false;
        var menu = TrayMenu.Build([new TrayMenuEntry("x", () => ran = true, UiIcons.Add)], dark: false);
        var item = Assert.IsType<MenuItem>(Assert.Single(menu.Items));
        item.RaiseEvent(new System.Windows.RoutedEventArgs(MenuItem.ClickEvent));
        Assert.True(ran);
    }

    [WpfFact]
    public async Task ExternalFileDialog_OutlivesTheTrayMenu()
    {
        // 持ち主を指定しないダイアログはメニューのポップアップの子になり、閉じた直後の破棄に巻き込まれていた。
        var app = (App)WpfApplicationFixture.Ensure();
        var opened = false;
        var entry = app.BuildTrayMenuEntries().Single(e => e.Header == LocalizationService.T("TrayOpenExternalNote"));
        entry = entry with { Run = entry.Run + (() => opened = true) };

        var menu = TrayMenu.Show([entry], dark: false);
        await Task.Delay(300);
        var popup = Assert.IsType<HwndSource>(System.Windows.PresentationSource.FromVisual(menu)).Handle;
        // 実際の操作と同じく、ダイアログを開く時点ではメニューがこのスレッドの前面にいる。
        SetActiveWindow(popup);
        Assert.Equal(popup, GetActiveWindow());

        var thread = GetCurrentThreadId();
        var watch = Task.Run(() =>
        {
            var found = IntPtr.Zero;
            bool Find() => (found = DialogOn(thread, visible: false)) != IntPtr.Zero;
            if (!SpinWait.SpinUntil(Find, 10_000)) return (Owner: IntPtr.Zero, MenuGone: false, Alive: false, Topmost: false);
            var owner = GetWindow(found, 4); // GW_OWNER
            // 破棄に巻き込まれた選択画面はプロセスごと落とすことがある。先に切り離し、検証の失敗として報告する。
            if (owner == popup) SetWindowLongPtr(found, -8, IntPtr.Zero); // GWLP_HWNDPARENT
            var menuGone = SpinWait.SpinUntil(() => !IsWindow(popup), 5_000);
            Thread.Sleep(300);
            var alive = IsWindow(found) && IsWindowVisible(found);
            var topmost = (GetWindowLongPtr(found, -20) & 0x8) != 0; // WS_EX_TOPMOST
            PostMessage(found, 0x0010, 0, 0); // WM_CLOSE
            return (Owner: owner, MenuGone: menuGone, Alive: alive, Topmost: topmost);
        });
        var item = Assert.IsType<MenuItem>(Assert.Single(menu.Items));
        ((IInvokeProvider)new MenuItemAutomationPeer(item)).Invoke();

        var seen = await watch.WaitAsync(TimeSpan.FromSeconds(20));
        for (var wait = Stopwatch.StartNew(); !opened && wait.ElapsedMilliseconds < 5_000;) await Task.Delay(20);
        Assert.True(opened);
        Assert.NotEqual(IntPtr.Zero, seen.Owner);
        Assert.NotEqual(popup, seen.Owner);
        Assert.True(seen.MenuGone);
        Assert.True(seen.Alive);
        Assert.True(seen.Topmost); // 最前面に固定した付箋の後ろに隠れない
        Assert.False(IsWindow(seen.Owner)); // 見えない持ち主も残らない
    }

    [WpfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Exit_ClosesTheOpenFileDialogFirst(bool withMessageBox)
    {
        // 選択画面は自分のメッセージ処理の中で動くので、閉じずに終了すると画面とプロセスが残る。
        var app = (App)WpfApplicationFixture.Ensure();
        var open = app.BuildTrayMenuEntries().Single(e => e.Header == LocalizationService.T("TrayOpenExternalNote")).Run!;
        var thread = GetCurrentThreadId();
        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        bool returned = false, returnedBeforeExit = false, forced = false;
        var exited = new TaskCompletionSource();

        var watch = Task.Run(() =>
        {
            var dialog = IntPtr.Zero;
            SpinWait.SpinUntil(() => (dialog = DialogOn(thread)) != IntPtr.Zero, 10_000);
            if (withMessageBox)
            {
                dispatcher.BeginInvoke(() => System.Windows.Forms.MessageBox.Show(
                    new Handle(dialog), "x"));
                SpinWait.SpinUntil(() => DialogOn(thread, except: dialog) != IntPtr.Zero, 5_000);
            }
            Thread.Sleep(200);
            dispatcher.BeginInvoke(() => NativeDialogs.CloseThen(() =>
            {
                returnedBeforeExit = DialogOn(thread) == IntPtr.Zero;
                exited.TrySetResult();
            }));
            // 失敗しても試験全体を止めないよう、残った画面は閉じる。
            if (SpinWait.SpinUntil(() => returned, 8_000)) return;
            forced = true;
            for (var i = 0; i < 50 && !returned; i++)
            {
                if (DialogOn(thread) is var left && left != IntPtr.Zero) PostMessage(left, 0x0010, 0, 0);
                Thread.Sleep(100);
            }
        });

        open();
        returned = true;
        await watch.WaitAsync(TimeSpan.FromSeconds(20));
        await exited.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(forced);
        Assert.True(returnedBeforeExit);
    }

    [WpfFact]
    public void Exit_WithoutADialogContinuesAtOnce()
    {
        WpfApplicationFixture.Ensure();
        var ran = false;
        NativeDialogs.CloseThen(() => ran = true);
        Assert.True(ran);
    }

    [WpfFact]
    public void ExternalFileChosenDuringExit_IsIgnored()
    {
        var app = (App)WpfApplicationFixture.Ensure();
        var field = typeof(App).GetField("_shuttingDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var file = System.IO.Path.GetTempFileName();
        var before = app.NoteWindows.Count;
        field.SetValue(app, true);
        try { app.AddExternalFileNote(file); }
        finally
        {
            field.SetValue(app, false);
            System.IO.File.Delete(file);
        }
        Assert.Equal(before, app.NoteWindows.Count);
    }

    private sealed record Handle(IntPtr Value) : System.Windows.Forms.IWin32Window
    {
        IntPtr System.Windows.Forms.IWin32Window.Handle => Value;
    }

    private static IntPtr DialogOn(uint thread, bool visible = true, IntPtr except = default)
    {
        var found = IntPtr.Zero;
        EnumThreadWindows(thread, (window, _) =>
        {
            var text = new StringBuilder(64);
            GetClassName(window, text, text.Capacity);
            if (text.ToString() != "#32770" || window == except || (visible && !IsWindowVisible(window))) return true;
            found = window;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    private delegate bool WindowCallback(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint thread, WindowCallback callback, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
    [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")] private static extern IntPtr SetActiveWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
}
