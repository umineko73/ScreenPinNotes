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

using ScreenPinNotes.Models;
using ScreenPinNotes.Services;
using System.Windows.Media;

namespace ScreenPinNotes.Tests;

public class NoteAppearanceTests
{
    [Theory]
    [InlineData(50, 20, false, false, 128)]
    [InlineData(50, 20, true, false, 178)]
    [InlineData(90, 20, true, false, 255)]
    [InlineData(10, 20, false, true, 255)]
    [InlineData(-10, 0, false, false, 26)]
    public void OpacityAppliesToPanelsButKeepsTextReadable(
        int opacity, int boost, bool hovered, bool forceOpaque, byte expectedAlpha)
    {
        var appearance = new NoteAppearance(
            new StickyNote { OpacityPercent = opacity },
            new AppSettings { HoverOpacityBoostPercent = boost },
            forceOpaque, hovered);

        Assert.Equal(expectedAlpha, Assert.IsType<SolidColorBrush>(appearance.BackgroundBrush).Color.A);
        Assert.Equal(expectedAlpha, Assert.IsType<SolidColorBrush>(appearance.HeaderBrush).Color.A);
        Assert.Equal((byte)255, Assert.IsType<SolidColorBrush>(appearance.TextForeground).Color.A);
    }

    [Fact]
    public void UnknownPresetFallsBackToYellow()
    {
        var settings = new AppSettings();
        var unknown = new NoteAppearance(new StickyNote { ColorKey = "unknown" }, settings);
        var yellow = new NoteAppearance(new StickyNote { ColorKey = "yellow" }, settings);

        Assert.Equal(Assert.IsType<SolidColorBrush>(yellow.BackgroundBrush).Color,
            Assert.IsType<SolidColorBrush>(unknown.BackgroundBrush).Color);
    }

    // どのパレットもライト11色・ダーク11色で、ライトの地は明るく、ダークの地は暗い。
    [Theory]
    [InlineData(NoteAppearance.PaletteClassic)]
    [InlineData(NoteAppearance.PaletteModern)]
    [InlineData(NoteAppearance.PaletteSoft)]
    public void PaletteHasElevenLightAndElevenDarkColors(string palette)
    {
        Assert.Equal(11, NoteAppearance.LightPresetKeys(palette).Count());
        Assert.Equal(11, NoteAppearance.DarkPresetKeys(palette).Count());
        foreach (var key in NoteAppearance.LightPresetKeys(palette))
            Assert.False(NoteAppearance.UsesDarkColors(new StickyNote { ColorKey = key }), key);
        foreach (var key in NoteAppearance.DarkPresetKeys(palette))
            Assert.True(NoteAppearance.UsesDarkColors(new StickyNote { ColorKey = key }), key);
    }

    // パレットどうしで色のキーが重ならない（どのパレットの色も、選び直さずに描ける）。
    [Fact]
    public void PaletteKeysAreUniqueAcrossPalettes()
    {
        var all = NoteAppearance.Palettes.SelectMany(p => p.Light.Concat(p.Dark)).Select(c => c.Key).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
        Assert.Equal(all.Count, NoteAppearance.Presets.Count);
        Assert.Equal(NoteAppearance.PaletteClassic, NoteAppearance.PaletteFor("unknown").Id);
        Assert.Equal(NoteAppearance.PaletteModern, NoteAppearance.PaletteFor("modern").Id);
    }

    // パレットを切り替えると、同じ段・同じ列（同じ色相）の色になる。カスタムや旧パレットの色はそのまま。
    [Theory]
    [InlineData("yellow", NoteAppearance.PaletteModern, "modern-yellow")]
    [InlineData("dark-forest", NoteAppearance.PaletteSoft, "soft-dark-green")]
    [InlineData("modern-green", NoteAppearance.PaletteClassic, "green")]
    [InlineData("soft-dark-blue", NoteAppearance.PaletteModern, "modern-dark-blue")]
    [InlineData("custom", NoteAppearance.PaletteModern, "custom")]
    [InlineData("amber", NoteAppearance.PaletteSoft, "amber")]
    public void ColorKeyForPalette_KeepsTheHueAndTone(string key, string palette, string expected)
        => Assert.Equal(expected, NoteAppearance.ColorKeyForPalette(key, palette));

