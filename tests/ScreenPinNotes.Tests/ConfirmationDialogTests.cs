// ScreenPinNotes - a desktop sticky notes app for Windows 11
// Copyright (C) 2026 umineko73
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, version 3 of the License.

using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ScreenPinNotes.Services;
using ScreenPinNotes.Views;

namespace ScreenPinNotes.Tests;

public class ConfirmationDialogTests
{
    private static Window Create(DialogKind kind, string confirm, string? cancel)
    {
        var ctor = typeof(ConfirmationDialog).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).Single();
        return (Window)ctor.Invoke(["title", "message", kind, confirm, cancel]);
    }

    [Theory]
    [InlineData(@"C:\Apps\Sample.EXE", @"C:\Apps\Sample.EXE")]
    [InlineData(@"\\server\share\go.cmd", @"\\server\share\go.cmd")]
    [InlineData("file:///C:/My%20Apps/Tool%2Eexe", @"C:\My Apps\Tool.exe")]
    [InlineData(@"C:\Apps\link.lnk", @"C:\Apps\link.lnk")]
    [InlineData(@"C:\Apps\setup.ps1", @"C:\Apps\setup.ps1")]
    [InlineData(@"C:\Apps\setup.bat. ", @"C:\Apps\setup.bat")]
    [InlineData(@"C:\Apps\page.url", @"C:\Apps\page.url")]
    public void Executable_RequiresFreshApprovalForTheDisplayedPath(string target, string expected)
    {
        var prompts = new List<string>();
        Assert.Equal(expected, FileLaunchPolicy.Approve(target, path => { prompts.Add(path); return true; }));
        Assert.Null(FileLaunchPolicy.Approve(target, path => { prompts.Add(path); return false; }));
        Assert.Equal(new[] { expected, expected }, prompts);
    }

    [Theory]
    [InlineData("https://example.org/download.exe")]
    [InlineData(@"C:\Notes\report.pdf")]
    [InlineData(@"C:\Notes\report.docx")]
    [InlineData(@"C:\Notes\photo.png")]
    [InlineData("file:///C:/Notes/readme.txt")]
    public void OrdinaryLinks_DoNotPrompt(string target) =>
        Assert.Equal(target, FileLaunchPolicy.Approve(target, _ => throw new InvalidOperationException()));

    [WpfFact]
    public void ExecutableWarning_DefaultsToCancel()
    {
        WpfApplicationFixture.Ensure();
        var dialog = Create(DialogKind.Warning, LocalizationService.T("ExecutableRun", "ja"),
            LocalizationService.T("Cancel", "ja"));
        try
        {
            dialog.Show();
            dialog.UpdateLayout();
            var buttons = Descendants<Button>(dialog).ToArray();
            Assert.Equal("実行する", buttons.Single(b => b.Name == "ConfirmButton").Content);
            Assert.True(buttons.Single(b => b.IsDefault).IsCancel);
        }
        finally { dialog.Close(); }
    }

    [Fact]
    public void OnlyUnchangedRegisteredLocalFilesInPersonalNotesCanSkipThePrompt()
    {
        var settings = new ScreenPinNotes.Models.AppSettings();
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.exe");
        try
        {
            File.WriteAllText(path, "inert test data");
            var hash = FileLaunchPolicy.LocalFingerprint(path);
            Assert.NotNull(hash);
            settings.RegisteredFileHashes[path] = hash;
            string? Open(bool external = false) => FileLaunchPolicy.Approve(path, _ => false, settings, external);
            Assert.Null(Open());
            settings.SkipRegisteredFileWarnings = true;
            settings = System.Text.Json.JsonSerializer.Deserialize<ScreenPinNotes.Models.AppSettings>(
                System.Text.Json.JsonSerializer.Serialize(settings))!;
            Assert.Equal(path, Open());
            Assert.Null(Open(external: true));
            settings.RegisteredFileHashes.Remove(path);
            Assert.Null(Open());
            settings.RegisteredFileHashes[path] = hash;
            File.WriteAllText(path, "other test data");
            Assert.Null(Open());
            File.Delete(path);
            Assert.Null(Open());
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(@"\\server\share\tool.exe")]
    [InlineData(@"C:\Apps\page.url")]
    [InlineData(@"C:\Apps\link.lnk")]
    public void ShortcutsAndNetworkPathsCannotBeRegistered(string path)
    {
        Assert.Null(FileLaunchPolicy.LocalFingerprint(path));
        var settings = new ScreenPinNotes.Models.AppSettings { SkipRegisteredFileWarnings = true };
        settings.RegisteredFileHashes[path] = "";
        Assert.Null(FileLaunchPolicy.Approve(path, _ => false, settings, external: false));
    }

    // 削除の確認は「削除」「キャンセル」。Enter で消えないよう、既定はキャンセル。
    [WpfFact]
    public void DangerDialog_NamesTheActionAndDefaultsToCancel()
    {
        WpfApplicationFixture.Ensure();
        var dialog = Create(DialogKind.Danger, LocalizationService.T("DeleteButton", "ja"), LocalizationService.T("Cancel", "ja"));
        try
        {
            dialog.Show();
            dialog.UpdateLayout();
            var buttons = Descendants<Button>(dialog).ToArray();
            var confirm = buttons.Single(b => b.Name == "ConfirmButton");
            var cancel = buttons.Single(b => b.Name == "CancelButton");
            Assert.Equal("削除", confirm.Content);
            Assert.Equal("キャンセル", cancel.Content);
            Assert.True(cancel.IsDefault);
            Assert.True(cancel.IsCancel);
            Assert.False(confirm.IsDefault);
        }
        finally { dialog.Close(); }
    }

    [WpfFact]
    public void InformDialog_HasOnlyAnOkButton()
    {
        WpfApplicationFixture.Ensure();
        var dialog = Create(DialogKind.Info, "OK", null);
        try
        {
            dialog.Show();
            dialog.UpdateLayout();
            var button = Assert.Single(Descendants<Button>(dialog));
            Assert.True(button.IsDefault);
            Assert.True(button.IsCancel);
        }
        finally { dialog.Close(); }
    }

    // Windows 標準のメッセージボックスはテーマに従わないので、アプリの中では使わない。
    [Fact]
    public void Sources_DoNotUseTheSystemMessageBox()
    {
        var src = Path.GetFullPath(Path.Combine(SourceDirectory(), "..", "..", "src"));
        var offenders = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains("MessageBox.Show"))
            .ToArray();
        Assert.Empty(offenders);
    }

    private static string SourceDirectory([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) yield return match;
            foreach (var descendant in Descendants<T>(child)) yield return descendant;
        }
    }
}
