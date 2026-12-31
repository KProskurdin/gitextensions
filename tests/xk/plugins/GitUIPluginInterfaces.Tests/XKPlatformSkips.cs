using CommonTestUtils;

[assembly: GitUIPluginInterfacesTests.XKSkipOnNonWindows]

namespace GitUIPluginInterfacesTests;

/// <summary>
///  Upstream tests of this assembly that are ignored off Windows (see <see cref="XKSkipOnNonWindowsAttributeBase"/>).
///  Linux expectations are in <c>XKLinuxPluginsPathScannerTests</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class XKSkipOnNonWindowsAttribute : XKSkipOnNonWindowsAttributeBase
{
    protected override IReadOnlyList<(string Test, string Reason)> Skips { get; } =
    [
        // The case passes @".\PathScanningData".
        ("GitUIPluginInterfaces.Tests.PluginsPathScannerTests.PathScanning", WindowsPathInput),
    ];
}
