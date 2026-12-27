// ScreenPinNotes - a desktop sticky notes app for Windows 11
// Copyright (C) 2026 umineko73
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, version 3 of the License.

using System.Windows;
using System.Windows.Controls;
using WpfButton = System.Windows.Controls.Button;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ScreenPinNotes.Views;

/// <summary>
/// ダイアログの共通の形。本文の余白、下の帯、ボタンの大きさと並びを1か所で決める。
/// 帯の右に、主ボタン（色付き）、キャンセルの順で並べる。
/// </summary>
internal static class DialogLayout
{
    /// <summary>本文のまわりの余白。</summary>
    public static Thickness BodyMargin { get; } = new(20, 20, 20, 16);

    /// <summary>帯に置くボタン。<paramref name="style"/> は主ボタンの "AccentButton" / "DangerButton"。</summary>
    public static WpfButton Button(string text, string? style = null)
    {
        var button = new WpfButton { Content = text, MinWidth = 96, Height = 32, Padding = new Thickness(14, 0, 14, 0) };
        if (style != null) button.SetResourceReference(FrameworkElement.StyleProperty, style);
        return button;
    }

    /// <param name="aside">帯の左端に離して置くボタン（「解除」など、確定でも取り消しでもない操作）。</param>
    public static UIElement Build(FrameworkElement body, IEnumerable<WpfButton> buttons, WpfButton? aside = null)
    {
        var right = new StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = WpfHorizontalAlignment.Right,
        };
        foreach (var button in buttons)
        {
            if (right.Children.Count > 0) button.Margin = new Thickness(8, 0, 0, 0);
            right.Children.Add(button);
        }
        var bar = new DockPanel();
        if (aside != null)
        {
            DockPanel.SetDock(aside, Dock.Left);
            bar.Children.Add(aside);
        }
        bar.Children.Add(right);

        var footer = new Border
        {
            Name = "DialogFooter",
            Padding = new Thickness(20, 12, 20, 12), BorderThickness = new Thickness(0, 1, 0, 0),
            Child = bar,
        };
        footer.SetResourceReference(Border.BackgroundProperty, "SettingsFooter");
        footer.SetResourceReference(Border.BorderBrushProperty, "SettingsDivider");

        var root = new DockPanel();
        root.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty, "SettingsBackground");
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        body.Margin = BodyMargin;
        root.Children.Add(body);
        return root;
    }

    /// <summary>ダイアログの文字。</summary>
    public static void ApplyFont(Window window)
    {
        window.FontFamily = new System.Windows.Media.FontFamily("Yu Gothic UI");
        window.FontSize = 13;
    }
}
