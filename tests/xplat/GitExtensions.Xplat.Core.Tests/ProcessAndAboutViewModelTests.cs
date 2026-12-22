using AwesomeAssertions;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Platform;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class ProcessAndAboutViewModelTests
{
    private const string RepositoryPath = "/work/repo";

    // What upstream's FormProcess writes once its command has ended.
    private static readonly string[] EndLines = ["Done", "", "Press Enter or Esc to exit..."];

    [Test]
    public async Task ProcessViewModel_should_follow_the_operation_and_close_after_success_unless_kept_open()
    {
        FakeGitOperations git = new();
        RepositoryOperationsViewModel actions = new(git);
        FakeDialogHost host = new();
        ProcessViewModel viewModel = new(host, actions, new InMemoryAppPreferences { CloseProcessDialog = false });

        Task fetch = actions.FetchAsync(RepositoryPath, "origin", prune: false);

        viewModel.StateImage.Should().Be("StatusBadgeWaiting");
        viewModel.OutputLines.Should().NotContain("Done");
        viewModel.AbortCommand.CanExecute(null).Should().BeTrue();
        viewModel.CloseCommand.CanExecute(null).Should().BeFalse();
        viewModel.Title.Should().StartWith($"{FakeDialogHost.TranslatedMark}Process (", "upstream's title");
        git.OutputAt(0)!.Report(new GitOutputLine("Receiving objects:  45%  ", IsProgress: true));
        viewModel.Title.Should().Be("Receiving objects:  45%", "upstream's title shows the progress");
        git.OutputAt(0)!.Report(new GitOutputLine("From origin", IsProgress: false));
        viewModel.Title.Should().Be("Receiving objects:  45%");
        git.Complete(0);
        await fetch;
        viewModel.Title.Should().Be($"{FakeDialogHost.TranslatedMark}Done");
        viewModel.StateImage.Should().Be("StatusBadgeSuccess");
        viewModel.OutputLines.TakeLast(3).Should().Equal(EndLines);
        viewModel.CloseCommand.CanExecute(null).Should().BeTrue();
        host.IsClosed.Should().BeFalse("the dialog is kept open");

        viewModel.KeepDialogOpen = false;

        host.IsClosed.Should().BeTrue("turning the setting off after success closes the dialog");
        viewModel.Detach();
    }

    [Test]
    public async Task ProcessViewModel_should_be_called_by_the_operations_caption_until_git_tells_its_progress()
    {
        FakeGitOperations git = new();
        RepositoryOperationsViewModel actions = new(git);
        ProcessViewModel viewModel = new(new FakeDialogHost(), actions, new InMemoryAppPreferences());
        string caption = string.Format(PushDialog.PushToCaption, "origin");

        Task<bool> push = actions.PushAsync(RepositoryPath,
            new PushRequest("origin", "main", "main", GitCommands.Git.ForcePushOptions.DoNotForce, Track: false),
            caption: caption);

        viewModel.Title.Should().Be(caption);
        viewModel.ShowsCommand.Should().BeTrue();
        git.Complete(0);
        await push;
        viewModel.Detach();
    }

    [Test]
    public async Task ProcessViewModel_should_close_by_itself_after_success_when_not_kept_open()
    {
        FakeGitOperations git = new();
        RepositoryOperationsViewModel actions = new(git);
        FakeDialogHost host = new();
        InMemoryAppPreferences preferences = new() { CloseProcessDialog = true };
        ProcessViewModel viewModel = new(host, actions, preferences);
        viewModel.KeepDialogOpen.Should().BeFalse();

        Task fetch = actions.FetchAsync(RepositoryPath, "origin", prune: false);
        git.Complete(0);
        await fetch;

        host.IsClosed.Should().BeTrue();
        viewModel.Detach();
    }

    [Test]
    public async Task ProcessViewModel_should_show_a_failure()
    {
        FakeGitOperations git = new();
        RepositoryOperationsViewModel actions = new(git);
        ProcessViewModel viewModel = new(new FakeDialogHost(), actions, new InMemoryAppPreferences());

        Task fetch = actions.FetchAsync(RepositoryPath, "origin", prune: false);
        git.Fail(0, new InvalidOperationException("no remote"));
        await fetch;

        viewModel.StateImage.Should().Be("StatusBadgeError");
        viewModel.OutputLines.Should().Contain("no remote");
        viewModel.OutputLines.TakeLast(3).Should().Equal(EndLines);
        viewModel.Detach();
    }

    [Test]
    public async Task ProcessViewModel_should_close_when_the_command_is_aborted()
    {
        FakeGitOperations git = new();
        RepositoryOperationsViewModel actions = new(git);
        FakeDialogHost host = new();
        ProcessViewModel viewModel = new(host, actions, new InMemoryAppPreferences { CloseProcessDialog = false });

        Task fetch = actions.FetchAsync(RepositoryPath, "origin", prune: false);
        git.Fail(0, new OperationCanceledException());
        await fetch;

        host.IsClosed.Should().BeTrue("upstream's Abort closes the dialog");
        viewModel.Detach();
    }

    [Test]
    public void AboutViewModel_should_thank_a_contributor_and_show_the_information_without_marks()
    {
        AboutViewModel viewModel = new(new FakeDialogHost(), "Git Extensions", [" ann ", "bob"], new Random(1));

        viewModel.ThanksText.Should().StartWith(FakeDialogHost.TranslatedMark + "Thanks to over 2 contributors: ")
            .And.Match(text => text.EndsWith("ann") || text.EndsWith("bob"));
        viewModel.ShowInformation("- Git Extensions 6.0\r\n- Git 2.53.0");
        viewModel.EnvironmentInfo.Should().Be("Git Extensions 6.0\r\nGit 2.53.0");
        viewModel.ProductName.Should().Be("Git Extensions");
    }
}
