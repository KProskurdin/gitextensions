#pragma warning disable SA1402, SA1649 // Many small stand-in types in one file on purpose.

namespace System.Windows.Forms;

public interface IWin32Window
{
    IntPtr Handle { get; }
}

public enum DialogResult
{
    None = 0,
    OK = 1,
    Cancel = 2,
    Abort = 3,
    Retry = 4,
    Ignore = 5,
    Yes = 6,
    No = 7,
    TryAgain = 10,
    Continue = 11,
}

public enum MessageBoxButtons
{
    OK = 0,
    OKCancel = 1,
    AbortRetryIgnore = 2,
    YesNoCancel = 3,
    YesNo = 4,
    RetryCancel = 5,
    CancelTryContinue = 6,
}

public enum MessageBoxIcon
{
    None = 0,
    Error = 16,
    Hand = 16,
    Stop = 16,
    Question = 32,
    Warning = 48,
    Exclamation = 48,
    Information = 64,
    Asterisk = 64,
}

/// <summary>
///  Lets the host application show its own folder picker for <see cref="FolderBrowserDialog"/> users in the shared layers.
/// </summary>
public class FolderBrowserDialog : System.ComponentModel.Component
{
    public static Func<IWin32Window?, string?, string?>? Handler { get; set; }

    public string SelectedPath { get; set; } = string.Empty;

    public DialogResult ShowDialog(IWin32Window? owner)
    {
        string? picked = Handler?.Invoke(owner, SelectedPath);
        if (picked is null)
        {
            return DialogResult.Cancel;
        }

        SelectedPath = picked;
        return DialogResult.OK;
    }
}

public static class TextRenderer
{
    private const float AverageGlyphWidthInEm = 0.55f;

    /// <summary>
    ///  Lets the host application measure text with its own font stack; the default is a rough estimate.
    /// </summary>
    public static Func<string, Font, Size>? Measurer { get; set; }

    public static Size MeasureText(string? text, Font? font)
    {
        if (text is null || font is null)
        {
            return Size.Empty;
        }

        return Measurer?.Invoke(text, font)
               ?? new Size((int)(text.Length * font.Size * AverageGlyphWidthInEm),
                   (int)Math.Ceiling(font.Height * 1.0));
    }
}

public enum MessageBoxDefaultButton
{
    Button1 = 0,
    Button2 = 256,
    Button3 = 512,
}

public class Control : System.ComponentModel.Component, IWin32Window
{
    public IntPtr Handle => IntPtr.Zero;

    public string Text { get; set; } = string.Empty;

    public int Height { get; set; }

    public Color ForeColor { get; set; }

    public Color BackColor { get; set; }

    public object? Tag { get; set; }

    public bool IsDisposed { get; private set; }

    public event EventHandler? Click;

    /// <summary>
    ///  Lets the host application click a control it shows for upstream code (e.g. a plugin setting's link label); WinForms
    ///  raises <see cref="Click"/> itself.
    /// </summary>
    public void RaiseClick() => OnClick(EventArgs.Empty);

    protected virtual void OnClick(EventArgs e) => Click?.Invoke(this, e);

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }
}

/// <summary>
///  Formats a key combination like WinForms does ("Ctrl+Shift+A"); the host can localize later.
/// </summary>
public class KeysConverter : System.ComponentModel.TypeConverter
{
    public override object? ConvertTo(System.ComponentModel.ITypeDescriptorContext? context,
        System.Globalization.CultureInfo? culture, object? value, Type destinationType)
    {
        if (destinationType != typeof(string) || value is not Keys keys)
        {
            return base.ConvertTo(context, culture, value, destinationType);
        }

        List<string> parts = [];
        if (keys.HasFlag(Keys.Control))
        {
            parts.Add("Ctrl");
        }

        if (keys.HasFlag(Keys.Shift))
        {
            parts.Add("Shift");
        }

        if (keys.HasFlag(Keys.Alt))
        {
            parts.Add("Alt");
        }

        // The short names WinForms shows for some keys.
        parts.Add((keys & Keys.KeyCode) switch
        {
            Keys.Delete => "Del",
            Keys.Insert => "Ins",
            Keys.PageUp => "PgUp",
            Keys.PageDown => "PgDn",
            Keys.Enter => "Enter",
            Keys key => key.ToString(),
        });
        return string.Join('+', parts);
    }
}

public class ButtonBase : Control
{
    public Image? Image { get; set; }
}

public class ToolStripItem : System.ComponentModel.Component
{
    public ToolStripItem()
    {
    }

    public ToolStripItem(string? text, Image? image)
    {
        Text = text ?? string.Empty;
        Image = image;
    }

    public string Text { get; set; } = string.Empty;

    public Image? Image { get; set; }

    public object? Tag { get; set; }

    public event EventHandler? Click;

    public void PerformClick() => Click?.Invoke(this, EventArgs.Empty);

    public bool IsDisposed { get; private set; }

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }
}

public class ToolStripMenuItem : ToolStripItem
{
    public ToolStripMenuItem()
    {
    }

