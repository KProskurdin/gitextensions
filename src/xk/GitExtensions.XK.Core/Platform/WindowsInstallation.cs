using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using GitCommands;
using Microsoft.Win32;

namespace GitExtensions.XK.Core.Platform;

/// <summary>
///  What upstream's Windows installer registers and its settings check: the app's install folder, and the Explorer shell
///  extension (upstream's <c>ShellExtensionManager</c>). The extension is that of an installed Git Extensions, which starts
///  <c>GitExtensions.exe</c>: this app has none of its own.
/// </summary>
public interface IWindowsInstallation
{
    /// <summary>
    ///  Upstream's <c>AppSettings.GetInstallDir</c>: the stored install folder, or the app's own when none is stored.
    /// </summary>
    string? InstallDir { get; }

    /// <summary>
    ///  The app's own folder (upstream's <c>AppSettings.GetGitExtensionsDirectory</c>).
    /// </summary>
    string? AppDirectory { get; }

    /// <summary>
    ///  Upstream's <c>CheckSettingsLogic.SolveGitExtensionsDir</c>: stores the app's own folder as the install folder; false
    ///  when that folder does not exist.
    /// </summary>
    bool SolveInstallDir();

    /// <summary>
    ///  Upstream's <c>ShellExtensionManager.FilesExist</c>: the shell extension's files are in the folder of an installed Git
    ///  Extensions (the 64-bit one too on a 64-bit Windows).
    /// </summary>
    bool ShellExtensionFilesExist();

    /// <summary>
    ///  Upstream's <c>ShellExtensionManager.IsRegistered</c>: Windows approves the extension and has its three context menu
    ///  handlers.
    /// </summary>
    bool IsShellExtensionRegistered();

    /// <summary>
    ///  Upstream's <c>ShellExtensionManager.Register</c>: <c>regsvr32</c> as administrator for each of the extension's files.
    /// </summary>
    void RegisterShellExtension();

    /// <summary>
    ///  Upstream's <c>ShellExtensionManager.Unregister</c>.
    /// </summary>
    void UnregisterShellExtension();
}

/// <summary>
///  The shell extension's files, and which of them registering uses.
/// </summary>
public static class ShellExtensionFiles
{
    /// <summary>
    ///  Upstream's <c>ShellExtensionManager.GitExtensionsShellEx32Name</c>, which the Checklist names.
    /// </summary>
    public const string ShellEx32Name = "GitExtensionsShellEx32.dll";

    public const string ShellEx64Name = "GitExtensionsShellEx64.dll";

    /// <summary>
    ///  Upstream's <c>FindFileInBinFolders</c>: the file in <paramref name="gitExtensionsDir"/>, the folder of an installed
    ///  Git Extensions; null when it is not there or Git Extensions is not installed.
    /// </summary>
    public static string? Find(string fileName, string? gitExtensionsDir, Func<string, bool> fileExists)
    {
        if (string.IsNullOrEmpty(gitExtensionsDir))
        {
            return null;
        }

        string file = Path.Join(gitExtensionsDir, fileName);
        return fileExists(file) ? file : null;
    }

    /// <summary>
    ///  Upstream's <c>FilesExist</c>: the 32-bit file, and on a 64-bit Windows the 64-bit one too.
    /// </summary>
    public static bool Exist(string? gitExtensionsDir, bool is64BitWindows, Func<string, bool> fileExists)
        => Find(ShellEx32Name, gitExtensionsDir, fileExists) is not null &&
           (!is64BitWindows || Find(ShellEx64Name, gitExtensionsDir, fileExists) is not null);

    /// <summary>
    ///  The files to register or unregister, 64-bit first as upstream.
    /// </summary>
    /// <remarks>
    ///  Upstream stores its own folder as the install folder first. This app leaves the install folder of Git Extensions as
    ///  it is, so the extension keeps starting the <c>GitExtensions.exe</c> next to it.
    /// </remarks>
    /// <exception cref="FileNotFoundException">A file is not in the folder.</exception>
    public static IReadOnlyList<string> All(string? gitExtensionsDir, bool is64BitWindows, Func<string, bool> fileExists)
    {
        string[] names = is64BitWindows ? [ShellEx64Name, ShellEx32Name] : [ShellEx32Name];
        return [.. names.Select(name => Find(name, gitExtensionsDir, fileExists) ?? throw new FileNotFoundException(null, name))];
    }
}

