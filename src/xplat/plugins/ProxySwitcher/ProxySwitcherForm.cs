using Avalonia.Controls;
using GitExtensions.Extensibility;
using GitExtensions.Extensibility.Git;
using GitExtensions.Extensibility.Settings;
using GitExtensions.Xplat.Ui;

namespace GitExtensions.Plugins.ProxySwitcher;

/// <summary>
///  Stands in for upstream's WinForms <c>ProxySwitcherForm</c>, which the unchanged plugin class creates and shows.
/// </summary>
public sealed class ProxySwitcherForm(ProxySwitcherPlugin plugin, SettingsSource settings, GitUIEventArgs gitUiCommands)
    : PluginDialog
{
    private const string Category = nameof(ProxySwitcherForm);
    private const string PleaseSetProxy = "There is no proxy configured. Please set the proxy host in the plugin settings.";

    // Upstream's ProxySwitcherForm_Load: without a proxy host in the settings there is nothing to switch to. Asked before the
    // window is shown, so the message is all that opens, as with upstream's form, which closes while it loads.
    public override DialogResult ShowDialog(IWin32Window? owner)
    {
        if (!string.IsNullOrEmpty(plugin.HttpProxy.ValueOrDefault(settings)))
        {
            return base.ShowDialog(owner);
        }

        MessageBoxes.ShowError(owner, UpstreamTranslation.Text(Category, "_pleaseSetProxy", PleaseSetProxy),
            UpstreamTranslation.Text(Category, "_pluginDescription", "Proxy Switcher"));
        return DialogResult.Cancel;
    }

    protected override Window CreateWindow() => new ProxySwitcherWindow(plugin, settings, gitUiCommands.GitModule);
}