    public ToolStripMenuItem(string? text, Image? image = null)
        : base(text, image)
    {
    }

    public ToolStripItemCollection DropDownItems { get; } = new();
}

/// <summary>
///  WinForms' menu item list, for the context menus upstream plugins fill in (the host shows them as its own menus).
/// </summary>
public class ToolStripItemCollection : System.Collections.ObjectModel.Collection<ToolStripItem>
{
    public ToolStripItem Add(string? text)
    {
        ToolStripMenuItem item = new(text);
        Add(item);
        return item;
    }
}

public enum SystemColorMode
{
    System = 0,
    Classic = 1,
    Dark = 2,
}

public readonly struct Padding(int left, int top, int right, int bottom)
{
    public int Left { get; } = left;

    public int Top { get; } = top;

    public int Right { get; } = right;

    public int Bottom { get; } = bottom;
}

public enum BorderStyle
{
    None = 0,
    FixedSingle = 1,
    Fixed3D = 2,
}

public class UserControl : Control
{
}

public class Form : Control
{
    public static Form? ActiveForm => null;
}

public class TextBox : Control
{
    public bool ReadOnly { get; set; }

    public BorderStyle BorderStyle { get; set; }

    public bool Multiline { get; set; }
}

public class ListBox : Control
{
}

public class ToolTip
{
    private readonly Dictionary<Control, string?> _tips = [];

    public string ToolTipTitle { get; set; } = string.Empty;

    public string? GetToolTip(Control control) => _tips.GetValueOrDefault(control);

    public void SetToolTip(Control control, string? caption) => _tips[control] = caption;
}

public enum CheckState
{
    Unchecked = 0,
    Checked = 1,
    Indeterminate = 2,
}

public class CheckBox : Control
{
    public bool Checked { get; set; }

    public CheckState CheckState { get; set; }
}

/// <summary>
///  Lets the host application decide how message boxes raised by the shared layers are shown.
/// </summary>
#pragma warning disable RS0030 // This is the stand-in for the banned WinForms type, which upstream's MessageBoxes calls.
public static class MessageBox
{
    public static
        Func<IWin32Window?, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, DialogResult>?
        Handler { get; set; }

    public static DialogResult Show(IWin32Window? owner, string text, string caption, MessageBoxButtons buttons,
        MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
        => Handler?.Invoke(owner, text, caption, buttons, icon, defaultButton) ?? DialogResult.None;
}
#pragma warning restore RS0030

/// <summary>
///  Lets the host application put text on its platform's clipboard.
/// </summary>
public static class Clipboard
{
    public static Action<object>? Handler { get; set; }

    public static void SetDataObject(object data, bool copy, int retryTimes, int retryDelay)
        => Handler?.Invoke(data);
}

public static class Application
{
    /// <summary>
    ///  Names the environment variable that holds a folder to use instead of the user's application data folder. Setting it
    ///  in the process's environment is enough: on macOS HOME does not move that folder, because the OS looks it up by user.
    /// </summary>
    public const string UserDataFolderVariable = "GITEXTENSIONS_XPLAT_USER_DATA";

    public static string ExecutablePath => Environment.ProcessPath ?? string.Empty;

    /// <summary>
    ///  Upstream's <c>AssemblyCompany</c> (CommonAssemblyInfo.cs), which WinForms puts in <see cref="UserAppDataPath"/>.
    /// </summary>
    public static string CompanyName => "Git Extensions";

    public static string ProductName => "Git Extensions";

    /// <summary>
    ///  As WinForms: the entry assembly's informational version (upstream's <c>AssemblyInformationalVersion</c>,
    ///  "33.33.33" in a developer build), else its version.
    /// </summary>
    public static string ProductVersion =>
        System.Reflection.Assembly.GetEntryAssembly() is { } entry
            ? System.Reflection.CustomAttributeExtensions
                  .GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(entry)?.InformationalVersion
              ?? entry.GetName().Version?.ToString() ?? "0.0.0.0"
            : "0.0.0.0";

    public static bool IsDarkModeEnabled => SystemColorMode == SystemColorMode.Dark;

    public static SystemColorMode SystemColorMode { get; set; } = SystemColorMode.System;

    /// <summary>
    ///  Like WinForms, creates the directory: upstream relies on it existing (e.g. before writing GitExtensions.settings).
    ///  The folder is <see cref="DefaultUserAppDataPath"/> in the user's application data folder.
    ///  <see cref="UserDataFolderVariable"/> replaces the folder, so a test run or a trial run leaves the user's settings alone.
    /// </summary>
    public static string UserAppDataPath
    {
        get
        {
            string path = Environment.GetEnvironmentVariable(UserDataFolderVariable) is { Length: > 0 } folder
                ? folder
                : DefaultUserAppDataPath(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    OperatingSystem.IsWindows());
            Directory.CreateDirectory(path);
            return path;
        }
    }

