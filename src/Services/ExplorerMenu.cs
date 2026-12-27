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
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ScreenPinNotes.Services;

/// <summary>
/// エクスプローラーの右クリックメニューに「ScreenPinNotesで開く」を出す登録。
/// 設定でオンにしたときだけ、自分のユーザーの分（HKCU）に書く。管理者権限は要らない。
/// オンかどうかはレジストリが実体で、settings.json には持たない。
/// </summary>
public sealed class ExplorerMenu(string classesKey = @"Software\Classes")
{
    /// <summary>付箋として読めるテキストだけに出す。ほかのファイルのメニューは増やさない。</summary>
    public static readonly IReadOnlyList<string> Extensions = [".md", ".markdown", ".txt", ".log"];

    private const string Verb = "ScreenPinNotes";

    // 拡張子ごとの SystemFileAssociations は、既定のアプリが何であっても効く。
    private string ExtensionKey(string extension) => $@"{classesKey}\SystemFileAssociations\{extension}";
    private string VerbKey(string extension) => $@"{ExtensionKey(extension)}\shell\{Verb}";

    public bool IsRegistered => Extensions.Any(extension => ReadCommand(extension) != null);

    public static string CommandFor(string exePath) => $"\"{exePath}\" {OpenRequest.Option} \"%1\"";

    public void Register(string exePath, string label)
    {
        foreach (var extension in Extensions)
        {
            using var verb = Registry.CurrentUser.CreateSubKey(VerbKey(extension));
            verb.SetValue("", label);
            verb.SetValue("Icon", $"\"{exePath}\",0");
            using var command = verb.CreateSubKey("command");
            command.SetValue("", CommandFor(exePath));
        }
        NotifyShell();
    }

    public void Unregister()
    {
        foreach (var extension in Extensions)
        {
            Registry.CurrentUser.DeleteSubKeyTree(VerbKey(extension), throwOnMissingSubKey: false);
            // 自分が作った入れ物だけが空で残らないように片付ける。中身があれば触らない。
            DeleteIfEmpty($@"{ExtensionKey(extension)}\shell");
            DeleteIfEmpty(ExtensionKey(extension));
        }
        NotifyShell();
    }

    /// <summary>
    /// 登録済みなら、いまの表示言語と exe の場所に合わせ直す。別の場所にある exe が
    /// まだ残っているときは、そちらの登録として触らない。
    /// </summary>
    public void Refresh(string exePath, string label)
    {
        if (!IsRegistered) return;
        var upToDate = true;
        foreach (var extension in Extensions)
        {
            var command = ReadCommand(extension);
            if (command != null && !string.Equals(command, CommandFor(exePath), StringComparison.OrdinalIgnoreCase) &&
                File.Exists(ExecutableOf(command)))
                return;
            using var verb = Registry.CurrentUser.OpenSubKey(VerbKey(extension));
            upToDate &= command == CommandFor(exePath) && verb?.GetValue("") as string == label;
        }
        if (!upToDate) Register(exePath, label);
    }

    private string? ReadCommand(string extension)
    {
        using var key = Registry.CurrentUser.OpenSubKey(VerbKey(extension) + @"\command");
        return key?.GetValue("") as string;
    }

    private static string ExecutableOf(string command)
        => command.Split('"', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";

    private static void DeleteIfEmpty(string path)
    {
        using (var key = Registry.CurrentUser.OpenSubKey(path))
            if (key == null || key.SubKeyCount > 0 || key.ValueCount > 0) return;
        Registry.CurrentUser.DeleteSubKey(path, throwOnMissingSubKey: false);
    }

    private static void NotifyShell() => SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, 0, 0);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, nint item1, nint item2);
}
