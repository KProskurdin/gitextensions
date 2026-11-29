using GitExtensions.Extensibility.Settings;

namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  Upstream's <c>SettingsPageHeader._lastSelectedLayerByPageType</c> (1cdac5aba): the settings level last chosen on each
///  settings page, which the page shows again the next time the settings open while the app runs. Nothing is stored.
/// </summary>
public sealed class SettingsLevelMemory
{
    private readonly Dictionary<string, SettingLevel> _lastLevelByPage = new(StringComparer.Ordinal);

    /// <summary>
    ///  Notes <paramref name="level"/> as the one chosen on <paramref name="page"/>.
    /// </summary>
    public void Remember(string page, SettingLevel level) => _lastLevelByPage[page] = level;

    /// <summary>
    ///  The level last chosen on <paramref name="page"/> when the page offers it now (upstream checks only a visible
    ///  choice: without a repository a page offers the global level alone); otherwise null.
    /// </summary>
    public SettingLevel? Recall(string page, IReadOnlyList<SettingLevel> offered)
        => _lastLevelByPage.TryGetValue(page, out SettingLevel level) && offered.Contains(level) ? level : null;
}