    /// <summary>
    ///  The folder <see cref="UserAppDataPath"/> names in <paramref name="applicationData"/>. On Windows it is WinForms' own,
    ///  company, product and version, so upstream's <c>AppSettings</c> turns it into the WinForms app's
    ///  <c>%APPDATA%\GitExtensions\GitExtensions</c> and both apps share one settings file. Elsewhere it is
    ///  <c>GitExtensions</c> in ~/.config on Linux and ~/Library/Application Support on macOS, as it has been since the
    ///  fork's first run there (no upstream app reads those).
    /// </summary>
    public static string DefaultUserAppDataPath(string applicationData, bool windows)
        => windows
            ? Path.Combine(applicationData, CompanyName, ProductName, ProductVersion)
            : Path.Combine(applicationData, "GitExtensions");

    /// <summary>
    ///  Raised instead of WinForms' thread exception dialog; the host application subscribes.
    /// </summary>
    public static event System.Threading.ThreadExceptionEventHandler? ThreadException;

    public static void OnThreadException(Exception t) =>
        ThreadException?.Invoke(System.Threading.Thread.CurrentThread, new System.Threading.ThreadExceptionEventArgs(t));

    /// <summary>
    ///  There is no message pump to run; kept so WinForms-era test helpers still compile.
    /// </summary>
    public static void DoEvents()
    {
    }
}

public class ComboBox : Control
{
}

public class Label : Control
{
}

public class LinkLabel : Label
{
}

public class TableLayoutPanel : Control
{
}

public class ContextMenuStrip : Control
{
    public ToolStripItemCollection Items { get; } = new();
}

public class DataGridViewColumn
{
    public bool Visible { get; set; }
}

public enum TaskDialogIcon
{
    None = 0,
    Information = 1,
    Warning = 2,
    Error = 3,
    Shield = 4,
}

public class TaskDialogButton(string? text = null)
{
    public string? Text { get; set; } = text;

    /// <summary>
    ///  As WinForms: false keeps the dialog open when the button is pressed; <see cref="Click"/> is raised either way.
    /// </summary>
    public bool AllowCloseDialog { get; set; } = true;

    public bool Enabled { get; set; } = true;

    /// <summary>
    ///  Raised when the button is pressed, before the dialog closes.
    /// </summary>
    public event EventHandler? Click;

    /// <summary>
    ///  Raises <see cref="Click"/>, as pressing the button does.
    /// </summary>
    public void PerformClick() => Click?.Invoke(this, EventArgs.Empty);

    /// <summary>
    ///  WinForms' standard Cancel button, which a dialog that allows cancelling returns when it is closed.
    /// </summary>
    public static TaskDialogButton Cancel { get; } = new("Cancel");

    /// <summary>
    ///  WinForms' standard Yes button.
    /// </summary>
    public static TaskDialogButton Yes { get; } = new("&Yes");

    /// <summary>
    ///  WinForms' standard No button.
    /// </summary>
    public static TaskDialogButton No { get; } = new("&No");

    /// <summary>
    ///  WinForms' standard Close button, which also closes the dialog as Cancel does.
    /// </summary>
    public static TaskDialogButton Close { get; } = new("&Close");

    /// <summary>
    ///  WinForms' standard Help button.
    /// </summary>
    public static TaskDialogButton Help { get; } = new("&Help");
}

/// <summary>
///  A task dialog button shown as a command link: a row of its own above the dialog's other buttons, with the smaller
///  <see cref="DescriptionText"/> under its text, as WinForms shows it.
/// </summary>
public class TaskDialogCommandLinkButton : TaskDialogButton
{
    public TaskDialogCommandLinkButton(string? text = null, string? descriptionText = null, bool enabled = true)
        : base(text)
    {
        DescriptionText = descriptionText;
        Enabled = enabled;
    }

    public string? DescriptionText { get; set; }
}

/// <summary>
///  The check box at the bottom of a task dialog, e.g. "Don't show me this message again"; <see cref="Checked"/> holds the
///  choice once the dialog closes.
/// </summary>
public class TaskDialogVerificationCheckBox
{
    public string? Text { get; set; }

    public bool Checked { get; set; }
}

public class TaskDialogPage
{
    public string? Caption { get; set; }

    public string? Heading { get; set; }

    public string? Text { get; set; }

    public TaskDialogIcon? Icon { get; set; }

    public bool AllowCancel { get; set; }

    public bool SizeToContent { get; set; }

    public List<TaskDialogButton> Buttons { get; } = [];

    public TaskDialogButton? DefaultButton { get; set; }

    public TaskDialogVerificationCheckBox? Verification { get; set; }
}

/// <summary>
///  Lets the host application show task dialogs raised by upstream code (e.g. a build server plugin); without a host, the
///  dialog is cancelled.
/// </summary>
public static class TaskDialog
{
    public static Func<TaskDialogPage, Task<TaskDialogButton>>? Handler { get; set; }

    public static Task<TaskDialogButton> ShowDialogAsync(TaskDialogPage page)
        => Handler?.Invoke(page) ?? Task.FromResult(TaskDialogButton.Cancel);
}