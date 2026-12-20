using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The Windows calls that put a terminal program's window into the Console tab (upstream's <c>MinttyControl</c> and its
///  <c>NativeMethods</c>).
/// </summary>
[SupportedOSPlatform("windows")]
internal static class ConsoleWindows
{
    private const string MinttyClass = "mintty";
    private const int MaxClassName = 20;
    private const int StyleIndex = -16;
    private const int ExtendedStyleIndex = -20;
    private const int FirstChild = 5;
    private const int HideWindow = 0;
    private const int ShowWithoutFocus = 8;
    private const int Child = 0x40000000;
    private const int CaptionBorderAndFrame = 0x00C00000 | 0x00800000 | 0x00040000;
    private const int ExtendedEdgesAndTaskbar = 0x00000200 | 0x00000100 | 0x00040000;
    private const int ToolWindow = 0x00000080;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;
    private const uint FrameChanged = 0x0020;
    private const uint ShowFlag = 0x0040;
    private const uint Asynchronous = 0x4000;
    private const uint AbortIfHung = 0x0002;
    private const uint KeyDown = 0x0100;
    private const uint KeyUp = 0x0101;
    private const uint Character = 0x0102;
    private const int ReturnKey = 0x0D;
    private const uint ResponseTimeout = 5000;
    private const int ExtendedLimits = 9;
    private const int ProcessIdList = 3;
    private const int MaximumJobProcesses = 256;
    private const uint KillOnClose = 0x2000;
    private const uint CloseCommand = 0xF060;
    private const uint Grayed = 1;

    public static void Show(nint window, nint parent)
    {
        Native.SetParent(window, parent);
        Native.ShowWindow(window, ShowWithoutFocus);
    }

    public static void Hide(nint window, nint parent)
    {
        Native.ShowWindow(window, HideWindow);
        Native.SetParent(window, parent);
    }

    /// <summary>
    ///  Upstream's <c>CP_NOCLOSE_BUTTON</c>: the window's close button is there and does nothing.
    /// </summary>
    public static void DisableCloseButton(nint window)
        => Native.EnableMenuItem(Native.GetSystemMenu(window, revert: false), CloseCommand, Grayed);

    public static nint ChildOf(nint window) => Native.GetWindow(window, FirstChild);

    /// <summary>
    ///  Upstream's <c>FindMinttyWindowForProcess</c>: 0 while it has none yet.
    /// </summary>
    public static nint FindMintty(int processId)
    {
        nint found = 0;
        Native.EnumWindows((window, parameter) =>
        {
            Native.GetWindowThreadProcessId(window, out uint owner);
            char[] name = new char[MaxClassName];
            if (owner != (uint)processId || new string(name, 0, Native.GetClassName(window, name, name.Length)) != MinttyClass)
            {
                return true;
            }

            found = window;
            return false;
        }, 0);
        return found;
    }

