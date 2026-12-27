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

using System.IO;
using System.Runtime.CompilerServices;
using ScreenPinNotes.Services;

namespace ScreenPinNotes.Tests;

/// <summary>
/// テストの実行中は、アプリ全体の既定のデータフォルダ（StorageService.DataRoot）を
/// 一時フォルダへ向ける。向けないと、壊れたファイルを読ませるテストなどが
/// ErrorReporter 経由で利用者の本物の logs\app.log に書き込んでしまう。
/// DataRoot は最初に使われたときに環境変数から決まるので、何よりも先に設定する。
/// </summary>
internal static class TestDataRoot
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        var root = Path.Combine(Path.GetTempPath(), "ScreenPinNotes.Tests", "data-root");
        Directory.CreateDirectory(root);
        Environment.SetEnvironmentVariable(StorageService.DataDirEnvVar, root);
        // 動きの有無は Windows の設定で変わる。PC や CI の設定に結果が左右されないようにする。
        Motion.Override = () => true;
    }
}

public class TestDataRootTests
{
    [Fact]
    public void ErrorLog_DuringTests_StaysOutOfTheUsersDataFolder()
    {
        var userRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScreenPinNotes");
        Assert.DoesNotContain(userRoot, ErrorReporter.LogPath, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith(Path.GetTempPath(), ErrorReporter.LogPath, StringComparison.OrdinalIgnoreCase);
    }
}
