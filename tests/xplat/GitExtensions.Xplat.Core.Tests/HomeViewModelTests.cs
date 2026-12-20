using AwesomeAssertions;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class HomeViewModelTests
{
    private const string DefaultHome = "default";
    private const string Profile = "profile";
    private const string Documents = "documents";

    private readonly HashSet<string> _folders = [];
    private readonly HashSet<string> _configs = [];
    private InMemoryAppPreferences _preferences = null!;
    private FakeDialogHost _host = null!;
    private int _environmentSet;

    [SetUp]
    public void SetUp()
    {
        _folders.Clear();
        _folders.UnionWith([DefaultHome, Profile, Documents]);
        _configs.Clear();
        _preferences = new InMemoryAppPreferences();
        _host = new FakeDialogHost();
        _environmentSet = 0;
    }

    [Test]
    public async Task LocateAsync_should_choose_the_first_folder_with_a_global_config_and_say_so()
    {
        _configs.Add(Path.Join(Documents, ".gitconfig"));
        HomeViewModel viewModel = New();
        viewModel.Choice.Should().Be(HomeChoice.Default);

        await viewModel.LocateAsync();

        _host.Messages.Should().ContainSingle().Which.Should().Contain(Documents);
        (viewModel.Choice, viewModel.OtherFolder).Should().Be((HomeChoice.Other, Documents));

        _configs.Add(Path.Join(Profile, ".gitconfig"));
        await viewModel.LocateAsync();
        viewModel.Choice.Should().Be(HomeChoice.UserProfile);
    }

    [Test]
    public async Task LocateAsync_should_keep_the_stored_choice_when_no_folder_has_a_global_config()
    {
        _preferences.UserProfileHomeDir = true;
        HomeViewModel viewModel = New();

        await viewModel.LocateAsync();

        _host.Messages.Should().BeEmpty();
        viewModel.Choice.Should().Be(HomeChoice.UserProfile);
    }

    [Test]
    public async Task Ok_should_store_the_choice_at_once()
    {
        HomeViewModel viewModel = New();
        viewModel.Choice = HomeChoice.UserProfile;

        await viewModel.OkCommand.ExecuteAsync(null);

        (_preferences.UserProfileHomeDir, _preferences.CustomHomeDir, _preferences.SaveCount).Should().Be((true, "", 1));
        (_environmentSet, _host.IsClosed).Should().Be((1, true));
    }

    [Test]
    public async Task Ok_should_refuse_another_folder_that_is_missing()
    {
        HomeViewModel viewModel = New();
        viewModel.Choice = HomeChoice.Other;

        await viewModel.OkCommand.ExecuteAsync(null);
        viewModel.OtherFolder = "gone";
        await viewModel.OkCommand.ExecuteAsync(null);

        _host.Messages.Should().HaveCount(2);
        _host.Messages[0].Should().Be(HomeSettings.NoHomeDirectorySpecified);
        _host.Messages[1].Should().Contain("\"gone\"");
        (_preferences.SaveCount, _host.IsClosed).Should().Be((0, false));
    }

    [Test]
    public async Task Browse_should_fill_in_the_folder_picked()
    {
        HomeViewModel viewModel = New(picked: Documents);

        await viewModel.BrowseCommand.ExecuteAsync(null);

        (viewModel.OtherFolder, viewModel.Choice).Should().Be((Documents, HomeChoice.Default));
    }

    private HomeViewModel New(string? picked = null)
        => new(_host, _preferences,
            new HomeLookup(name => name == "USERPROFILE" ? Profile : null, _ => null, () => Documents, _folders.Contains,
                _configs.Contains),
            _ => Task.FromResult(picked), () => _environmentSet++, () => DefaultHome);
}
