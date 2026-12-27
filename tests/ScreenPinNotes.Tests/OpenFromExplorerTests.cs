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

using System.Collections.Concurrent;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using Microsoft.Win32;
using ScreenPinNotes.Models;
using ScreenPinNotes.Services;
using ScreenPinNotes.Views;

namespace ScreenPinNotes.Tests;

/// <summary>エクスプローラーの「ScreenPinNotesで開く」。本物のメニューの登録には触らない。</summary>
public class OpenFromExplorerTests
{
    [Fact]
    public void ParsePath_ReadsOnlyTheOpenOption()
    {
        Assert.Null(OpenRequest.ParsePath([]));
        Assert.Null(OpenRequest.ParsePath(["--open"]));
        Assert.Null(OpenRequest.ParsePath(["--open", " "]));
        Assert.Null(OpenRequest.ParsePath([@"C:\a.md"]));
        Assert.Equal(@"C:\日本語 のメモ\a.md", OpenRequest.ParsePath(["--open", @"C:\日本語 のメモ\a.md"]));
        Assert.True(Path.IsPathFullyQualified(OpenRequest.ParsePath(["--open", "a.md"])!));
    }

    [Fact]
    public void PipeName_IsShortAndPerInstance()
    {
        var name = OpenRequest.PipeName(new string('a', 5000));
        Assert.InRange(name.Length, 1, 200);
        Assert.Equal(name, OpenRequest.PipeName(new string('a', 5000)));
        Assert.NotEqual(name, OpenRequest.PipeName("b"));
    }

