using AwesomeAssertions;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Presentation;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class BrowseToolbarItemsViewModelTests
{
    private const string Group = "ToolBar_group:Text filter";
    private static readonly BrowseToolbarItem _separator = BrowseToolbarItem.Separator;

    private InMemoryAppPreferences _preferences = null!;

    [SetUp]
    public void SetUp() => _preferences = new InMemoryAppPreferences();

    [Test]
    public void Menu_should_have_a_check_per_item_and_one_for_a_group()
    {
        BrowseToolbarItemsViewModel toolbar = New(new("a"), _separator, new(Group), new(Group), new("b"));

        IReadOnlyList<MenuEntry> menu = toolbar.Menu(index => ($"tip {index}", $"image {index}"));

        menu.Select(entry => (entry.Text, entry.IsSeparator, entry.IsChecked)).Should()
            .Equal(("tip 0", false, true), ("", true, null), ("tip 2", false, true), ("tip 4", false, true));
        menu[0].Image.Should().Be("image 0");
        menu.Where(entry => !entry.IsSeparator).Should().OnlyContain(entry => entry.StaysOpen);
    }

    [Test]
    public void The_buttons_for_one_pull_action_should_be_hidden_until_chosen()
    {
        BrowseToolbarItem fetch = new(BrowseToolbarItem.PullShortcutPrefix + "fetchToolStripMenuItem");
        BrowseToolbarItemsViewModel toolbar = New(fetch, new("pull"));
        toolbar.Shown().Should().Equal(false, true);

        Click(toolbar, 0);

        toolbar.Shown().Should().Equal(true, true);
    }

    [Test]
    public void A_click_should_store_the_choice_for_the_whole_group()
    {
        BrowseToolbarItemsViewModel toolbar = New(new(Group), new(Group), new("b"));
        int changes = 0;
        toolbar.ShownChanged += (_, _) => changes++;

        Click(toolbar, 0);

        toolbar.Shown().Should().Equal(false, false, true);
        _preferences.IsBrowseToolbarItemVisible(Group, byDefault: true).Should().BeFalse();
        (changes, _preferences.SaveCount).Should().Be((1, 1));

        Click(toolbar, 0);
        toolbar.Shown().Should().Equal(true, true, true);
    }

    // As upstream's AdaptSeparatorsVisibility: none at either end, and one between two shown items.
    [TestCase("a|b|c", "", ExpectedResult = "a|b|c")]
    [TestCase("a|b|c", "a", ExpectedResult = "b|c")]
    [TestCase("a|b|c", "b", ExpectedResult = "a|c")]
    [TestCase("a|b|c", "c", ExpectedResult = "a|b")]
    [TestCase("a|b|c", "bc", ExpectedResult = "a")]
    [TestCase("a|b|c", "abc", ExpectedResult = "")]
    public string A_separator_should_show_between_shown_items_only(string items, string hidden)
    {
        foreach (char key in hidden)
        {
            _preferences.SetBrowseToolbarItemVisible(key.ToString(), visible: false, byDefault: true);
        }

        IReadOnlyList<bool> shown = New([.. items.Select(key => key == '|' ? _separator : new BrowseToolbarItem(key.ToString()))])
            .Shown();

        return string.Concat(items.Where((_, index) => shown[index]));
    }

    private static void Click(BrowseToolbarItemsViewModel toolbar, int entry)
    {
        MenuEntry item = toolbar.Menu(_ => ("", null))[entry];
        item.Command!.Execute(item.CommandParameter);
    }

    private BrowseToolbarItemsViewModel New(params BrowseToolbarItem[] items) => new(_preferences, items);
}
