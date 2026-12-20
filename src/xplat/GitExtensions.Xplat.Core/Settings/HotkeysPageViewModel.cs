using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  A row of the Hotkeys page: a command and its keys. A change is kept until the page is saved.
/// </summary>
/// <param name="command">The window's command, or a script's hotkey identifier.</param>
/// <param name="name">Upstream's name of the command, or the script's name.</param>
/// <param name="text">The keys stored.</param>
/// <param name="defaultText">The default keys.</param>
public sealed partial class HotkeyRow(object command, string name, string text, string defaultText) : ObservableObject
{
    public object Command { get; } = command;

    public string Name { get; } = name;

    public string DefaultText { get; } = defaultText;

    [ObservableProperty]
    public partial string Text { get; private set; } = text;

    /// <summary>
    ///  True when the keys were changed since the window opened or the page was reset.
    /// </summary>
    public bool IsChanged { get; private set; }

    /// <summary>
    ///  The keys pressed, as the view made them; null for none.
    /// </summary>
    public object? Gesture { get; private set; }

    internal void Change(object? gesture, string text)
    {
        Gesture = gesture;
        Text = text;
        IsChanged = true;
    }

    internal void ShowDefault()
    {
        Gesture = null;
        Text = DefaultText;
        IsChanged = false;
    }
}

/// <summary>
///  One window's hotkeys on the Hotkeys page.
/// </summary>
/// <param name="title">Upstream's name of the window's hotkeys (<c>HotkeySettingsName</c>).</param>
/// <param name="rows">A row per command whose hotkey can be changed.</param>
/// <param name="save">Writes the changed rows into upstream's serialized hotkeys.</param>
public sealed class HotkeyGroup(string title, IReadOnlyList<HotkeyRow> rows,
    Func<string?, IReadOnlyList<HotkeyRow>, string?> save)
{
    public string Title { get; } = title;

    public IReadOnlyList<HotkeyRow> Rows { get; } = rows;

    /// <summary>
    ///  <paramref name="serializedHotkeys"/> with this window's changes written in, or unchanged when there are none.
    /// </summary>
    public string? Apply(string? serializedHotkeys)
        => Rows.Where(row => row.IsChanged).ToList() is { Count: > 0 } changed
            ? save(serializedHotkeys, changed)
            : serializedHotkeys;
}

/// <summary>
///  Upstream's <c>HotkeysSettingsPage</c> with its <c>ControlHotkeys</c>: the windows, the selected window's commands with
///  their keys, the box the selected command's new keys are pressed in (<see cref="Capture"/>) with Apply and Clear, and
///  "Reset all Hotkeys to defaults".
/// </summary>
public sealed partial class HotkeysPageViewModel : ObservableObject
{
    // The designer's text of upstream's box, which shows until keys are pressed or a command is selected.
    private const string NoKeysYet = "None";

    // Upstream's _usedKeys: the keys in use when the page was read, which Apply does not change.
    private readonly HashSet<string> _usedKeys;
    private object? _gesture;

    public HotkeysPageViewModel(IEnumerable<HotkeyGroup> groups)
    {
        Groups = [.. groups];
        _usedKeys = [.. Groups.SelectMany(group => group.Rows).Select(row => row.Text).Where(text => text.Length > 0)];
    }

    /// <summary>
    ///  Upstream's "Hotkeyable Items": the windows, and the scripts.
    /// </summary>
    public IReadOnlyList<HotkeyGroup> Groups { get; }

    /// <summary>
    ///  The window whose commands are listed; none at first, as upstream.
    /// </summary>
    [ObservableProperty]
    public partial HotkeyGroup? SelectedGroup { get; set; }

    /// <summary>
    ///  The command whose keys the box shows and Apply and Clear change.
    /// </summary>
    [ObservableProperty]
    public partial HotkeyRow? SelectedRow { get; set; }

    /// <summary>
    ///  The text of the box the new keys are pressed in.
    /// </summary>
    [ObservableProperty]
    public partial string KeysText { get; private set; } = NoKeysYet;

    /// <summary>
    ///  The keys in the box are a command's already, which upstream shows in red.
    /// </summary>
    [ObservableProperty]
    public partial bool AreKeysInUse { get; private set; } = true;

    /// <summary>
    ///  True once the hotkeys were reset: then nothing stored is kept on save, not even the hotkeys of what the shell does
    ///  not have.
    /// </summary>
    public bool IsReset { get; private set; }

    /// <summary>
    ///  Shows the keys pressed in the box; Apply gives them to the selected command.
    /// </summary>
    public void Capture(object? gesture, string text)
    {
        _gesture = gesture;
        KeysText = text;

        // As upstream, the color stays when the box is emptied.
        if (text.Length > 0)
        {
            AreKeysInUse = _usedKeys.Contains(text);
        }
    }

    /// <summary>
    ///  Upstream's hotkeys to store: <paramref name="stored"/> (nothing after a reset) with every change written in.
    /// </summary>
    public string? Apply(string? stored)
        => Groups.Aggregate(IsReset ? null : stored, (hotkeys, group) => group.Apply(hotkeys));

    partial void OnSelectedGroupChanged(HotkeyGroup? value) => SelectedRow = null;

    partial void OnSelectedRowChanged(HotkeyRow? value) => Capture(value?.Gesture, value?.Text ?? "");

    [RelayCommand]
    private void ApplyKeys()
    {
        // Keys that were not pressed here are the command's own, which stay as they are stored.
        if (SelectedRow is { } row && row.Text != KeysText)
        {
            row.Change(_gesture, KeysText);
        }

        // Upstream fills its list again, with no command selected.
        SelectedRow = null;
    }

    [RelayCommand]
    private void ClearKeys()
    {
        SelectedRow?.Change(null, "");
        SelectedRow = null;
    }

    // Upstream's bResetToDefaults_Click: the rows show the defaults; only Save stores it, as upstream's page.
    [RelayCommand]
    private void ResetToDefaults()
    {
        IsReset = true;
        foreach (HotkeyRow row in Groups.SelectMany(group => group.Rows))
        {
            row.ShowDefault();
        }

        // Upstream fills its lists again, with nothing selected.
        SelectedGroup = null;
    }
}
