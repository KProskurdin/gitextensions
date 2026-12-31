using System.Globalization;
using System.Runtime.Versioning;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GitCommands;

/// <summary>
///  Stands in for the <c>HKCU\Software\GitExtensions</c> registry key that upstream's <see cref="AppSettings"/> uses for a few
///  machine-level values (git command, ssh path, install dir, ...). On Windows it wraps the app's own key,
///  <c>HKCU\Software\GitExtensionsXK</c>; elsewhere it keeps the values in <see cref="EmulatedRegistryStore"/>, in the same
///  per-user directory as the settings file.
/// </summary>
/// <remarks>
///  The key is not upstream's because the app stores its folder as <c>InstallDir</c>, and the Explorer extension of an
///  installed Git Extensions starts <c>GitExtensions.exe</c> from the folder upstream's key names. The values in
///  <see cref="_upstreamExtensionValues"/> are the settings of upstream's extensions, which read only upstream's key.
/// </remarks>
internal sealed class XKRegistryKey
{
    private const string OwnKey = @"Software\GitExtensionsXK";
    private const string UpstreamKey = @"Software\GitExtensions";

    // The Explorer extension reads the first two, the Visual Studio extension the last.
    private static readonly HashSet<string> _upstreamExtensionValues =
        ["CascadeShellMenuItems", "AlwaysShowAllCommands", "ShowCurrentBranchInVS"];

    private static readonly Lazy<EmulatedRegistryStore> _emulatedStore = new(() => new EmulatedRegistryStore(Application.UserAppDataPath));

    private readonly RegistryKey? _key;

    private XKRegistryKey(RegistryKey? key)
    {
        _key = key;
    }

    internal static XKRegistryKey OpenVersionIndependentKey()
    {
        if (OperatingSystem.IsWindows())
        {
            RegistryKey key =
                Registry.CurrentUser.CreateSubKey(OwnKey, RegistryKeyPermissionCheck.ReadWriteSubTree)
                ?? throw new InvalidOperationException($"Cannot open the registry key {OwnKey}.");
            return new XKRegistryKey(key);
        }

        return new XKRegistryKey(key: null);
    }

    public object? GetValue(string name) => GetValue(name, defaultValue: null);

    public object? GetValue(string name, object? defaultValue)
    {
        if (_key is not null && OperatingSystem.IsWindows())
        {
            using RegistryKey? upstreamKey = OpenUpstreamKey(name, writable: false);
            return (upstreamKey ?? _key).GetValue(name, defaultValue);
        }

        return _emulatedStore.Value.TryGet(name, out string? value) ? value : defaultValue;
    }

    public void SetValue(string name, object value)
    {
        if (_key is not null && OperatingSystem.IsWindows())
        {
            using RegistryKey? upstreamKey = OpenUpstreamKey(name, writable: true);
            (upstreamKey ?? _key).SetValue(name, value);
            return;
        }

        _emulatedStore.Value.Set(name, Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
    }

    public XKRegistryKey? OpenSubKey(string name)
    {
        if (_key is not null && OperatingSystem.IsWindows())
        {
            RegistryKey? subKey = _key.OpenSubKey(name);
            return subKey is null ? null : new XKRegistryKey(subKey);
        }

        // There is no legacy registry data to import elsewhere.
        return null;
    }

    public string[] GetValueNames()
    {
        if (_key is not null && OperatingSystem.IsWindows())
        {
            return _key.GetValueNames();
        }

        return _emulatedStore.Value.GetNames();
    }

    // Upstream's key for the values of its extensions. Null for the other values, and when Git Extensions was never
    // installed, as then no extension reads them and the app leaves no key of another program behind.
    [SupportedOSPlatform("windows")]
    private static RegistryKey? OpenUpstreamKey(string name, bool writable)
        => _upstreamExtensionValues.Contains(name) ? Registry.CurrentUser.OpenSubKey(UpstreamKey, writable) : null;
}
