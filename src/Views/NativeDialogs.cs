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
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace ScreenPinNotes.Views;

/// <summary>
/// Closes the Windows dialogs (file pickers, message boxes) that are still open when the app exits. They run
/// their own message loop inside the code that opened them, so shutting WPF down around one leaves the dialog
/// on the screen and the process alive until the user closes it.
/// </summary>
internal static class NativeDialogs
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(50);
    // A dialog that refuses to close must not keep the app from exiting.
    private const int MaxAttempts = 60;

    /// <summary>Cancels every Windows dialog of this thread, then runs <paramref name="next"/>.</summary>
    public static void CloseThen(Action next)
    {
        if (!CloseAll())
        {
            next();
            return;
        }
        // The caller is itself running inside the loop of the dialog, so it has to return before the dialog can.
        // Ask again each time: a message box in front of a file picker keeps the picker from closing.
        var attempts = 0;
        var timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = Interval };
        timer.Tick += (_, _) =>
        {
            if (++attempts < MaxAttempts && CloseAll()) return;
            timer.Stop();
            next();
        };
        timer.Start();
    }

    private static bool CloseAll()
    {
        bool any = false, reachable = false;
        EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            var name = new StringBuilder(16);
            GetClassName(window, name, name.Capacity);
            if (name.ToString() != "#32770" || !IsWindowVisible(window)) return true;
            any = true;
            if (!IsWindowEnabled(window)) return true;
            reachable = true;
            PostMessage(window, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
        if (any && !reachable) CloseModalWindow();
        return any;
    }

    /// <summary>
    /// Every Windows dialog is disabled, so one of our own modal windows, such as a reminder alert, is in front.
    /// A modal window disables all others of the thread, which leaves it as the one still enabled, apart from a
    /// note opened since and its folded-position ghost. Closing a note means hiding it, and the note keeps using
    /// its ghost if the exit is called off, so those are left alone.
    /// </summary>
    private static void CloseModalWindow()
    {
        Window? modal = null;
        EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            if (!IsWindowVisible(window) || !IsWindowEnabled(window) ||
                HwndSource.FromHwnd(window)?.RootVisual is not Window found ||
                found is StickyNoteWindow or FoldedPositionGhost) return true;
            modal = found;
            return false;
        }, IntPtr.Zero);
        modal?.Close();
    }

    private const int WM_CLOSE = 0x0010;
    private delegate bool WindowCallback(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint thread, WindowCallback callback, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr window);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
}
