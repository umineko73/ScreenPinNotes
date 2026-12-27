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

using System.Windows.Markup;
using System.Windows.Media;

namespace ScreenPinNotes.Services;

public static class FontCatalog
{
    public sealed record Entry(string Source, string DisplayName);
    private static Task<Entry[]>? _loading;
    private static readonly object Gate = new();

    public static Task<Entry[]> LoadAsync()
    {
        lock (Gate)
        {
            if (_loading == null || _loading.IsFaulted || _loading.IsCanceled)
                _loading = Task.Run(() => Fonts.SystemFontFamilies.Select(f =>
                {
                    var name = f.FamilyNames.TryGetValue(XmlLanguage.GetLanguage("ja-jp"), out var ja)
                        ? ja : f.FamilyNames.TryGetValue(XmlLanguage.GetLanguage("en-us"), out var en) ? en : f.Source;
                    return new Entry(f.Source, name);
                }).DistinctBy(f => f.Source, StringComparer.OrdinalIgnoreCase)
                  .OrderBy(f => f.DisplayName, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("ja-JP"), true)).ToArray());
            return _loading;
        }
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> SymbolFonts = new();
    private static Task<Entry[]>? _filtered;
    public static Task<Entry[]> FilterAsync(Entry[] fonts)
    {
        lock (Gate)
            return _filtered ??= FilterCoreAsync(fonts);
    }
    private static Task<Entry[]> FilterCoreAsync(Entry[] fonts) => Task.Run(() => fonts.Where(f =>
        !SymbolFonts.GetOrAdd(f.Source, source =>
        {
            try
            {
                var faces = new System.Windows.Media.FontFamily(source).GetTypefaces().ToArray();
                // Unknown/unavailable faces stay in the list. Never scan glyph maps.
                return faces.Length > 0 && faces.All(t => t.TryGetGlyphTypeface(out var glyph) && glyph.Symbol);
            }
            catch { return false; }
        })).ToArray());

    /// <summary>選択画面の1行。<see cref="Heading"/> があれば、その行の上に見出しを出す。</summary>
    public sealed record Row(string Source, string DisplayName, string? Heading, bool IsCurrent);

    /// <summary>
    /// 選択画面に並べる行を作る。ふだんは、よく使うフォント（最大5つ）を先に出す。
    /// <paramref name="query"/> があるときは、名前に合うものだけを重複なく並べる。
    /// </summary>
    public static Row[] BuildRows(IReadOnlyList<Entry> fonts, IReadOnlyDictionary<string, int> usage,
        string? current, string? query, string frequentHeading, string allHeading)
    {
        Row ToRow(Entry font, string? heading)
            => new(font.Source, font.DisplayName, heading, string.Equals(font.Source, current, StringComparison.OrdinalIgnoreCase));

        var words = (query ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 0)
            return fonts.Where(f => words.All(w => Contains(f.DisplayName, w) || Contains(f.Source, w)))
                .Select(f => ToRow(f, null)).ToArray();

        var frequent = fonts.Where(f => usage.GetValueOrDefault(f.Source) > 0)
            .OrderByDescending(f => usage.GetValueOrDefault(f.Source)).Take(5).ToArray();
        return frequent.Select((f, i) => ToRow(f, i == 0 ? frequentHeading : null))
            .Concat(fonts.Select((f, i) => ToRow(f, i == 0 && frequent.Length > 0 ? allHeading : null))).ToArray();
    }

    // 「ms」で「ＭＳ ゴシック」、「めいりお」で「メイリオ」も見つかるようにする。
    private static bool Contains(string name, string word)
        => System.Globalization.CultureInfo.GetCultureInfo("ja-JP").CompareInfo.IndexOf(name, word,
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreWidth |
            System.Globalization.CompareOptions.IgnoreKanaType) >= 0;
}