/// <summary>
///  The install folder and shell extension of this Windows (registry, files and <c>regsvr32</c>).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsInstallation : IWindowsInstallation
{
    // Upstream's IsRegistered keys: the extension's class id and its context menu handlers.
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Approved";
    private const string ShellExClassId = "{3C16B20A-BA16-4156-916F-0A375ECFFE24}";
    private const string HandlerName = "GitExtensions2";

    // Where Git Extensions stores its install folder, from which its extension starts it.
    private const string GitExtensionsKey = @"Software\GitExtensions";
    private const string InstallDirValue = "InstallDir";

    // The Win32 error of a declined elevation prompt.
    private const int ErrorCancelled = 1223;

    private static readonly string[] _handlerKeys =
    [
        $@"*\shellex\ContextMenuHandlers\{HandlerName}",
        $@"Directory\shellex\ContextMenuHandlers\{HandlerName}",
        $@"Directory\Background\shellex\ContextMenuHandlers\{HandlerName}",
    ];

    public string? InstallDir => AppSettings.GetInstallDir();

    public string? AppDirectory => AppSettings.GetGitExtensionsDirectory();

    private static string? GitExtensionsDir
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(GitExtensionsKey, writable: false);
            return key?.GetValue(InstallDirValue) as string;
        }
    }

    public bool SolveInstallDir()
    {
        if (AppDirectory is { } folder && Directory.Exists(folder))
        {
            AppSettings.SetInstallDir(folder);
            return true;
        }

        return false;
    }

    public bool ShellExtensionFilesExist()
        => ShellExtensionFiles.Exist(GitExtensionsDir, Environment.Is64BitOperatingSystem, File.Exists);

    public bool IsShellExtensionRegistered()
        => HasValue(Registry.LocalMachine, ApprovedKey, ShellExClassId) &&
           _handlerKeys.All(key => HasValue(Registry.ClassesRoot, key, valueName: null));

    public void RegisterShellExtension()
    {
        foreach (string file in ShellExtensionFiles.All(GitExtensionsDir, Environment.Is64BitOperatingSystem, File.Exists))
        {
            RunRegSvr($"/s \"{file}\"");
        }
    }

    public void UnregisterShellExtension()
    {
        foreach (string file in ShellExtensionFiles.All(GitExtensionsDir, Environment.Is64BitOperatingSystem, File.Exists))
        {
            RunRegSvr($"/s /u \"{file}\"");
        }
    }

    // Upstream's CommonLogic.GetRegistryValue: a non-empty value.
    private static bool HasValue(RegistryKey root, string path, string? valueName)
    {
        using RegistryKey? key = root.OpenSubKey(path, writable: false);
        return key?.GetValue(valueName) is { } value && !string.IsNullOrEmpty(value.ToString());
    }

    private static void RunRegSvr(string arguments)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = "regsvr32",
            Arguments = arguments,
            Verb = "RunAs",
            UseShellExecute = true,
        };

        try
        {
            using Process? process = Process.Start(startInfo);
            process?.WaitForExit();
            if (process?.ExitCode is not 0)
            {
                throw new InvalidOperationException(
                    $"{startInfo.FileName} {startInfo.Arguments} exited with code {process?.ExitCode}.");
            }
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            throw new OperationCanceledException(ex.Message, ex);
        }
    }
}

/// <summary>
///  An installation kept in memory, for the systems other than Windows (nothing installed) and for tests.
/// </summary>
public sealed class InMemoryWindowsInstallation : IWindowsInstallation
{
    public string? InstallDir { get; set; }

    public string? AppDirectory { get; set; }

    /// <summary>
    ///  Whether the app's folder exists, which <see cref="SolveInstallDir"/> needs.
    /// </summary>
    public bool AppDirectoryExists { get; set; } = true;

    public bool FilesExist { get; set; }

    public bool IsRegistered { get; set; }

    /// <summary>
    ///  The error registering or unregistering throws, when set.
    /// </summary>
    public Exception? RegisterError { get; set; }

    /// <summary>
    ///  How many times the extension was registered and unregistered.
    /// </summary>
    public int Registrations { get; private set; }

    public int Unregistrations { get; private set; }

    public bool SolveInstallDir()
    {
        if (AppDirectory is null || !AppDirectoryExists)
        {
            return false;
        }

        InstallDir = AppDirectory;
        return true;
    }

    public bool ShellExtensionFilesExist() => FilesExist;

    public bool IsShellExtensionRegistered() => IsRegistered;

    public void RegisterShellExtension()
    {
        Registrations++;
        if (RegisterError is { } error)
        {
            throw error;
        }

        IsRegistered = true;
    }

    public void UnregisterShellExtension()
    {
        Unregistrations++;
        if (RegisterError is { } error)
        {
            throw error;
        }

        IsRegistered = false;
    }
}
