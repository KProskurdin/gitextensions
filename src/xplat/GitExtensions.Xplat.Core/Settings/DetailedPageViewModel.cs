using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitCommands.Settings;
using GitExtensions.Extensibility.Settings;
using GitExtensions.Xplat.Core.Plugins;

namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  The view model of upstream's <c>DetailedSettingsPage</c>, a <c>DistributedSettingsPage</c>: the push and merge window
///  settings and the AI prompt for diffs (<see cref="DetailedSettings"/>) at the level the page's header shows. An undecided box or an empty count stores
///  nothing, so a lower level decides; the effective settings are shown read-only, so nothing is stored from them.
/// </summary>
/// <param name="settingsAt">The repository's settings at a level, which the window keeps for OK.</param>
public sealed partial class DetailedPageViewModel(Func<SettingLevel, SettingsSource> settingsAt) : ObservableObject
{
    private SettingLevel _level = SettingLevel.Effective;

    [ObservableProperty]
    public partial bool? RemotesFromServer { get; set; }

    [ObservableProperty]
    public partial bool? AddMergeLogMessages { get; set; }

    [ObservableProperty]
    public partial string? MergeLogMessagesCount { get; set; }

    /// <summary>
    ///  Upstream's "Prompt prefix:" (b862ae895), as upstream's <c>StringSettingControlBinding</c> shows it.
    /// </summary>
    [ObservableProperty]
    public partial string? AiDiffPromptPrefix { get; set; }

    /// <summary>
    ///  Upstream's "Prompt suffix:".
    /// </summary>
    [ObservableProperty]
    public partial string? AiDiffPromptSuffix { get; set; }

    /// <summary>
    ///  Upstream's SettingsToPage for the push and merge window groups, at <paramref name="level"/>.
    /// </summary>
    public void Show(SettingLevel level)
    {
        _level = level;
        SettingsSource settings = settingsAt(level);
        RemotesFromServer = Checked(DetailedSettings.GetRemoteBranchesDirectlyFromRemote, settings, level);
        AddMergeLogMessages = Checked(DetailedSettings.AddMergeLogMessages, settings, level);

        // Upstream's NumberSettingTextBoxBinding.LoadSetting, as the boxes: the default shows at the effective level.
        object? storedCount = level == SettingLevel.Effective
            ? DetailedSettings.MergeLogMessagesCount.ValueOrDefault(settings)
            : DetailedSettings.MergeLogMessagesCount[settings];
        MergeLogMessagesCount = storedCount is int count ? count.ToString(CultureInfo.InvariantCulture) : "";
        AiDiffPromptPrefix = Text(DetailedSettings.AiDiffPromptPrefix, settings, level);
        AiDiffPromptSuffix = Text(DetailedSettings.AiDiffPromptSuffix, settings, level);
    }

    // Upstream's btnAiDiffPromptDefault_Click: "Overwrite with default prompt".
    [RelayCommand]
    private void ResetAiDiffPrompt()
    {
        AiDiffPromptPrefix = DetailedSettings.AiDiffPromptPrefix.DefaultValue;
        AiDiffPromptSuffix = DetailedSettings.AiDiffPromptSuffix.DefaultValue;
    }

    // Upstream's BoolSettingControlBinding.LoadSetting: the value in effect, or the level's own, undecided when unset.
    private static bool? Checked(BoolSetting setting, SettingsSource settings, SettingLevel level)
        => level == SettingLevel.Effective ? setting.ValueOrDefault(settings) : setting[settings];

    // Upstream's StringSettingControlBinding.LoadSetting: the value in effect, or the level's own; an empty value shown as
    // "<empty string>".
    private static string? Text(StringSetting setting, SettingsSource settings, SettingLevel level)
    {
        string? value = level == SettingLevel.Effective ? setting.ValueOrDefault(settings) : setting[settings];
        return value is { Length: 0 } ? PluginSettingRow.EmptyStringValue : value;
    }

    // Upstream's StringSettingControlBinding.SaveSetting at a level that is not the effective one: trimmed, an empty box
    // removes the value, "<empty string>" stores an empty one.
    private static string? Stored(string? text)
        => text?.Trim() switch
        {
            null or "" => null,
            PluginSettingRow.EmptyStringValue => "",
            { } value => value,
        };

    /// <summary>
    ///  As upstream's DistributedSettingsPage.SetCurrentSettings: the values go to the level they were edited at.
    /// </summary>
    public void ChangeLevel(SettingLevel level)
    {
        Save();
        Show(level);
    }

    /// <summary>
    ///  Upstream's PageToSettings, at the level shown.
    /// </summary>
    public void Save()
    {
        if (_level == SettingLevel.Effective)
        {
            return;
        }

        SettingsSource settings = settingsAt(_level);
        DetailedSettings.GetRemoteBranchesDirectlyFromRemote[settings] = RemotesFromServer;
        DetailedSettings.AddMergeLogMessages[settings] = AddMergeLogMessages;
        DetailedSettings.MergeLogMessagesCount[settings] =
            int.TryParse(MergeLogMessagesCount, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)
                ? count
                : null;
        DetailedSettings.AiDiffPromptPrefix[settings] = Stored(AiDiffPromptPrefix);
        DetailedSettings.AiDiffPromptSuffix[settings] = Stored(AiDiffPromptSuffix);
    }
}