    // 新しいパレットでも、ライト・ダークの対はそのパレットの中で取る。
    [Theory]
    [InlineData("modern-green", "modern-dark-green")]
    [InlineData("soft-gray", "soft-dark-gray")]
    public void ThemeCounterpart_StaysWithinThePalette(string light, string dark)
    {
        Assert.Equal(dark, NoteAppearance.ThemeCounterpart(light));
        Assert.Equal(light, NoteAppearance.ThemeCounterpart(dark));
        Assert.Equal(dark, NoteAppearance.ColorKeyForTheme(light, darkTheme: true));
    }

    // パレットの同じ列の色がテーマ切り替えの対になる。
    [Theory]
    [InlineData("yellow", "dark-olive")]
    [InlineData("orange", "dark-rust")]
    [InlineData("brown", "dark-coffee")]
    [InlineData("red", "dark-wine")]
    [InlineData("pink", "dark-plum")]
    [InlineData("purple", "dark-indigo")]
    [InlineData("blue", "dark-navy")]
    [InlineData("sky", "dark-sky")]
    [InlineData("teal", "dark-teal")]
    [InlineData("green", "dark-forest")]
    [InlineData("gray", "dark-charcoal")]
    public void ThemeCounterpart_PairsTheSameColumnOfThePalette(string light, string dark)
    {
        Assert.Equal(dark, NoteAppearance.ThemeCounterpart(light));
        Assert.Equal(light, NoteAppearance.ThemeCounterpart(dark));
    }

    [Fact]
    public void ThemeCounterpart_IsAOneToOneMappingOverTheWholePalette()
    {
        foreach (var key in NoteAppearance.Presets.Keys)
        {
            var other = NoteAppearance.ThemeCounterpart(key);
            Assert.NotNull(other);
            Assert.Equal(key, NoteAppearance.ThemeCounterpart(other!));
        }
    }

    [Theory]
    [InlineData("yellow", true, "dark-olive")]
    [InlineData("dark-olive", true, "dark-olive")]
    [InlineData("dark-olive", false, "yellow")]
    [InlineData("yellow", false, "yellow")]
    [InlineData("custom", true, "custom")]
    [InlineData("custom", false, "custom")]
    [InlineData("amber", true, "amber")]
    [InlineData("unknown", false, "unknown")]
    public void ColorKeyForTheme_ConvertsOnlyPaletteColorsOfTheOtherTone(string key, bool darkTheme, string expected)
        => Assert.Equal(expected, NoteAppearance.ColorKeyForTheme(key, darkTheme));

    [Fact]
    public void ColorKeyForTheme_RoundTripsEveryPaletteColor()
    {
        foreach (var key in NoteAppearance.Presets.Keys)
        {
            var dark = NoteAppearance.ColorKeyForTheme(key, darkTheme: true);
            Assert.True(NoteAppearance.UsesDarkColors(new StickyNote { ColorKey = dark }), key);
            var back = NoteAppearance.ColorKeyForTheme(dark, darkTheme: false);
            Assert.False(NoteAppearance.UsesDarkColors(new StickyNote { ColorKey = back }), key);
        }
    }

    // ライトの色はアプリをダークテーマにしても暗く塗り替えない。
    [Fact]
    public void LightPresetsKeepTheirColorsUnderTheDarkTheme()
    {
        foreach (var key in NoteAppearance.Palettes.SelectMany(p => p.Light).Select(c => c.Key))
        {
            var note = new StickyNote { ColorKey = key };
            var light = new NoteAppearance(note, new AppSettings { Theme = "Light" });
            var dark = new NoteAppearance(note, new AppSettings { Theme = "Dark" });

            Assert.Equal(ColorOf(light.BackgroundBrush), ColorOf(dark.BackgroundBrush));
            Assert.Equal(ColorOf(light.TitleBarBrush), ColorOf(dark.TitleBarBrush));
            Assert.Equal(ColorOf(light.TextForeground), ColorOf(dark.TextForeground));
        }
    }

