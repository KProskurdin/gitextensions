using AwesomeAssertions;
using GitExtensions.Xplat.Core.Presentation;
using GitExtensions.Xplat.Core.Repository;
using NSubstitute;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class BrowseWindowsViewModelTests
{
    private const string RepoA = "/src/a";
    private const string RepoB = "/src/b";

    private IBrowseWindows _windows = null!;

    [SetUp]
    public void Setup()
    {
        _windows = Substitute.For<IBrowseWindows>();
    }

    [Test]
    public void Route_should_activate_the_window_that_shows_the_repository()
    {
        BrowseWindowsViewModel.Route([null, RepoB, RepoA], RepoA + "/", reuseDashboard: true)
            .Should().Be((BrowseWindowRoute.Activate, 2));
    }

    [Test]
    public void Route_should_reuse_the_most_recently_active_dashboard_window_only_when_asked()
    {
        BrowseWindowsViewModel.Route([RepoB, null, null], RepoA, reuseDashboard: true)
            .Should().Be((BrowseWindowRoute.Reuse, 1));
        BrowseWindowsViewModel.Route([RepoB, null], RepoA, reuseDashboard: false)
            .Should().Be((BrowseWindowRoute.OpenNew, -1));
    }

    [Test]
    public void Route_should_open_a_new_window_when_no_window_is_open()
    {
        BrowseWindowsViewModel.Route([], RepoA, reuseDashboard: true).Should().Be((BrowseWindowRoute.OpenNew, -1));
    }

    [Test]
    public void OpenRepository_should_find_the_window_of_the_repository_a_subfolder_belongs_to()
    {
        _windows.OpenRepositories.Returns([RepoB, RepoA]);
        BrowseWindowsViewModel viewModel = new(_windows, path => path.StartsWith(RepoA, StringComparison.Ordinal) ? RepoA : path);

        viewModel.OpenRepositoryCommand.Execute(RepoA + "/docs");

        _windows.Received(1).Activate(1);
        _windows.DidNotReceiveWithAnyArgs().OpenNew(default);
    }

    [Test]
    public void OpenRepository_should_open_the_folder_in_a_dashboard_window_or_a_new_one()
    {
        _windows.OpenRepositories.Returns([RepoB, null]);
        BrowseWindowsViewModel viewModel = new(_windows, path => path);

        viewModel.OpenRepositoryCommand.Execute(RepoA);
        _windows.Received(1).OpenIn(1, RepoA);

        _windows.OpenRepositories.Returns([RepoB]);
        viewModel.OpenRepositoryCommand.Execute(RepoA);
        _windows.Received(1).OpenNew(RepoA);
    }

    [Test]
    public void OpenInNewWindow_should_never_take_over_a_dashboard_window()
    {
        _windows.OpenRepositories.Returns([null]);
        BrowseWindowsViewModel viewModel = new(_windows, path => path);

        viewModel.OpenInNewWindow(RepoA);

        _windows.Received(1).OpenNew(RepoA);
        _windows.DidNotReceiveWithAnyArgs().OpenIn(default, default!);
    }

    [Test]
    public void NewWindow_should_open_a_window_on_the_dashboard()
    {
        BrowseWindowsViewModel viewModel = new(_windows, path => path);

        viewModel.NewWindowCommand.Execute(null);

        _windows.Received(1).OpenNew(null);
    }

    [Test]
    public void About_and_Settings_should_go_to_a_browse_window()
    {
        BrowseWindowsViewModel viewModel = new(_windows, path => path);

        viewModel.AboutCommand.Execute(null);
        viewModel.SettingsCommand.Execute(null);

        _windows.Received(2).WithWindow(Arg.Any<Action<BrowseToolbarViewModel>>());
    }

    [Test]
    public void DockMenu_should_list_New_Window_then_the_recent_repositories()
    {
        BrowseWindowsViewModel viewModel = new(_windows, path => path);

        IReadOnlyList<MenuEntry> entries = viewModel.DockMenu([new RepositoryEntry(RepoA), new RepositoryEntry(RepoB)]);

        entries[0].Text.Should().Be(BrowseWindowsViewModel.NewWindowText);
        entries[0].Command.Should().BeSameAs(viewModel.NewWindowCommand);
        entries[1].IsSeparator.Should().BeTrue();
        entries.Skip(2).Select(entry => entry.CommandParameter).Should().Equal(RepoA, RepoB);
        entries.Skip(2).Should().OnlyContain(entry => entry.Command == viewModel.OpenRepositoryCommand);
    }

    [Test]
    public void DockMenu_should_have_only_New_Window_without_recent_repositories()
    {
        BrowseWindowsViewModel viewModel = new(_windows, path => path);

        viewModel.DockMenu([]).Should().ContainSingle().Which.Text.Should().Be(BrowseWindowsViewModel.NewWindowText);
    }
}
