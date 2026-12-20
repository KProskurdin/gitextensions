using AwesomeAssertions;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class HotkeysPageViewModelTests
{
    private readonly List<string> _saved = [];

    [SetUp]
    public void SetUp() => _saved.Clear();

    [Test]
    public void ApplyKeys_should_give_the_pressed_keys_to_the_selected_command()
    {
        HotkeysPageViewModel page = New();
        HotkeyRow commit = Select(page, 0, 0);
        page.KeysText.Should().Be("Ctrl+C", "the box shows the command's keys");

        page.Capture("gesture", "Ctrl+K");
        commit.Text.Should().Be("Ctrl+C", "only Apply changes the command");
        page.ApplyKeysCommand.Execute(null);

        (commit.Text, commit.IsChanged, commit.Gesture).Should().Be(("Ctrl+K", true, "gesture"));
        (page.SelectedRow, page.KeysText).Should().Be((null, ""), "upstream fills its list again");
        page.Apply("stored").Should().Be("stored+Browse:Commit=Ctrl+K");
        _saved.Should().Equal(["Browse"], "only the window with a change is written");
    }

    [Test]
    public void ApplyKeys_should_leave_a_command_whose_keys_were_not_changed()
    {
        HotkeysPageViewModel page = New();
        HotkeyRow commit = Select(page, 0, 0);

        page.ApplyKeysCommand.Execute(null);
        page.Capture("gesture", "Ctrl+K");
        page.ApplyKeysCommand.Execute(null);

        commit.IsChanged.Should().BeFalse();
        page.Apply("stored").Should().Be("stored");
    }

    [Test]
    public void ClearKeys_should_remove_the_keys()
    {
        HotkeysPageViewModel page = New();
        HotkeyRow push = Select(page, 0, 1);

        page.ClearKeysCommand.Execute(null);

        (push.Text, push.Gesture, push.IsChanged).Should().Be(("", null, true));
        page.KeysText.Should().BeEmpty();
        page.Apply(null).Should().Be("+Browse:Push=");
    }

    [Test]
    public void Keys_a_command_has_already_should_be_marked()
    {
        HotkeysPageViewModel page = New();
        (page.KeysText, page.AreKeysInUse).Should().Be(("None", true), "upstream's box starts so");

        page.Capture("gesture", "Ctrl+K");
        page.AreKeysInUse.Should().BeFalse();

        page.Capture("gesture", "F5");
        page.AreKeysInUse.Should().BeTrue();
    }

    [Test]
    public void Nothing_should_be_selected_at_first_nor_after_another_window()
    {
        HotkeysPageViewModel page = New();
        page.SelectedGroup.Should().BeNull();

        Select(page, 0, 0);
        page.SelectedGroup = page.Groups[1];

        page.SelectedRow.Should().BeNull();
    }

    [Test]
    public void Reset_should_show_the_defaults_and_drop_what_was_stored()
    {
        HotkeysPageViewModel page = New();
        Select(page, 0, 0);
        page.Capture("gesture", "Ctrl+K");
        page.ApplyKeysCommand.Execute(null);

        page.ResetToDefaultsCommand.Execute(null);

        page.Groups.SelectMany(group => group.Rows).Select(row => row.Text).Should().Equal("Ctrl+Space", "Ctrl+Up", "F5");
        page.Groups.SelectMany(group => group.Rows).Should().NotContain(row => row.IsChanged);
        page.SelectedGroup.Should().BeNull();
        page.Apply("stored").Should().BeNull("nothing stored is kept, not even the hotkeys of what the shell does not have");
    }

    [Test]
    public void A_window_without_hotkeys_to_change_should_be_listed_too()
        => New().Groups.Select(group => group.Title).Should().Equal("Browse", "Commit", "Scripts");

    private static HotkeyRow Select(HotkeysPageViewModel page, int group, int row)
    {
        page.SelectedGroup = page.Groups[group];
        page.SelectedRow = page.SelectedGroup.Rows[row];
        return page.SelectedRow;
    }

    private HotkeysPageViewModel New()
        => new(
        [
            Group("Browse", new HotkeyRow("Commit", "Commit", "Ctrl+C", "Ctrl+Space"), new HotkeyRow("Push", "Push", "Ctrl+P", "Ctrl+Up")),
            Group("Commit", new HotkeyRow("Refresh", "Refresh", "F5", "F5")),
            Group("Scripts"),
        ]);

    private HotkeyGroup Group(string title, params HotkeyRow[] rows)
        => new(title, rows, (stored, changed) =>
        {
            _saved.Add(title);
            return stored + string.Concat(changed.Select(row => $"+{title}:{row.Command}={row.Text}"));
        });
}
