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
using System.IO;
using System.Text;

namespace ScreenPinNotes.Services;

/// <summary>編集する前の本文。<paramref name="KeptAt"/> はその編集を始めた時刻。</summary>
public sealed record NoteHistoryEntry(string Path, DateTime KeptAt);

/// <summary>
/// 付箋の以前の本文。付箋のフォルダの history\ に、日時を名前にした Markdown として置く。
/// 自動保存は入力が止まるたびに走るので、保存のたびではなく編集1回につき1つだけ残す
/// （保存ごとに残すと、数秒書いただけで全部が「間違えたあと」の内容になる）。
/// </summary>
public sealed class NoteHistory(string noteDirectory)
{
    public const string FolderName = "history";
    private const string NameFormat = "yyyy-MM-dd_HHmmss";
    private const int PreviewChars = 600;

    private readonly string _folder = Path.Combine(noteDirectory, FolderName);

    /// <summary>
    /// 本文を残し、置いた場所を返す。空の本文と、いちばん新しいものと同じ本文は残さない（null）。
    /// 古いものを消すのは <see cref="Prune"/>。
    /// </summary>
    public string? Keep(string content, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;
        var latest = Entries().FirstOrDefault();
        if (latest != null && HasContent(latest, content)) return null;

        Directory.CreateDirectory(_folder);
        // 新しいものがいつも先頭に並ぶようにする。同じ秒に消した番号は使い回さず、
        // 時計が戻っていたら（時刻合わせ・夏時間）、いちばん新しいものの続きにする。
        var name = now.ToString(NameFormat, CultureInfo.InvariantCulture);
        if (latest != null && string.CompareOrdinal(name, latest.KeptAt.ToString(NameFormat, CultureInfo.InvariantCulture)) <= 0)
        {
            var (at, number) = ParseName(System.IO.Path.GetFileNameWithoutExtension(latest.Path))!.Value;
            name = $"{at.ToString(NameFormat, CultureInfo.InvariantCulture)}-{number + 1}";
        }
        var path = Path.Combine(_folder, name + ".md");
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, content, Encoding.UTF8);
        File.Move(temporary, path);
        return path;
    }

    /// <summary>残してある本文。新しい順。名前が日時でないファイルは、利用者が置いたものとして触らない。</summary>
    public IReadOnlyList<NoteHistoryEntry> Entries()
    {
        if (!Directory.Exists(_folder)) return [];
        return Directory.EnumerateFiles(_folder, "*.md")
            .Select(path => (Path: path, Key: ParseName(System.IO.Path.GetFileNameWithoutExtension(path))))
            .Where(f => f.Key != null)
            .OrderByDescending(f => f.Key!.Value.At).ThenByDescending(f => f.Key!.Value.Number)
            .Select(f => new NoteHistoryEntry(f.Path, f.Key!.Value.At))
            .ToList();
    }

    public static string Read(NoteHistoryEntry entry) => File.ReadAllText(entry.Path, Encoding.UTF8);

    /// <summary>読めないときは違う本文とみなす。同じものが2つ残るだけで、残せないよりよい。</summary>
    private static bool HasContent(NoteHistoryEntry entry, string content)
    {
        try { return Read(entry) == content; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>一覧に出すための書き出し。大きな本文でも先頭だけを読む。</summary>
    public static string ReadPreview(NoteHistoryEntry entry)
    {
        using var reader = new StreamReader(entry.Path, Encoding.UTF8);
        var buffer = new char[PreviewChars];
        var read = reader.ReadBlock(buffer, 0, buffer.Length);
        return new string(buffer, 0, read).Trim();
    }

    /// <summary>
    /// 新しいほうから <paramref name="keep"/> 個を残して消す。消せないもの（ほかのアプリが
    /// つかんでいるなど）があっても残りは消し、最後にまとめて例外で知らせる。
    /// </summary>
    public void Prune(int keep)
    {
        var failures = new List<Exception>();
        foreach (var entry in Entries().Skip(Math.Max(1, keep)))
        {
            try { File.Delete(entry.Path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { failures.Add(ex); }
        }
        if (failures.Count > 0) throw new AggregateException(failures);
    }

    private static (DateTime At, int Number)? ParseName(string name)
    {
        if (name.Length < NameFormat.Length ||
            !DateTime.TryParseExact(name[..NameFormat.Length], NameFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
            return null;
        if (name.Length == NameFormat.Length) return (at, 1);
        return name[NameFormat.Length] == '-' &&
            int.TryParse(name.AsSpan(NameFormat.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? (at, number) : null;
    }
}
