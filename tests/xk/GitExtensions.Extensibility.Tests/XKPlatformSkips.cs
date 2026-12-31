using CommonTestUtils;

[assembly: GitExtensions.ExtensibilityTests.XKSkipOnNonWindows]

namespace GitExtensions.ExtensibilityTests;

/// <summary>
///  Upstream tests of this assembly that are ignored off Windows (see <see cref="XKSkipOnNonWindowsAttributeBase"/>).
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class XKSkipOnNonWindowsAttribute : XKSkipOnNonWindowsAttributeBase
{
    // FontParser builds System.Drawing.Font objects; the cross-platform UI parses the same text with Core's FontSetting.
    protected override IReadOnlyList<(string Test, string Reason)> Skips { get; } =
    [
        ("GitUIPluginInterfacesTests.FontParserTests", WindowsGdi),
    ];
}
