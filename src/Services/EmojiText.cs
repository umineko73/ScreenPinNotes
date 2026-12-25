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
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using WpfColor      = System.Windows.Media.Color;
using WpfFontFamily = System.Windows.Media.FontFamily;

namespace ScreenPinNotes.Services;

/// <summary>
/// 本文や1行表示の絵文字に色を付ける。WPF はカラー絵文字を描けないので、アイコン用に
/// 焼いてある画像（<see cref="EmojiRenderer"/>）を文字の背景として敷き、文字は透明にする。
/// 画像の部品に置き換えると、選択してコピーしたときにその絵文字が抜けてしまう。
/// 焼いていない絵文字は、これまでどおり白黒の文字のまま。
/// </summary>
public static class EmojiText
{
    private static readonly WpfFontFamily Font = new("Segoe UI Emoji");
    // Brushes.Transparent は透明な「白」で、RTF へコピーすると透明度が落ちて
    // 白い文字になる。透明な黒なら、貼り付け先で普通の文字として見える。
    private static readonly SolidColorBrush Hidden = CreateHidden();

    // 焼いた絵が黒っぽい線だけのもの。文字色で描くほうが、暗い付箋でも読める。
    private static readonly HashSet<string> KeepAsText = ["☐", "🎵"];

    // 先頭の char から候補を引く。絵文字の無い文字列はここだけで素通りする。
    private static readonly Lazy<ILookup<char, string>> Icons = new(() => EmojiRenderer.BakedGlyphs
        .Where(icon => !KeepAsText.Contains(icon) && EmojiRenderer.HasBakedImage(icon))
        .OrderByDescending(icon => icon.Length)
        .ToLookup(icon => icon[0]));

    public readonly record struct Span(int Start, int Length, string Icon);

    /// <summary>色を付けられる絵文字の位置。</summary>
    public static List<Span> Find(string text)
    {
        var spans = new List<Span>();
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] < 0x2000) continue;
            foreach (var icon in Icons.Value[text[i]])
            {
                if (string.CompareOrdinal(text, i, icon, 0, icon.Length) != 0) continue;
                var end = i + icon.Length;
                // 絵文字表示の指定（U+FE0F）は絵文字の一部。
                if (end < text.Length && text[end] == '\uFE0F') end++;
                if (!IsPartOfLongerEmoji(text, i, end))
                {
                    spans.Add(new Span(i, end - i, icon));
                    i = end - 1;
                }
                break;
            }
        }
        return spans;
    }

    // 文字表示の指定（U+FE0E）、肌の色、ZWJ でつながる絵文字は、一部だけ色を付けると別の絵になる。
    private static bool IsPartOfLongerEmoji(string text, int start, int end)
        => start > 0 && text[start - 1] == '\u200D' ||
           end < text.Length && (text[end] is '\uFE0E' or '\u200D' or '\u20E3' ||
               text[end] == '\uD83C' && end + 1 < text.Length && text[end + 1] is >= '\uDFFB' and <= '\uDFFF');

    /// <summary>文字列を、絵文字だけ色付きにした Run に分ける。文字はすべて残る。</summary>
    public static IEnumerable<Run> Split(string text)
    {
        var position = 0;
        foreach (var span in Find(text))
        {
            if (span.Start > position)
                yield return new Run(text[position..span.Start]);
            yield return CreateRun(text.Substring(span.Start, span.Length), span.Icon);
            position = span.Start + span.Length;
        }
        if (position < text.Length || position == 0)
            yield return new Run(text[position..]);
    }

    private static Run CreateRun(string text, string icon)
    {
        // 同じブラシを使い回すと、続けて並んだ同じ絵文字の背景が1枚につながりかねない。
        var brush = new ImageBrush(EmojiRenderer.Render(icon)) { Stretch = Stretch.Uniform };
        brush.Freeze();
        return new Run(text) { FontFamily = Font, Foreground = Hidden, Background = brush };
    }

    private static SolidColorBrush CreateHidden()
    {
        var brush = new SolidColorBrush(WpfColor.FromArgb(0, 0, 0, 0));
        brush.Freeze();
        return brush;
    }

    /// <summary>幅を測るときも、絵文字を実際に描くのと同じ書体にする。</summary>
    public static void ApplyFont(FormattedText measured, string text)
    {
        foreach (var span in Find(text))
            measured.SetFontFamily(Font, span.Start, span.Length);
    }

    // ─── TextBlock 用 ────────────────────────────────────────────

    /// <summary>
    /// 表示する文字。TextBlock.Text の代わりに結び付けると、絵文字に色が付く。
    /// Text へ結び付けたまま中身を差し替えると結び付けが外れ、以後の変更が届かなくなる。
    /// </summary>
    public static readonly DependencyProperty SourceProperty = DependencyProperty.RegisterAttached(
        "Source", typeof(string), typeof(EmojiText), new PropertyMetadata("", (target, e) =>
        {
            if (target is TextBlock block) SetText(block, (string?)e.NewValue ?? "");
        }));

    public static string? GetSource(DependencyObject target) => (string?)target.GetValue(SourceProperty);
    public static void SetSource(DependencyObject target, string? value) => target.SetValue(SourceProperty, value);

    /// <summary>文字を入れ替える。<see cref="TextBlock.Text"/> からは元の文字が読める。</summary>
    public static void SetText(TextBlock block, string text)
    {
        block.Text = text;
        if (Find(text).Count == 0) return;
        block.Inlines.Clear();
        block.Inlines.AddRange(Split(text));
    }
}
