using System.Runtime.InteropServices;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The Dock's icon of the running app on macOS (<c>NSApplication.applicationIconImage</c>). macOS gives a window no icon of
///  its own, so Avalonia's <c>Window.Icon</c> does nothing there, and Avalonia offers no call for the application's icon:
///  only a bundle's .icns gives one, and the app started outside a bundle (dotnet run, the executable) shows the generic icon.
/// </summary>
internal static class MacApplicationIcon
{
    /// <summary>
    ///  Shows <paramref name="png"/> as the application's icon. Call it on the main thread once Avalonia has set up the
    ///  application; false when macOS cannot read the picture.
    /// </summary>
    public static bool Set(byte[] png)
    {
        GCHandle pinned = GCHandle.Alloc(png, GCHandleType.Pinned);
        IntPtr data = IntPtr.Zero;
        IntPtr image = IntPtr.Zero;
        try
        {
            // alloc and init, not the class's convenience constructors: their objects are autoreleased, and no autorelease
            // pool may be in place before the run loop starts.
            data = ObjectiveC.Send(ObjectiveC.Send(ObjectiveC.Class("NSData"), ObjectiveC.Selector("alloc")), ObjectiveC.Selector("initWithBytes:length:"),
                pinned.AddrOfPinnedObject(), (nuint)png.Length);
            image = ObjectiveC.Send(ObjectiveC.Send(ObjectiveC.Class("NSImage"), ObjectiveC.Selector("alloc")), ObjectiveC.Selector("initWithData:"), data);
            if (image == IntPtr.Zero)
            {
                return false;
            }

            IntPtr application = ObjectiveC.Send(ObjectiveC.Class("NSApplication"), ObjectiveC.Selector("sharedApplication"));
            ObjectiveC.Send(application, ObjectiveC.Selector("setApplicationIconImage:"), image);
            return true;
        }
        finally
        {
            // The application keeps its own reference to the image.
            ObjectiveC.Release(image);
            ObjectiveC.Release(data);
            pinned.Free();
        }
    }
}
