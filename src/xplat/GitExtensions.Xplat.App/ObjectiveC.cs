using System.Runtime.InteropServices;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The calls into macOS's Objective-C runtime for what Avalonia offers no call for.
/// </summary>
internal static class ObjectiveC
{
    private const string Library = "/usr/lib/libobjc.A.dylib";

    public static IntPtr Class(string name) => objc_getClass(name);

    public static IntPtr Selector(string name) => sel_registerName(name);

    public static void Release(IntPtr instance)
    {
        if (instance != IntPtr.Zero)
        {
            Send(instance, Selector("release"));
        }
    }

    // objc_msgSend takes the arguments of the method it calls, so each signature used gets its own declaration.
    [DllImport(Library, EntryPoint = "objc_msgSend")]
    public static extern IntPtr Send(IntPtr receiver, IntPtr selector);

    [DllImport(Library, EntryPoint = "objc_msgSend")]
    public static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr argument);

    [DllImport(Library, EntryPoint = "objc_msgSend")]
    public static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr bytes, nuint length);

    [DllImport(Library)]
    private static extern IntPtr objc_getClass([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(Library)]
    private static extern IntPtr sel_registerName([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
}
