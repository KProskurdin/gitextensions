using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The title bar of WinForms' message boxes and small dialogs, which Avalonia has no property for: no program icon
///  (<c>Form.ShowIcon</c> off), and a disabled close button for a question that must be answered with a button.
/// </summary>
internal static class NativeDialogFrame
{
    /// <summary>
    ///  Leaves the program's icon out of the title bar. Only Windows shows one.
    /// </summary>
    public static void HideIcon(Window window)
    {
        if (OperatingSystem.IsWindows())
        {
            window.Opened += (_, _) => WithHandle(window, Native.RemoveIcon);
        }
    }

    /// <summary>
    ///  Keeps the user from closing <paramref name="window"/> by its title bar or the system's key, as Windows does for a
    ///  question without a Cancel button; the program and the owner's closing still close it.
    /// </summary>
    public static void DisableClose(Window window)
    {
        window.Closing += (_, e) => e.Cancel |= e is { IsProgrammatic: false, CloseReason: WindowCloseReason.WindowClosing };
        if (OperatingSystem.IsWindows())
        {
            window.Opened += (_, _) => WithHandle(window, Native.DisableCloseButton);
        }
    }

    private static void WithHandle(Window window, Action<nint> action)
    {
        // The headless tests' windows have no handle of Windows.
        if (window.TryGetPlatformHandle() is { HandleDescriptor: "HWND", Handle: not 0 } handle)
        {
            action(handle.Handle);
        }
    }

    private static class Native
    {
        private const int ExtendedStyle = -20;
        private const int DialogModalFrame = 0x0001;
        private const uint SetIconMessage = 0x0080;
        private const uint CloseCommand = 0xF060;
        private const uint Grayed = 0x0001;

        // SWP_NOSIZE, SWP_NOMOVE, SWP_NOZORDER, SWP_NOACTIVATE and SWP_FRAMECHANGED.
        private const uint FrameChanged = 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020;

        public static void RemoveIcon(nint window)
        {
            SetWindowLong(window, ExtendedStyle, GetWindowLong(window, ExtendedStyle) | DialogModalFrame);
            SendMessage(window, SetIconMessage, 0, 0);
            SendMessage(window, SetIconMessage, 1, 0);
            SetWindowPos(window, 0, 0, 0, 0, 0, FrameChanged);
        }

        public static void DisableCloseButton(nint window)
            => EnableMenuItem(GetSystemMenu(window, revert: false), CloseCommand, Grayed);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(nint window, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowLong(nint window, int index, int value);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern nint SendMessage(nint window, uint message, nint first, nint second);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern nint GetSystemMenu(nint window, [MarshalAs(UnmanagedType.Bool)] bool revert);

        [DllImport("user32.dll")]
        private static extern int EnableMenuItem(nint menu, uint item, uint flags);
    }
}