    // パレットから外した色の付箋も、保存したときの色のまま描く。
    [Fact]
    public void RemovedPresetsStillRenderTheirOriginalColors()
    {
        var amber = new NoteAppearance(new StickyNote { ColorKey = "amber", OpacityPercent = 100 }, new AppSettings());

        Assert.DoesNotContain("amber", NoteAppearance.Presets.Keys);
        Assert.Equal("#FFFEF3C7", ColorOf(amber.BackgroundBrush).ToString());
        Assert.Equal("#FFB45309", ColorOf(amber.HeaderBrush).ToString());
    }

    [Theory]
    [InlineData("#FFF0F5", "#C71585", false, 0.10)]
    [InlineData("#203040", "#FFCC00", true, 0.30)]
    public void CustomColors_TitleBarIsTheBackgroundMadeSlightlyDarker(
        string background, string accent, bool dark, double darken)
    {
        var note = new StickyNote
        {
            ColorKey = NoteAppearance.CustomColorKey, OpacityPercent = 100,
            CustomBackgroundColor = background, CustomAccentColor = accent,
        };
        var appearance = new NoteAppearance(note, new AppSettings());
        var bg = (Color)ColorConverter.ConvertFromString(background);
        byte Darker(byte v) => (byte)Math.Round(v * (1 - darken));

        Assert.Equal(bg, ColorOf(appearance.BackgroundBrush));
        Assert.Equal((Color)ColorConverter.ConvertFromString(accent), ColorOf(appearance.HeaderBrush));
        Assert.Equal(Color.FromRgb(Darker(bg.R), Darker(bg.G), Darker(bg.B)), ColorOf(appearance.TitleBarBrush));
        Assert.Equal(dark, NoteAppearance.UsesDarkColors(note));
        AssertReadable(appearance.TitleBarBrush, appearance.TitleBarForeground);
        AssertReadable(appearance.BackgroundBrush, appearance.TextForeground);
    }

    [Fact]
    public void CustomColors_FallBackToYellowWhenUnreadable()
    {
        var settings = new AppSettings();
        var broken = new NoteAppearance(new StickyNote { ColorKey = NoteAppearance.CustomColorKey, CustomBackgroundColor = "nope" }, settings);
        var yellow = new NoteAppearance(new StickyNote { ColorKey = "yellow" }, settings);

        Assert.Equal(ColorOf(yellow.BackgroundBrush), ColorOf(broken.BackgroundBrush));
    }

    // リマインダーの色が最も濃いときも、どの付箋の色でも本文が読め、縁とベルが見える。
    [Fact]
    public void ReminderColors_StayReadableOnEveryPreset()
    {
        static double Luma(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
        foreach (var key in NoteAppearance.Palettes.SelectMany(p => p.Light.Concat(p.Dark)).Select(c => c.Key))
        {
            var look = new NoteAppearance(new StickyNote { ColorKey = key, OpacityPercent = 40 }, new AppSettings());
            var (accent, back) = (ColorOf(look.ReminderBrush), ColorOf(look.BackgroundBrush));
            Assert.Equal(255, accent.A); // 半透明の付箋でも、知らせは薄くしない
            var peak = Luma(back) + (Luma(accent) - Luma(back)) * ScreenPinNotes.Views.StickyNoteWindow.ReminderTintPeak;
            Assert.True(Math.Abs(peak - Luma(ColorOf(look.TextForeground))) > 0.4, key);
            Assert.True(Math.Abs(Luma(accent) - Luma(back)) > 0.15, key);
            Assert.True(Math.Abs(Luma(accent) - Luma(ColorOf(look.ReminderGlyphBrush))) > 0.35, key);
        }
    }

    [Fact]
    public void ReminderColor_FallsBackToTheTextWhenTheAccentWouldNotShow()
    {
        var note = new StickyNote
        {
            ColorKey = NoteAppearance.CustomColorKey, CustomBackgroundColor = "#FFF8E0", CustomAccentColor = "#FFF0D0",
        };
        var look = new NoteAppearance(note, new AppSettings());
        Assert.Equal(ColorOf(look.TextForeground), ColorOf(look.ReminderBrush));
    }

    private static Color ColorOf(System.Windows.Media.Brush brush) => Assert.IsType<SolidColorBrush>(brush).Color;

    private static void AssertReadable(System.Windows.Media.Brush background, System.Windows.Media.Brush foreground)
    {
        static double Brightness(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
        Assert.True(Math.Abs(Brightness(ColorOf(background)) - Brightness(ColorOf(foreground))) > 0.45);
    }
}
