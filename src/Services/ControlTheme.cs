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

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using SystemColors = System.Windows.SystemColors;

namespace ScreenPinNotes.Services;

/// <summary>Window-scoped palette and templates, independent of the Windows theme.</summary>
public static class ControlTheme
{
    private static readonly DependencyProperty InstalledProperty = DependencyProperty.RegisterAttached(
        "Installed", typeof(bool), typeof(ControlTheme), new PropertyMetadata(false));

    /// <param name="page">設定や一覧のように、少し暗い地にカードを浮かせる画面。</param>
    public static void Apply(Window window, bool dark, bool dialog = false, bool page = false)
    {
        if (!(bool)window.GetValue(InstalledProperty))
        {
            window.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/ScreenPinNotes;component/Resources/" +
                    (dialog ? "SettingsStyles.xaml" : "ControlStyles.xaml")),
            });
            window.SetValue(InstalledProperty, true);
            window.SourceInitialized += (_, _) => ApplyCaption(window);
        }
        var palette = UiPalette.For(dark);
        void Set(string key, System.Windows.Media.Color color) => window.Resources[key] = UiPalette.Brush(color);
        Set("SettingsBackground", page ? palette.Page : palette.Window);
        Set("SettingsSurface", page ? palette.ControlOnCard : palette.Control);
        Set("SettingsCard", palette.Card);
        Set("SettingsCardBorder", palette.CardBorder);
        Set("SettingsText", palette.Text);
        Set("SettingsBorder", palette.Border);
        Set("SettingsHover", palette.Hover);
        Set("ControlThumb", palette.Thumb);
        Set("SettingsMuted", palette.Muted);
        Set("SettingsDivider", palette.Divider);
        Set("SettingsFooter", palette.Footer);
        Set("SettingsAccent", palette.Accent);
        Set("SettingsOnAccent", palette.OnAccent);
        Set("SettingsDanger", palette.Danger);
        Set("SettingsSwitchOff", palette.SwitchOff);
        var surface = window.Resources["SettingsSurface"];
        var text = window.Resources["SettingsText"];
        var hover = window.Resources["SettingsHover"];
        // Default list selection and the ScrollViewer corner also use system resources.
        foreach (var key in new[] { SystemColors.ControlBrushKey, SystemColors.WindowBrushKey, SystemColors.ScrollBarBrushKey })
            window.Resources[key] = surface;
        foreach (var key in new[] { SystemColors.ControlTextBrushKey, SystemColors.WindowTextBrushKey })
            window.Resources[key] = text;
        window.Resources[SystemColors.HighlightBrushKey] = UiPalette.Brush(dark
            ? System.Windows.Media.Color.FromRgb(0x40, 0x5F, 0x80) : System.Windows.Media.Color.FromRgb(0xC9, 0xDE, 0xF5));
        window.Resources[SystemColors.HighlightTextBrushKey] = text;
        window.Resources[SystemColors.InactiveSelectionHighlightBrushKey] = hover;
        window.Resources[SystemColors.InactiveSelectionHighlightTextBrushKey] = text;
        if (dialog)
        {
            window.SetResourceReference(Window.BackgroundProperty, "SettingsBackground");
            window.SetResourceReference(Window.ForegroundProperty, "SettingsText");
        }
        ApplyCaption(window);
    }

    private static void ApplyCaption(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero || window.WindowStyle == WindowStyle.None) return;
        if (window.Resources["SettingsBackground"] is not SolidColorBrush background ||
            window.Resources["SettingsText"] is not SolidColorBrush foreground) return;
        // Explicit caption/text COLORREF values work even when Windows is in light mode.
        // https://learn.microsoft.com/windows/win32/api/dwmapi/ne-dwmapi-dwmwindowattribute
        int ColorRef(System.Windows.Media.Color color) => color.R | color.G << 8 | color.B << 16;
        var caption = ColorRef(background.Color);
        var text = ColorRef(foreground.Color);
        DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));
        DwmSetWindowAttribute(handle, 36, ref text, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
