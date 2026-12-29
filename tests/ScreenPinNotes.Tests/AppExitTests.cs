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
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using ScreenPinNotes.Models;
using ScreenPinNotes.Services;
using ScreenPinNotes.Views;

namespace ScreenPinNotes.Tests;

/// <summary>
/// トレイの「終了」を、本物の App で確かめる。終了するとプロセスごと終わるので、子プロセスで動かす。
/// データは毎回作る一時フォルダだけを使う。
/// </summary>
public class AppExitTests
{
    private const string Scenario = "SPN_EXIT_CHILD";
    private const string Data = "SPN_EXIT_DATA";

    [Theory]
    [InlineData("plain")]
    [InlineData("file dialog")]
    [InlineData("reminder over file dialog")]
    [InlineData("file dialog over reminder")]
    [InlineData("save failed once")]
    [InlineData("typed while closing")]
    [InlineData("typed while closing, not savable")]
    [InlineData("sign-out called off after a failed save")]
    [InlineData("note closed while closing, not savable")]
    [InlineData("new note beside the reminder")]
    [InlineData("folded-position ghost beside the reminder, not savable")]
    public async Task Exit_EndsTheProcess(string scenario)
    {
        var folder = Directory.CreateTempSubdirectory("spn-exit-");
        try
        {
            File.WriteAllText(Path.Combine(folder.FullName, "settings.json"),
                """{"StartHidden":true,"NewNoteHotkey":"Ctrl+Alt+Shift+F9","ClipboardNoteHotkey":"Ctrl+Alt+Shift+F10"}""");
            var storage = new StorageService(folder.FullName);
            StickyNote[] saved = [new() { Title = "first", Content = "1" }, new() { Title = "second", Content = "2" }];
            storage.Save(saved);
            foreach (var note in saved)
                for (var i = 3; i > 0; i--) new NoteHistory(storage.GetNoteDirectoryPath(note.Id)).Keep("old" + i, DateTime.Now.AddDays(-i));

            var start = new ProcessStartInfo("dotnet") { RedirectStandardError = true, UseShellExecute = false };
            start.ArgumentList.Add("exec");
            start.ArgumentList.Add(typeof(AppExitTests).Assembly.Location);
            start.Environment[Scenario] = scenario;
            start.Environment[Data] = folder.FullName;
            using var child = Process.Start(start)!;
            var errors = child.StandardError.ReadToEndAsync();
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(40));
            var ended = true;
            try { await child.WaitForExitAsync(limit.Token); }
            catch (OperationCanceledException) { ended = false; child.Kill(); await child.WaitForExitAsync(); }
            var output = await errors;
            Assert.True(ended, "The process is still running. " + output);
            Assert.True(child.ExitCode == 0, output);
            Assert.True(File.Exists(Path.Combine(folder.FullName, "passed")), "The app ended too early. " + output);

            var notes = new StorageService(folder.FullName).Load();
            Assert.Equal(scenario.StartsWith("new note") ? 3 : 2, notes.Count);
            Assert.DoesNotContain(notes, n => n.IsHidden); // 終了のために閉じた付箋は、次の起動でも表示する
            if (scenario.Contains("sign-out"))
                Assert.Contains("Unhandled UI exception", File.ReadAllText(Path.Combine(folder.FullName, "logs", "app.log")));
            if (scenario == "save failed once" || scenario.Contains("sign-out")) Assert.Contains(notes, n => n.Title == "changed");
            if (scenario.StartsWith("folded"))
                Assert.Contains(notes, n => n is { Title: "changed", IsPositionSeparated: true, IsFolded: false, FoldedX: 420, FoldedY: 360 });
            if (scenario.StartsWith("typed")) Assert.Contains(notes, n => n.Content == "typed late");
            // 編集したまま終了しても、以前の内容は設定した数（既定3）に収まる。
            foreach (var note in notes.Where(n => n.Title is "first" or "second"))
            {
                var kept = new NoteHistory(storage.GetNoteDirectoryPath(note.Id)).Entries().Select(NoteHistory.Read);
                Assert.Equal(note.Content == "typed late" ? [note.Title == "first" ? "1" : "2", "old1", "old2"] : ["old1", "old2", "old3"], kept);
            }
            // 1件目の通知を閉じても、2件目は出さずに次の起動まで残す。
            if (scenario.Contains("reminder") && !scenario.StartsWith("folded")) Assert.Single(notes, n => n.Reminder?.NextAt < DateTime.Now);
        }
        finally
        {
            foreach (var file in folder.EnumerateFiles("*", SearchOption.AllDirectories)) file.Attributes = FileAttributes.Normal;
            folder.Delete(true);
        }
    }

    // ---- 子プロセス ----

    [ModuleInitializer]
    internal static void RunChild()
    {
        if (Environment.GetEnvironmentVariable(Scenario) is not { Length: > 0 } scenario) return;
        var ui = new Thread(() =>
        {
            try
            {
                // Other initializers point the data folder at the shared test folder; they have finished by now.
                Environment.SetEnvironmentVariable(StorageService.DataDirEnvVar, Environment.GetEnvironmentVariable(Data));
                var app = new App();
                app.InitializeComponent();
                var driver = new Thread(() =>
                {
                    try { Drive(app, scenario); }
                    catch (Exception e) { Fail(e); }
                }) { IsBackground = true };
                app.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(driver.Start));
                app.Run();
                Environment.Exit(0);
            }
            catch (Exception e) { Fail(e); }
        });
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start(); // Do not wait here: the thread cannot use this assembly until the initializer returns.
    }

    private static void Fail(Exception e)
    {
        Console.Error.WriteLine(e);
        Environment.Exit(1);
    }

    private static void Drive(App app, string scenario)
    {
        uint thread = 0;
        app.Dispatcher.Invoke(() => thread = GetCurrentThreadId());
        Action Entry(string key) => app.Dispatcher.Invoke(() =>
            app.BuildTrayMenuEntries().Single(e => e.Header == LocalizationService.T(key)).Run!);
        void OpenFile()
        {
            app.Dispatcher.BeginInvoke(Entry("TrayOpenExternalNote"));
            Until(() => Windows(thread).Any(w => ClassOf(w) == "#32770"), "the file dialog");
        }
        void Remind(int skip = 0)
        {
            app.Dispatcher.BeginInvoke(() =>
            {
                foreach (var window in app.NoteWindows.Skip(skip))
                    window.ViewModel.Model.Reminder = new ReminderSettings
                        { NextAt = DateTime.Now.AddMinutes(-1), ShowAlert = true, WindowsNotification = false, PlaySound = false };
                typeof(App).GetMethod("DeliverDueReminders", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(app, null);
            });
            Until(() => app.Dispatcher.Invoke(() => app.Windows.OfType<ReminderAlertWindow>().Any(w => w.IsVisible)), "the alert");
        }

        // 1つの処理の中で呼ぶと、その続きは「最初の保存の後、選択画面が閉じる前」に必ず動く。
        void Exit() => app.BuildTrayMenuEntries().Single(e => e.Header == LocalizationService.T("TrayExit")).Run!();
        string MakeUnsavable(StickyNoteWindow window)
        {
            window.ViewModel.Model.Title = "changed";
            var path = Path.Combine(Environment.GetEnvironmentVariable(Data)!, "notes", window.ViewModel.Model.Id, "meta.json");
            File.SetAttributes(path, FileAttributes.ReadOnly);
            return path;
        }

        switch (scenario)
        {
            case "file dialog": OpenFile(); break;
            case "reminder over file dialog": OpenFile(); Remind(); break;
            case "file dialog over reminder": Remind(); OpenFile(); break;
            case "save failed once":
                var meta = app.Dispatcher.Invoke(() => MakeUnsavable(app.NoteWindows[0]));
                var failed = false;
                try { app.Dispatcher.Invoke(Entry("TrayExit")); } catch { failed = true; }
                File.SetAttributes(meta, FileAttributes.Normal);
                if (!failed) throw new InvalidOperationException("Saving was expected to fail.");
                break;
            case "typed while closing":
            case "typed while closing, not savable":
                // 終了の最初の保存が済み、選択画面が閉じるのを待っている間に、付箋の編集欄へ入力する。
                var content = "";
                System.Windows.Controls.TextBox Editor() => (System.Windows.Controls.TextBox)app.NoteWindows[0].FindName("BodyEditBox");
                app.Dispatcher.Invoke(() =>
                {
                    app.NoteWindows[0].Show();
                    app.NoteWindows[0].StartEditingNewNote();
                });
                Until(() => app.Dispatcher.Invoke(() => Editor().IsVisible), "the editor");
                OpenFile();
                app.Dispatcher.Invoke(() =>
                {
                    var window = app.NoteWindows[0];
                    Exit();
                    Editor().Text = "typed late";
                    if (window.ViewModel.Content != "typed late") throw new InvalidOperationException("The editor did not take the text.");
                    content = Path.Combine(Environment.GetEnvironmentVariable(Data)!, "notes", window.ViewModel.Model.Id, "content.md");
                    if (scenario.EndsWith("not savable")) File.SetAttributes(content, FileAttributes.ReadOnly);
                    else Passed(); // この後はそのまま終わる
                });
                if (scenario == "typed while closing") return;
                // 保存できないうちは終わらず、入力も残っている。
                Until(() => !Windows(thread).Any(w => ClassOf(w) == "#32770"), "the file dialog to close");
                Thread.Sleep(1000);
                app.Dispatcher.Invoke(() =>
                {
                    if (!app.NoteWindows[0].IsEnabled) throw new InvalidOperationException("The note cannot be edited any more.");
                    if (Editor().Text != "typed late")
                        throw new InvalidOperationException("The text is gone.");
                });
                File.SetAttributes(content, FileAttributes.Normal);
                break;
            case "sign-out called off after a failed save":
                var locked = app.Dispatcher.Invoke(() => MakeUnsavable(app.NoteWindows[0]));
                // 問い合わせに答えた後、ほかのアプリや利用者がサインアウトを取り消すと、アプリは残る。
                foreach (var window in AllWindows(thread))
                    SendMessageTimeout(window, 0x0011, IntPtr.Zero, IntPtr.Zero, 0, 5_000, out _); // WM_QUERYENDSESSION
                File.SetAttributes(locked, FileAttributes.Normal);
                break;
            case "note closed while closing, not savable":
                var blocked = "";
                app.Dispatcher.Invoke(() => app.NoteWindows[0].Show());
                OpenFile();
                app.Dispatcher.Invoke(() =>
                {
                    Exit();
                    app.NoteWindows[0].Close();
                    blocked = MakeUnsavable(app.NoteWindows[1]);
                });
                Until(() => !Windows(thread).Any(w => ClassOf(w) == "#32770"), "the file dialog to close");
                Thread.Sleep(1000);
                File.SetAttributes(blocked, FileAttributes.Normal);
                app.Dispatcher.Invoke(Entry("TrayShowAll")); // 閉じたウィンドウが残っていると、ここで例外になる
                app.Dispatcher.Invoke(() =>
                {
                    foreach (var note in app.NoteWindows.Where(w => w.ViewModel.Model.IsHidden).ToList())
                        app.ShowNote(note.ViewModel.Model.Id);
                    if (!app.NoteWindows.All(w => w.IsVisible)) throw new InvalidOperationException("A note cannot be shown again.");
                });
                break;
            case "new note beside the reminder":
                OpenFile();
                Remind();
                app.Dispatcher.Invoke(() =>
                {
                    app.AddNewNote();
                    var added = app.NoteWindows[^1];
                    added.ViewModel.IsTopmost = true;
                    added.BringAboveOtherWindows(); // 通知ウィンドウより手前でも、閉じる相手と取り違えない
                });
                Thread.Sleep(300);
                break;
            case "folded-position ghost beside the reminder, not savable":
                StickyNoteWindow Separated() => app.NoteWindows[0];
                System.Drawing.Point? Ghost() => app.Dispatcher.Invoke(() => Separated().FoldedGhostPhysicalLocation);
                void Act(Action<StickyNoteWindow> action) => app.Dispatcher.Invoke(() => action(Separated()));
                void ToggleFold(StickyNoteWindow window) => typeof(StickyNoteWindow)
                    .GetMethod("ToggleFold", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, [null]);
                Act(window =>
                {
                    app.Settings.EnableFoldAnimation = false;
                    var monitors = MonitorLayout.Current();
                    var note = window.ViewModel.Model;
                    (note.X, note.Y, note.FoldedX, note.FoldedY) = (140, 130, 420, 360);
                    note.PositionLayout = MonitorLayout.Signature(monitors);
                    note.PositionScale = MonitorLayout.PrimaryScale(monitors);
                    window.ViewModel.IsPositionSeparated = true;
                    window.ViewModel.IsTopmost = true;
                });
                OpenFile();
                Remind(skip: 1); // もう1枚の付箋の通知
                // 通知の後に初めて現れる付箋と影は、有効なまま通知より手前に並ぶ。
                app.Dispatcher.Invoke(Entry("TrayShowAll"));
                Until(() => Ghost() != null, "the ghost beside the reminder");
                app.Dispatcher.Invoke(() =>
                {
                    var ghost = app.Windows.OfType<FoldedPositionGhost>().Single();
                    var alert = app.Windows.OfType<ReminderAlertWindow>().Single();
                    var order = Windows(thread);
                    IntPtr Handle(System.Windows.Window window) => new System.Windows.Interop.WindowInteropHelper(window).Handle;
                    if (!IsWindowEnabled(Handle(ghost)) || order.IndexOf(Handle(ghost)) > order.IndexOf(Handle(alert)))
                        throw new InvalidOperationException("The ghost is not in front of the alert.");
                });
                var place = Ghost();
                var unsavable = "";
                app.Dispatcher.Invoke(() =>
                {
                    Exit();
                    unsavable = MakeUnsavable(Separated());
                });
                Until(() => !Windows(thread).Any(w => ClassOf(w) == "#32770"), "the file dialog to close");
                Until(() => app.Dispatcher.Invoke(() => !app.Windows.OfType<ReminderAlertWindow>().Any()), "the alert to close");
                Thread.Sleep(1000); // ここまでに最後の保存が失敗し、終了が取り消される
                File.SetAttributes(unsavable, FileAttributes.Normal);

                // ここから先は、取り消しの後にふだんどおり使えること。
                var problems = new List<Exception>();
                app.Dispatcher.Invoke(() => app.DispatcherUnhandledException += (_, e) => problems.Add(e.Exception));
                void Expect(bool shown, string when)
                {
                    Thread.Sleep(300);
                    if (problems.Count > 0) throw new InvalidOperationException("An error " + when, problems[0]);
                    if (Ghost() != (shown ? place : null)) throw new InvalidOperationException($"The ghost is at {Ghost()} {when}.");
                }
                Expect(true, "after the exit was called off");
                Act(ToggleFold);
                Expect(false, "after folding");
                Act(ToggleFold);
                Expect(true, "after unfolding");
                Act(window => window.Left += 40);
                Expect(true, "after moving the note");
                Act(window => app.HideNote(window.ViewModel.Model.Id));
                Expect(false, "after hiding the note");
                Act(window => app.ShowNote(window.ViewModel.Model.Id));
                Expect(true, "after showing the note again");
                Act(window => window.FoldFromGhost());
                Expect(false, "after folding from the ghost");
                Act(ToggleFold);
                Expect(true, "at the end");
                break;
        }
        Thread.Sleep(300);
        Passed();
        app.Dispatcher.BeginInvoke(Entry("TrayExit"));
    }

    /// <summary>アプリが思ったより早く終わると、残りの検証は走らない。最後まで来たことを親へ伝える。</summary>
    private static void Passed() => File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable(Data)!, "passed"), "");

    private static void Until(Func<bool> condition, string what)
    {
        if (!SpinWait.SpinUntil(condition, 10_000)) throw new TimeoutException($"Waited for {what}.");
        Thread.Sleep(300);
    }

    private static List<IntPtr> Windows(uint thread) => AllWindows(thread).Where(IsWindowVisible).ToList();

    private static List<IntPtr> AllWindows(uint thread)
    {
        var found = new List<IntPtr>();
        EnumThreadWindows(thread, (window, _) => { found.Add(window); return true; }, IntPtr.Zero);
        return found;
    }

    private static string ClassOf(IntPtr window)
    {
        var name = new StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        return name.ToString();
    }

    private delegate bool WindowCallback(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint thread, WindowCallback callback, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr window, int message,
        IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr window);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
}
