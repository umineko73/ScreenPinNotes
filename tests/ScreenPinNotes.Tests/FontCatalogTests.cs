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

using ScreenPinNotes.Services;
using ScreenPinNotes.Models;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Markup;

namespace ScreenPinNotes.Tests;

public class FontCatalogTests
{
    [Fact]
    public async Task FirstLoadCompletesAndUsesJapaneseNames()
    {
        var fonts = await FontCatalog.LoadAsync().WaitAsync(TimeSpan.FromSeconds(20));
        Assert.NotEmpty(fonts);
        foreach (var family in Fonts.SystemFontFamilies)
        {
            if (family.FamilyNames.TryGetValue(XmlLanguage.GetLanguage("ja-jp"), out var name))
                Assert.Contains(fonts, f => f.Source == family.Source && f.DisplayName == name);
        }
        Assert.Same(fonts, await FontCatalog.LoadAsync());
    }

    [Fact]
    public void FontUsageSurvivesSettingsSerialization()
    {
        var settings = new AppSettings();
        settings.FontUsage["Yu Gothic UI"] = 7;
        var restored = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
        restored.Normalize();
        Assert.Equal(7, restored.FontUsage["Yu Gothic UI"]);
    }

    private static readonly FontCatalog.Entry[] Sample =
        [new("Consolas", "Consolas"), new("Meiryo", "メイリオ"), new("MS Gothic", "ＭＳ ゴシック"), new("MS Mincho", "ＭＳ 明朝")];

    // 全角・半角、大文字・小文字、ひらがな・カタカナ、英語名のどれで打っても見つかる。
    [Theory]
    [InlineData("ms", "MS Gothic,MS Mincho")]
    [InlineData("ｍｓ　ごしっく", "MS Gothic")]
    [InlineData("めいりお", "Meiryo")]
    [InlineData("meir", "Meiryo")]
    [InlineData("明朝", "MS Mincho")]
    [InlineData("zzz", "")]
    public void BuildRows_FindsFontsByEitherName(string query, string expected)
    {
        var rows = FontCatalog.BuildRows(Sample, new Dictionary<string, int> { ["Meiryo"] = 3 }, null, query, "F", "A");
        Assert.Equal(expected, string.Join(",", rows.Select(r => r.Source)));
        Assert.All(rows, r => Assert.Null(r.Heading));
    }

    [Fact]
    public void BuildRows_PutsFrequentFontsFirstUnderHeadings()
    {
        var usage = new Dictionary<string, int> { ["Meiryo"] = 1, ["MS Mincho"] = 4, ["Gone"] = 9 };
        var rows = FontCatalog.BuildRows(Sample, usage, "meiryo", " ", "F", "A");
        Assert.Equal(["MS Mincho", "Meiryo", "Consolas", "Meiryo", "MS Gothic", "MS Mincho"], rows.Select(r => r.Source));
        Assert.Equal(["F", null, "A", null, null, null], rows.Select(r => r.Heading));
        Assert.Equal([1, 3], Enumerable.Range(0, rows.Length).Where(i => rows[i].IsCurrent));

        // まだ何も使っていなければ、見出しも出さない。
        Assert.All(FontCatalog.BuildRows(Sample, new Dictionary<string, int>(), null, null, "F", "A"), r => Assert.Null(r.Heading));
    }
}
