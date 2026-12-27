using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ScreenPinNotes.Models;
using ScreenPinNotes.Services;
using ScreenPinNotes.ViewModels;
using ScreenPinNotes.Views;

namespace ScreenPinNotes.Tests;

/// <summary>折りたたみ・展開で、位置と大きさが1つの動きとして変わること。</summary>
[Collection("WPF")]
public class FoldMotionTests
{
    private sealed record Frame(double Left, double Top, double Width, double Height, double BodyWidth, bool BodyVisible);

    [WpfTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PositionAndSize_MoveTogetherWithoutTouchingTheSavedBounds(bool separated, bool hiddenTitle)
    {
        using var host = new Host(new StickyNote
        {
            X = 420, Y = 320, Width = 420, Height = 320,
            FoldedX = separated ? 200 : 420, FoldedY = separated ? 160 : 320,
            IsPositionSeparated = separated, IsTitleBarHidden = hiddenTitle,
            Content = "短い文章\n" + string.Join("\n", Enumerable.Repeat("本文の行", 20)),
        });
        var note = host.Note;

        foreach (var folding in new[] { true, false })
        {
            var start = host.Now();
            var frames = await host.Toggle();
            var end = host.Now();

            Assert.Equal(folding, note.IsFolded);
            var moving = frames.Where(f => f.Height > Math.Min(start.Height, end.Height) + 2 &&
                                           f.Height < Math.Max(start.Height, end.Height) - 2).ToList();
            Assert.True(moving.Count >= 2, $"動いている途中のコマが {moving.Count} しかありません");
            foreach (var f in moving)
            {
                // どの辺も、高さと同じ割合だけ進んでいる。
                var progress = (f.Height - start.Height) / (end.Height - start.Height);
                AssertAlong(start.Width, end.Width, progress, f.Width);
                AssertAlong(start.Left, end.Left, progress, f.Left);
                AssertAlong(start.Top, end.Top, progress, f.Top);
                // 本文は窓に合わせて組み直さず、開いた幅のまま切り取られる。
                Assert.True(f.BodyVisible);
                Assert.InRange(f.BodyWidth, 400, 420);
            }

            DevicePixelAssert.Near((420, 320), (note.X, note.Y), host.Window);
            DevicePixelAssert.Near(separated ? (200, 160) : (420, 320), (note.FoldedX!.Value, note.FoldedY!.Value), host.Window);
            Assert.Equal((420d, 320d), (note.Width, note.Height));
            var body = (RichTextBox)host.Window.FindName("ContentBox");
            Assert.True(double.IsNaN(body.Width) && double.IsNaN(body.Height));
        }
    }

    [WpfFact]
    public async Task SwitchingHalfway_EndsWhereItStarted()
    {
        using var host = new Host(new StickyNote
        {
            X = 420, Y = 320, Width = 420, Height = 320, FoldedX = 200, FoldedY = 160,
            IsPositionSeparated = true, Content = "本文",
        });
        host.Call("ToggleFold", (object?)null);
        await Task.Delay(50);
        await host.Toggle();
        Assert.False(host.Note.IsFolded);
        DevicePixelAssert.Near((420, 320), (host.Window.Left, host.Window.Top), host.Window);
        DevicePixelAssert.Near((420, 320), (host.Note.X, host.Note.Y), host.Window);
        DevicePixelAssert.Near((200, 160), (host.Note.FoldedX!.Value, host.Note.FoldedY!.Value), host.Window);
        Assert.Equal((420d, 320d), (host.Note.Width, host.Note.Height));
    }

    [WpfFact]
    public async Task VeryLongBody_AppearsOnlyAfterTheNoteIsOpen()
    {
        using var host = new Host(new StickyNote
        {
            X = 420, Y = 320, Width = 420, Height = 320, IsFolded = true,
            Content = string.Join("\n", Enumerable.Repeat("とても長い本文の行です。", 400)),
        });
        var frames = await host.Toggle();
        var moving = frames.Where(f => f.Height is > 60 and < 310).ToList();
        Assert.NotEmpty(moving);
        Assert.All(moving, f => Assert.False(f.BodyVisible));
        Assert.True(host.Now().BodyVisible);
        Assert.False(host.Note.IsFolded);
    }

    // 1pxの丸めが高さと各辺の両方に入るので、2pxまでは同じ動きとみなす。
    private static void AssertAlong(double from, double to, double progress, double actual)
        => Assert.InRange(actual, from + (to - from) * progress - 2.5, from + (to - from) * progress + 2.5);

    private sealed class Host : IDisposable
    {
        private readonly string _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ScreenPinNotes.Tests", Guid.NewGuid().ToString("N"));
        private readonly Func<bool>? _previous = Motion.Override;
        public StickyNote Note { get; }
        public StickyNoteWindow Window { get; }

        public Host(StickyNote note)
        {
            WpfApplicationFixture.Ensure();
            Motion.Override = () => true;
            Note = note;
            Window = new StickyNoteWindow(new StickyNoteViewModel(note, new AppSettings { EnableFoldAnimation = true }),
                new StorageService(_root));
            Window.Show();
            Window.UpdateLayout();
            Window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        public void Call(string name, params object?[] args) => typeof(StickyNoteWindow)
            .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(Window, args);

        public Frame Now()
        {
            var body = (RichTextBox)Window.FindName("ContentBox");
            return new Frame(Window.Left, Window.Top, Window.Width, Window.Height, body.ActualWidth, body.IsVisible);
        }

        public async Task<List<Frame>> Toggle()
        {
            var frames = new List<Frame>();
            void Record(object? s, EventArgs e) => frames.Add(Now());
            CompositionTarget.Rendering += Record;
            try
            {
                Call("ToggleFold", (object?)null);
                await Task.Delay((int)Motion.Normal.TotalMilliseconds + 200);
            }
            finally { CompositionTarget.Rendering -= Record; }
            Window.UpdateLayout();
            return frames;
        }

        public void Dispose()
        {
            Window.Close();
            Motion.Override = _previous;
            if (System.IO.Directory.Exists(_root)) System.IO.Directory.Delete(_root, true);
        }
    }
}
