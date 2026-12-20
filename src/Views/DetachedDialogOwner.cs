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

using System.Windows.Interop;

namespace ScreenPinNotes.Views;

/// <summary>
/// An invisible window that owns a Windows dialog opened from the tray. A WinForms dialog without an owner takes
/// the thread's active window, which at that moment is the tray menu's own popup. WPF destroys that popup shortly
/// after the menu closes (about 0.2 s with the fade), and Windows destroys every window it owns along with it, so
/// the dialog flashed and vanished. Delaying the dialog does not help unless the delay outlasts the popup.
/// </summary>
internal sealed class DetachedDialogOwner : System.Windows.Forms.IWin32Window, IDisposable
{
    private readonly HwndSource _window;

    public DetachedDialogOwner()
    {
        // At the pointer, so that the dialog opens on the monitor in use.
        var pointer = System.Windows.Forms.Cursor.Position;
        _window = new HwndSource(new HwndSourceParameters("ScreenPinNotesDialogOwner")
        {
            PositionX = pointer.X,
            PositionY = pointer.Y,
            Width = 0,
            Height = 0,
            WindowStyle = unchecked((int)0x80000000), // WS_POPUP without WS_VISIBLE
            // The dialog inherits this from its owner. It has no taskbar button, so a pinned note or another
            // app in front of it would leave the notes disabled for no visible reason.
            ExtendedWindowStyle = 0x00000008, // WS_EX_TOPMOST
        });
    }

    public IntPtr Handle => _window.Handle;

    public static System.Windows.Forms.DialogResult Show(System.Windows.Forms.CommonDialog dialog)
    {
        using var owner = new DetachedDialogOwner();
        return dialog.ShowDialog(owner);
    }

    public void Dispose() => _window.Dispose();
}
