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
using ScreenPinNotes.Models;

namespace ScreenPinNotes.Tests;

public class AppSettingsTests
{
    [Fact]
    public void Normalize_NegativeTimings_ClampToZero()
    {
        var settings = new AppSettings();
        settings.Timings.TitlePreviewDelayMs = -100;
        settings.Timings.SaveDebounceMs = -1;

        settings.Normalize();

        Assert.Equal(0, settings.Timings.TitlePreviewDelayMs);
        Assert.Equal(0, settings.Timings.SaveDebounceMs);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(1200, 1200)]
    [InlineData(999_999, AppSettings.MaxHoverButtonDelayMs)]
    public void HoverButtonDelay_DefaultsToHalfASecondAndIsClamped(int stored, int expected)
    {
        var settings = new AppSettings();
        Assert.Equal(500, settings.Timings.HoverButtonDelayMs);
        settings.Timings.HoverButtonDelayMs = stored;
        settings.Normalize();
        Assert.Equal(expected, settings.Timings.HoverButtonDelayMs);
    }

    [Fact]
    public void Normalize_ExternalFileSettings_ClampToValidRange()
    {
        var settings = new AppSettings();
        settings.ExternalFile.MinRefreshIntervalMs = -1;
        settings.ExternalFile.TailLineCount = 0;

        settings.Normalize();

        Assert.Equal(0, settings.ExternalFile.MinRefreshIntervalMs);
        Assert.Equal(1, settings.ExternalFile.TailLineCount);
    }

    [Fact]
    public void Normalize_ExternalFileSettingsTooLarge_ClampToUpperBound()
    {
        var settings = new AppSettings();
        settings.ExternalFile.MinRefreshIntervalMs = 999_999;
        settings.ExternalFile.TailLineCount = 999_999;

        settings.Normalize();

        Assert.Equal(60_000, settings.ExternalFile.MinRefreshIntervalMs);
        Assert.Equal(100_000, settings.ExternalFile.TailLineCount);
    }

    [Fact]
    public void Defaults_TitleBarViewToggleUsesDoubleClick()
    {
        var settings = new AppSettings();

        Assert.True(settings.DoubleClickToToggleView);
    }

    [Fact]
    public void Defaults_MaxNoteContentBytes_IsOneMegabyte()
    {
        var settings = new AppSettings();

        Assert.Equal(1024 * 1024, settings.MaxNoteContentBytes);
    }

    [Fact]
    public void Normalize_MaxNoteContentBytes_AtLeastOneKilobyte()
    {
        var settings = new AppSettings { MaxNoteContentBytes = 10 };

        settings.Normalize();

        Assert.Equal(1024, settings.MaxNoteContentBytes);
    }

    [Theory]
    [InlineData("en", "en")]
    [InlineData("EN", "en")]
    [InlineData("ja", "ja")]
    [InlineData("fr", "ja")]
    [InlineData("", "ja")]
    public void Normalize_Language_FallsBackToJapaneseUnlessEnglish(string input, string expected)
    {
        var settings = new AppSettings { Language = input };

        settings.Normalize();

        Assert.Equal(expected, settings.Language);
    }