    /// <summary>
    ///  Upstream's <c>EmbedWindowAsync</c>: makes <paramref name="window"/>, another program's, a child of
    ///  <paramref name="parent"/> without a frame.
    /// </summary>
    public static void TakeIn(nint window, nint parent)
    {
        // The calls below wait for the other program, so first see that it answers.
        if (Native.SendMessageTimeout(window, 0, 0, 0, AbortIfHung, ResponseTimeout, out _) == 0)
        {
            throw new TimeoutException("The mintty window does not respond.");
        }

        int style = Native.GetWindowLong(window, StyleIndex);
        _ = Native.SetWindowLong(window, StyleIndex, (style & ~CaptionBorderAndFrame) | Child);
        int extended = Native.GetWindowLong(window, ExtendedStyleIndex);
        _ = Native.SetWindowLong(window, ExtendedStyleIndex, (extended & ~ExtendedEdgesAndTaskbar) | ToolWindow);
        if (Native.SetParent(window, parent) == 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        Native.GetClientRect(parent, out Rectangle size);
        Native.SetWindowPos(window, 0, 0, 0, size.Right, size.Bottom, NoZOrder | FrameChanged | NoActivate | ShowFlag | Asynchronous);
    }

    /// <summary>
    ///  Gives <paramref name="window"/> its parent's size, without waiting for the program it belongs to.
    /// </summary>
    public static void Fit(nint window, nint parent)
    {
        if (Native.GetClientRect(parent, out Rectangle size) && size is { Right: > 0, Bottom: > 0 })
        {
            Native.SetWindowPos(window, 0, 0, 0, size.Right, size.Bottom, NoZOrder | NoActivate | Asynchronous);
        }
    }

    /// <summary>
    ///  Upstream's <c>FocusWindowWithAttachedInput</c>: another program's window takes the focus only while the input of the
    ///  two threads is joined.
    /// </summary>
    public static void Focus(nint window)
    {
        uint target = window == 0 ? 0 : Native.GetWindowThreadProcessId(window, out _);
        uint current = Native.GetCurrentThreadId();
        if (target == 0)
        {
            return;
        }

        if (target == current)
        {
            Native.SetFocus(window);
        }
        else if (Native.AttachThreadInput(current, target, true))
        {
            Native.SetFocus(window);
            Native.AttachThreadInput(current, target, false);
        }
    }

    /// <summary>
    ///  Upstream's <c>SendConsoleInput</c>: types <paramref name="text"/> into the window.
    /// </summary>
    public static void Type(nint window, string text)
    {
        Focus(window);
        foreach (char c in text)
        {
            if (c == '\n')
            {
                Native.PostMessage(window, KeyDown, ReturnKey, 0);
                Native.PostMessage(window, Character, '\r', 0);
                Native.PostMessage(window, KeyUp, ReturnKey, 0);
            }
            else
            {
                Native.PostMessage(window, Character, c, 0);
            }
        }
    }

    /// <summary>
    ///  A Windows job, which holds a program and all it starts. 0 when Windows refuses.
    /// </summary>
    /// <param name="endsWithApp">As upstream's <c>CreateKillOnCloseJob</c>: the programs in the job end when the job is
    ///  closed, at the latest with this program.</param>
    public static nint CreateJob(bool endsWithApp)
    {
        nint job = Native.CreateJobObject(0, null);
        JobLimits limits = new() { Flags = KillOnClose };
        if (endsWithApp && job != 0 && !Native.SetInformationJobObject(job, ExtendedLimits, ref limits, Marshal.SizeOf<JobLimits>()))
        {
            Native.CloseHandle(job);
            return 0;
        }

        return job;
    }

    public static void AddToJob(nint job, nint process)
    {
        if (job != 0)
        {
            Native.AssignProcessToJobObject(job, process);
        }
    }

    public static void CloseJob(nint job) => Native.CloseHandle(job);

    /// <summary>
    ///  Ends all programs in the job.
    /// </summary>
    public static void EndJob(nint job) => Native.TerminateJobObject(job, 1);

    /// <summary>
    ///  Ends the programs called <paramref name="name"/> in the job.
    /// </summary>
    public static void EndJobProcesses(nint job, string name)
    {
        JobProcesses list = new() { Ids = new nuint[MaximumJobProcesses] };
        if (!Native.QueryInformationJobObject(job, ProcessIdList, ref list, Marshal.SizeOf<JobProcesses>(), 0))
        {
            return;
        }

        foreach (nuint id in list.Ids.Take((int)list.Count))
        {
            try
            {
                using Process process = Process.GetProcessById((int)id);
                if (string.Equals(process.ProcessName, name, StringComparison.OrdinalIgnoreCase))
                {
                    process.Kill();
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
            {
                // It has just exited.
                Trace.WriteLine(ex);
            }
        }
    }

    /// <summary>
    ///  Windows' <c>JOBOBJECT_BASIC_PROCESS_ID_LIST</c>.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct JobProcesses
    {
        public uint AssignedCount;
        public uint Count;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = MaximumJobProcesses)]
        public nuint[] Ids;
    }

    /// <summary>
    ///  Windows' <c>JOBOBJECT_EXTENDED_LIMIT_INFORMATION</c>; only <see cref="Flags"/> is set.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct JobLimits
    {
        public long ProcessUserTime;
        public long JobUserTime;
        public uint Flags;
        public nuint MinimumWorkingSet;
        public nuint MaximumWorkingSet;
        public uint ActiveProcesses;
        public nuint Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
        public ulong ReadOperations;
        public ulong WriteOperations;
        public ulong OtherOperations;
        public ulong ReadBytes;
        public ulong WrittenBytes;
        public ulong OtherBytes;
        public nuint ProcessMemory;
        public nuint JobMemory;
        public nuint PeakProcessMemory;
        public nuint PeakJobMemory;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rectangle
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private static class Native
    {
        public delegate bool WindowCallback(nint window, nint parameter);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern nint SetParent(nint window, nint parent);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(nint window, int command);

        [DllImport("user32.dll")]
        public static extern nint GetWindow(nint window, int command);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(WindowCallback callback, nint parameter);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(nint window, out uint processId);

        [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(nint window, [Out] char[] name, int length);

        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
        public static extern nint SendMessageTimeout(nint window, uint message, nint first, nint second, uint flags, uint timeout, out nint result);

        [DllImport("user32.dll", EntryPoint = "PostMessageW")]
        public static extern bool PostMessage(nint window, uint message, nint first, nint second);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        public static extern int GetWindowLong(nint window, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        public static extern int SetWindowLong(nint window, int index, int value);

        [DllImport("user32.dll")]
        public static extern bool GetClientRect(nint window, out Rectangle rectangle);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        public static extern nint SetFocus(nint window);

        [DllImport("user32.dll")]
        public static extern bool AttachThreadInput(uint from, uint to, bool attach);

        [DllImport("user32.dll")]
        public static extern nint GetSystemMenu(nint window, bool revert);

        [DllImport("user32.dll")]
        public static extern int EnableMenuItem(nint menu, uint item, uint flags);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll", EntryPoint = "CreateJobObjectW", CharSet = CharSet.Unicode)]
        public static extern nint CreateJobObject(nint security, string? name);

        [DllImport("kernel32.dll")]
        public static extern bool SetInformationJobObject(nint job, int kind, ref JobLimits limits, int length);

        [DllImport("kernel32.dll")]
        public static extern bool QueryInformationJobObject(nint job, int kind, ref JobProcesses list, int length, nint returned);

        [DllImport("kernel32.dll")]
        public static extern bool TerminateJobObject(nint job, uint exitCode);

        [DllImport("kernel32.dll")]
        public static extern bool AssignProcessToJobObject(nint job, nint process);

        [DllImport("kernel32.dll")]
        public static extern bool CloseHandle(nint handle);
    }
}
