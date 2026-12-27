// ScreenPinNotes - a desktop sticky notes app for Windows 11
// Copyright (C) 2026 umineko73
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, version 3 of the License.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ScreenPinNotes.Models;
using ScreenPinNotes.Services;
using ScreenPinNotes.Views;

namespace ScreenPinNotes.Tests;

/// <summary>ダイアログの形がそろっているか。下の帯があり、色の付いた主ボタンがその中に1つだけある。</summary>
public class DialogLayoutTests
{
    [WpfTheory]
    [InlineData("link")]
    [InlineData("color")]
    [InlineData("reminder")]
    [InlineData("import")]
    [InlineData("about")]
    public void Dialog_HasAFooterWithOneAccentButton(string kind)
    {
        WpfApplicationFixture.Ensure();
        var owner = new Window { ShowActivated = false };
        owner.Show();
        Window dialog = kind switch
        {
            "link" => new LinkEditDialog(owner, "label", "https://example.com"),
            "color" => new CustomColorDialog(null, "#FFFDE7", "#F9A825", false, new AppSettings(), () => { }),
            "reminder" => new ReminderDialog(DateTime.Now.AddHours(1)),
            "import" => new ImportConflictDialog(new StickyNote { Title = "Incoming" }),
            _ => new AboutWindow(),
        };
        try
        {
            dialog.Show();
            dialog.UpdateLayout();
            var footer = Find<Border>(dialog).Single(b => b.Name == "DialogFooter");
            Assert.Same(dialog.Resources["SettingsFooter"], footer.Background);

            var accent = ((SolidColorBrush)dialog.Resources["SettingsAccent"]).Color;
            var primary = Assert.Single(Find<Button>(dialog), b => b.Background is SolidColorBrush brush && brush.Color == accent);
            var buttons = Find<Button>(footer).ToList();
            Assert.Contains(primary, buttons);
            Assert.All(buttons, b => Assert.Equal(32, b.ActualHeight));

            // どのボタンも帯の中に収まり、重ならない。
            var spans = buttons.Select(b => (Left: b.TranslatePoint(new Point(), footer).X, b.ActualWidth)).OrderBy(s => s.Left).ToList();
            Assert.True(spans[0].Left >= 0);
            for (var i = 1; i < spans.Count; i++) Assert.True(spans[i].Left >= spans[i - 1].Left + spans[i - 1].ActualWidth);
            Assert.True(spans[^1].Left + spans[^1].ActualWidth <= footer.ActualWidth);
        }
        finally { dialog.Close(); owner.Close(); }
    }

    internal static IEnumerable<T> Find<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) yield return match;
            foreach (var found in Find<T>(child)) yield return found;
        }
    }
}