    [Theory]
    [InlineData("ja-JP", "ja")]
    [InlineData("ja", "ja")]
    [InlineData("en-US", "en")]
    [InlineData("fr-FR", "en")]
    public void GetDefaultLanguage_UsesJapaneseOnlyForJapaneseCulture(string cultureName, string expected)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);

        var language = AppSettings.GetDefaultLanguage(culture);

        Assert.Equal(expected, language);
    }

    [Theory]
    [InlineData("Dark", "Dark")]
    [InlineData("dark", "Dark")]
    [InlineData("Light", "Light")]
    [InlineData("neon", "Light")]
    public void Normalize_Theme_FallsBackToLightUnlessDark(string input, string expected)
    {
        var settings = new AppSettings { Theme = input };

        settings.Normalize();

        Assert.Equal(expected, settings.Theme);
    }

    [Theory]
    [InlineData("NewNote", "NewNote")]
    [InlineData("newnote", "NewNote")]
    [InlineData("ToggleAll", "ToggleAll")]
    [InlineData("", "ToggleAll")]
    [InlineData("garbage", "ToggleAll")]
    public void Normalize_TrayClickAction_FallsBackToToggleAllUnlessNewNote(string input, string expected)
    {
        var settings = new AppSettings { TrayClickAction = input };

        settings.Normalize();

        Assert.Equal(expected, settings.TrayClickAction);
    }

    [Fact]
    public void FavoriteIcons_OldSettingsGetDefaultsIncludingAnimals()
    {
        var settings = System.Text.Json.JsonSerializer.Deserialize<AppSettings>("{}")!;
        settings.Normalize();
        Assert.Equal(AppSettings.DefaultFavoriteIcons(), settings.FavoriteIcons);
        Assert.Contains("🐱", settings.FavoriteIcons);
        Assert.All(settings.FavoriteIcons, icon => Assert.Contains(icon, settings.IconPalette));
    }

    [Fact]
    public void FavoriteIcons_DefaultFitsTheQuickBar_AndUntouchedOldDefaultsMove()
    {
        Assert.Equal(10, AppSettings.DefaultFavoriteIcons().Count);

        var untouched = new AppSettings
        {
            FavoriteIcons = ["📝", "❗", "⭐", "☐", "🔄", "⏳", "✅", "💡", "📅", "🔍", "🐛", "🏠", "🐶", "🐱", "🐰", "🐧"],
        };
        untouched.Normalize();
        Assert.Equal(AppSettings.DefaultFavoriteIcons(), untouched.FavoriteIcons);

        // 自分で並べ替えた・減らしたものはそのまま残す。
        var customized = new AppSettings { FavoriteIcons = ["🐧", "📝", "❗"] };
        customized.Normalize();
        Assert.Equal(["🐧", "📝", "❗"], customized.FavoriteIcons);
    }

    [Fact]
    public void FavoriteIcons_NormalizePreservesOrderAndEmptyChoice()
    {
        var settings = new AppSettings { FavoriteIcons = ["🐧", "", "  ", "⭐", "🐧"] };
        settings.Normalize();
        Assert.Equal(["🐧", "⭐"], settings.FavoriteIcons);
        settings.FavoriteIcons.Clear();
        settings.Normalize();
        Assert.Empty(settings.FavoriteIcons);
    }

    // 動物を増やしたら、保存済みのパレットにも不足分が配られること。
    // IconPaletteVersion を上げ忘れると既存ユーザーには増えない。
    [Fact]
    public void Normalize_OlderPaletteVersion_GainsTheNewAnimals()
    {
        var animals = AppSettings.IconGroups.Single(group => group.Key == "IconAnimals").Icons;
        var settings = new AppSettings
        {
            IconPalette = ["📌", "🐶"],
            IconPaletteVersion = 1,
        };

        settings.Normalize();

        foreach (var animal in animals)
            Assert.Contains(animal, settings.IconPalette);
        Assert.Contains("📌", settings.IconPalette);
        Assert.Equal(settings.IconPalette.Count, settings.IconPalette.Distinct().Count());
        Assert.True(settings.IconPaletteVersion >= 2);
    }

    // 既に最新なら触らない。利用者が外したアイコンを毎回戻さないため。
    [Fact]
    public void Normalize_CurrentPaletteVersion_IsLeftAlone()
    {
        var settings = new AppSettings
        {
            IconPalette = ["📌", "🐶"],
            IconPaletteVersion = 2,
        };

        settings.Normalize();

        Assert.Equal(["📌", "🐶"], settings.IconPalette);
    }

    [Fact]
    public void Normalize_EmptyIconPalette_RefillsWithDefaults()
    {
        var settings = new AppSettings { IconPalette = [] };

        settings.Normalize();

        Assert.Equal(AppSettings.DefaultIconPalette().Count, settings.IconPalette.Count);
        Assert.NotEmpty(settings.IconPalette);
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(10, 10)]
    [InlineData(90, 90)]
    [InlineData(150, 90)]
    public void Normalize_HoverOpacityBoostPercent_ClampedTo0To90(int input, int expected)
    {
        var settings = new AppSettings { HoverOpacityBoostPercent = input };

        settings.Normalize();

        Assert.Equal(expected, settings.HoverOpacityBoostPercent);
    }

    [Fact]
    public void Normalize_DefaultNoteWidthBelowMinWidth_RaisedToMinWidth()
    {
        var settings = new AppSettings();
        settings.Layout.UnfoldedMinWidth = 200;
        settings.Layout.DefaultNoteWidth = 100;

        settings.Normalize();

        Assert.Equal(200, settings.Layout.DefaultNoteWidth);
    }

    // 旧既定値 260 のまま保存された settings.json は新しい既定値 540 に移る。
    // 利用者が変えた幅と、移行済みの 260 は残す。
    [Theory]
    [InlineData(260, 0, 540)]
    [InlineData(300, 0, 300)]
    [InlineData(260, 1, 260)]
    public void Normalize_OldDefaultNoteWidth_MigratedOnce(double saved, int version, double expected)
    {
        var settings = new AppSettings();
        settings.Layout.DefaultNoteWidth = saved;
        settings.Layout.DefaultsVersion = version;

        settings.Normalize();

        Assert.Equal(expected, settings.Layout.DefaultNoteWidth);
        Assert.Equal(1, settings.Layout.DefaultsVersion);
    }

    [Fact]
    public void DefaultNoteWidth_Is540()
        => Assert.Equal(540, new AppSettings().Layout.DefaultNoteWidth);

    // 目印は既定で出す。設定を持たない古い settings.json でも出るようにする。
    [Fact]
    public void Defaults_TitleBarHiddenSpine_IsShownAtThreePixels()
    {
        var settings = new AppSettings();

        Assert.True(settings.ShowTitleBarHiddenSpine);
        Assert.Equal(3, settings.Layout.TitleBarHiddenSpineWidth);
    }

    // 既定は端から離す置き方。端に貼り付ける従来の見た目は設定で戻せる。
    [Fact]
    public void Defaults_TitleBarHiddenSpine_SitsOffTheEdge()
    {
        var settings = new AppSettings();

        Assert.Equal(AppSettings.SpineStyleInset, settings.TitleBarHiddenSpineStyle);
        Assert.Equal(8, settings.Layout.TitleBarHiddenSpineInset);
        // 画像だけの付箋でも、既定では帯の居場所を残す。
        Assert.Equal(AppSettings.ImageSpineGutter, settings.ImageOnlySpineStyle);
    }

    // 既定は角を 8 丸め・枠なし。設定を持たない settings.json もこの見た目になる。
    [Fact]
    public void Defaults_NoteFrame_IsRoundedAndBorderless()
    {
        var settings = new AppSettings();

        Assert.Equal(8, settings.Layout.NoteCornerRadius);
        Assert.Equal(AppSettings.NoteBorderNone, settings.NoteBorderColor);
        Assert.False(settings.MonochromeIcons);
    }

    [Theory]
    [InlineData(-2, 0)]
    [InlineData(0, 0)]
    [InlineData(6, 6)]
    [InlineData(16, 16)]
    [InlineData(40, 16)]
    public void Normalize_NoteCornerRadius_ClampedTo0To16(double input, double expected)
    {
        var settings = new AppSettings();
        settings.Layout.NoteCornerRadius = input;

        settings.Normalize();

        Assert.Equal(expected, settings.Layout.NoteCornerRadius);
    }

    // 決め打ちの3種類は表記ゆれを吸収し、色は "#RRGGBB" だけ通す。
    [Theory]
    [InlineData("Gray", "Gray")]
    [InlineData("gray", "Gray")]
    [InlineData("none", "None")]
    [InlineData("notecolor", "NoteColor")]
    [InlineData("blend", "Blend")]
    [InlineData("#ff3366", "#FF3366")]
    [InlineData("#abc", "#ABC")]
    [InlineData("#12345", "Gray")]
    [InlineData("cornflowerblue", "Gray")]
    [InlineData("", "Gray")]
    [InlineData(null, "Gray")]
    public void Normalize_NoteBorderColor_KeepsKnownNamesAndHexOnly(string? input, string expected)
    {
        var settings = new AppSettings { NoteBorderColor = input! };

        settings.Normalize();

        Assert.Equal(expected, settings.NoteBorderColor);
    }

    // 0 は「出さない」と見分けが付かず、太すぎると本文を圧迫する。
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-4, 1)]
    [InlineData(1, 1)]
    [InlineData(6, 6)]
    [InlineData(12, 12)]
    [InlineData(40, 12)]
    public void Normalize_TitleBarHiddenSpineWidth_ClampedTo1To12(double input, double expected)
    {
        var settings = new AppSettings();
        settings.Layout.TitleBarHiddenSpineWidth = input;

        settings.Normalize();

        Assert.Equal(expected, settings.Layout.TitleBarHiddenSpineWidth);
    }

    // 離しすぎると帯が本文の下に潜り込む。0（端に接する）までは許す。
    [Theory]
    [InlineData(-4, 0)]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    [InlineData(12, 12)]
    [InlineData(40, 12)]
    public void Normalize_TitleBarHiddenSpineInset_ClampedTo0To12(double input, double expected)
    {
        var settings = new AppSettings();
        settings.Layout.TitleBarHiddenSpineInset = input;

        settings.Normalize();

        Assert.Equal(expected, settings.Layout.TitleBarHiddenSpineInset);
    }

    // 綴り違いで帯が消えるより、既定の置き方に倒したほうが分かりやすい。
    [Theory]
    [InlineData("Edge", AppSettings.SpineStyleEdge)]
    [InlineData("edge", AppSettings.SpineStyleEdge)]
    [InlineData("Inset", AppSettings.SpineStyleInset)]
    [InlineData("", AppSettings.SpineStyleInset)]
    [InlineData("Floating", AppSettings.SpineStyleInset)]
    public void Normalize_TitleBarHiddenSpineStyle_FallsBackToInset(string input, string expected)
    {
        var settings = new AppSettings { TitleBarHiddenSpineStyle = input };

        settings.Normalize();

        Assert.Equal(expected, settings.TitleBarHiddenSpineStyle);
    }

    [Theory]
    [InlineData("Overlay", AppSettings.ImageSpineOverlay)]
    [InlineData("overlay", AppSettings.ImageSpineOverlay)]
    [InlineData("Hidden", AppSettings.ImageSpineHidden)]
    [InlineData("Gutter", AppSettings.ImageSpineGutter)]
    [InlineData("", AppSettings.ImageSpineGutter)]
    [InlineData("Behind", AppSettings.ImageSpineGutter)]
    public void Normalize_ImageOnlySpineStyle_FallsBackToGutter(string input, string expected)
    {
        var settings = new AppSettings { ImageOnlySpineStyle = input };

        settings.Normalize();

        Assert.Equal(expected, settings.ImageOnlySpineStyle);
    }
}