    [Fact]
    public async Task Requests_ReachTheRunningInstance_EvenWhenManyArriveAtOnce()
    {
        var pipe = OpenRequest.PipeName(Guid.NewGuid().ToString());
        var received = new ConcurrentQueue<string>();
        using var stop = new CancellationTokenSource();
        var paths = Enumerable.Range(0, 12).Select(i => $@"C:\日本語 のメモ\{i}.md").ToList();
        // 本体の受け取りが始まる前に送っても届く（起動の途中で頼まれたとき）。
        var early = Task.Run(() => OpenRequest.TrySend(pipe, paths[0]));
        await Task.Delay(200);
        var listening = OpenRequest.ListenAsync(pipe, received.Enqueue, stop.Token);
        // 送り手は本来別々のプロセスなので、スレッドプールの順番待ちに左右されない専用スレッドで送る。
        var others = paths.Skip(1).Select(p => Task.Factory.StartNew(() => OpenRequest.TrySend(pipe, p),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToList();
        Assert.All(await Task.WhenAll(others.Append(early)), Assert.True);
        for (var i = 0; i < 100 && received.Count < paths.Count; i++) await Task.Delay(50);
        Assert.Equal(paths.Order(), received.Order());
        stop.Cancel();
        await listening.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task OversizedRequest_IsIgnoredAndTheNextOneStillArrives()
    {
        var pipe = OpenRequest.PipeName(Guid.NewGuid().ToString());
        var received = new ConcurrentQueue<string>();
        using var stop = new CancellationTokenSource();
        var listening = OpenRequest.ListenAsync(pipe, received.Enqueue, stop.Token);
        await Task.Run(() => OpenRequest.TrySend(pipe, new string('a', 300_000)));
        Assert.True(await Task.Run(() => OpenRequest.TrySend(pipe, @"C:\a.md")));
        for (var i = 0; i < 100 && received.IsEmpty; i++) await Task.Delay(50);
        Assert.Equal([@"C:\a.md"], received);
        stop.Cancel();
        await listening.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void TrySend_FailsWhenNothingIsRunning()
        => Assert.False(OpenRequest.TrySend(OpenRequest.PipeName(Guid.NewGuid().ToString()), @"C:\a.md", timeoutMs: 100));

    [Fact]
    public void HandOver_ShowsAllNotesOnlyWithoutAFile()
    {
        List<string> Run(string? path, bool sent)
        {
            var calls = new List<string>();
            OpenRequest.HandOver(path, p => { calls.Add("send " + p); return sent; }, () => calls.Add("show all"), p => calls.Add("failed " + p));
            return calls;
        }
        Assert.Equal(["show all"], Run(null, sent: false));
        Assert.Equal([@"send C:\a.md"], Run(@"C:\a.md", sent: true));
        Assert.Equal([@"send C:\a.md", @"failed C:\a.md"], Run(@"C:\a.md", sent: false));
    }

    // 前に出る権利は、受け取る本体だけに渡す（-1 は全プロセス）。
    [Fact]
    public async Task TrySend_LetsOnlyTheRunningInstanceComeToTheFront()
    {
        var pipe = OpenRequest.PipeName(Guid.NewGuid().ToString());
        var allowed = new ConcurrentQueue<int>();
        var previous = OpenRequest.AllowForeground;
        using var stop = new CancellationTokenSource();
        try
        {
            OpenRequest.AllowForeground = allowed.Enqueue;
            var listening = OpenRequest.ListenAsync(pipe, _ => { }, stop.Token);
            Assert.True(await Task.Run(() => OpenRequest.TrySend(pipe, @"C:\a.md")));
            Assert.Equal([Environment.ProcessId], allowed);
            stop.Cancel();
            await listening.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { OpenRequest.AllowForeground = previous; }
    }

    [Theory]
    [InlineData("ja", "「{0}」を開けませんでした")]
    [InlineData("en", "\"{0}\" was not opened")]
    public void HandOverFailure_IsLocalized(string language, string part)
    {
        Assert.Contains(part, LocalizationService.T("OpenRequestFailedMessage", language));
        Assert.NotEqual("OpenRequestFailedTitle", LocalizationService.T("OpenRequestFailedTitle", language));
    }

    [Fact]
    public void Menu_RegistersRefreshesAndLeavesNothingBehind()
    {
        var root = $@"Software\ScreenPinNotes.Tests\{Guid.NewGuid():N}";
        try
        {
            var menu = new ExplorerMenu(root);
            string? Value(string extension, string sub = "", string name = "")
            {
                using var key = Registry.CurrentUser.OpenSubKey($@"{root}\SystemFileAssociations\{extension}\shell\ScreenPinNotes{sub}");
                return key?.GetValue(name) as string;
            }
            // ほかのアプリが .txt に足した項目は、消すときも残す。
            using (var other = Registry.CurrentUser.CreateSubKey($@"{root}\SystemFileAssociations\.txt\shell\Other"))
                other.SetValue("", "Other");

            Assert.False(menu.IsRegistered);
            menu.Refresh(@"C:\App\a.exe", "開く"); // 登録していなければ何もしない
            Assert.False(menu.IsRegistered);

            menu.Register(@"C:\Missing App\a.exe", "開く");
            Assert.True(menu.IsRegistered);
            foreach (var extension in new[] { ".md", ".markdown", ".txt", ".log" })
            {
                Assert.Equal("開く", Value(extension));
                Assert.Equal("\"C:\\Missing App\\a.exe\" --open \"%1\"", Value(extension, @"\command"));
                Assert.Equal("\"C:\\Missing App\\a.exe\",0", Value(extension, name: "Icon"));
            }

            // 元の exe がもう無ければ、今の場所に直す。
            var existing = Environment.ProcessPath!;
            menu.Refresh(existing, "Open");
            Assert.Equal("Open", Value(".md"));
            Assert.Equal(ExplorerMenu.CommandFor(existing), Value(".md", @"\command"));
            // 別の場所の exe がまだあれば、その登録は奪わない。
            menu.Refresh(@"C:\Another\a.exe", "開く");
            Assert.Equal(ExplorerMenu.CommandFor(existing), Value(".md", @"\command"));

            menu.Unregister();
            Assert.False(menu.IsRegistered);
            using var left = Registry.CurrentUser.OpenSubKey($@"{root}\SystemFileAssociations")!;
            Assert.Equal([".txt"], left.GetSubKeyNames());
            using var kept = left.OpenSubKey(@".txt\shell")!;
            Assert.Equal(["Other"], kept.GetSubKeyNames());
            menu.Unregister(); // 2回目も失敗しない
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(root, throwOnMissingSubKey: false); }
    }

    [Theory]
    [InlineData("ja", "ScreenPinNotesで開く")]
    [InlineData("en", "Open with ScreenPinNotes")]
    public void MenuLabel_IsLocalized(string language, string label)
    {
        Assert.Equal(label, LocalizationService.T("ExplorerMenuOpen", language));
        foreach (var key in new[] { "SettingsExplorerMenu", "SettingsExplorerMenuHint" })
            Assert.NotEqual(key, LocalizationService.T(key, language));
    }
}
