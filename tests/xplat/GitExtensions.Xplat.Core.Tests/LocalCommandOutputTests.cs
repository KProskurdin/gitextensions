using GitCommands.Git;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.Operations;

namespace GitExtensions.Xplat.Core.Tests;

/// <summary>
///  The local commands upstream runs in its process dialog (<c>FormProcess</c>) and those it runs without one.
/// </summary>
[TestFixture]
internal sealed class LocalCommandOutputTests
{
    private const string Repository = "/repo";
    private FakeGitOperations _git = null!;
    private RepositoryOperationsViewModel _viewModel = null!;
    private int _windows;

    [SetUp]
    public void SetUp()
    {
        _git = new FakeGitOperations();
        _viewModel = new RepositoryOperationsViewModel(_git);
        _windows = 0;
        _viewModel.RemoteOperationStarted += (_, _) => _windows++;
    }

    private static IEnumerable<TestCaseData> Shown()
    {
        yield return Case("commit", actions => actions.CommitAsync(Repository, "subject", false, false, ""));
        yield return Case("checkout", actions => actions.CheckoutBranchAsync(Repository, "main", "checkout main"));
        yield return Case("create branch", actions => actions.CreateBranchAsync(Repository, "new", checkout: true));
        yield return Case("delete branches", actions => actions.DeleteBranchesAsync(Repository, ["a", "b"]));
        yield return Case("delete remote branches", actions => actions.DeleteRemoteBranchesAsync(Repository, "origin", ["a"]));
        yield return Case("merge", actions => actions.MergeBranchAsync(Repository, "main", "merge main"));
        yield return Case("cherry pick", actions => actions.CherryPickAsync(Repository, "HEAD", "cherry-pick HEAD"));
        yield return Case("reset", actions => actions.ResetCurrentBranchAsync(Repository, "HEAD", ResetMode.Hard));
        yield return Case("stash", actions => actions.StashAsync(Repository, "", false, false));
        yield return Case("stash drop", actions => actions.DropStashAsync(Repository, "stash@{0}"));
        yield return Case("abort merge", actions => actions.AbortMergeAsync(Repository));
        yield return Case("prune worktrees", actions => actions.PruneWorktreesAsync(Repository));
        yield return Case("synchronize submodules", actions => actions.SyncSubmodulesAsync(Repository, path: null));
    }

    private static IEnumerable<TestCaseData> Silent()
    {
        yield return Case("stage", actions => actions.StageAsync(Repository, ["a.txt"]));
        yield return Case("unstage", actions => actions.UnstageAsync(Repository, ["a.txt"]));
        yield return Case("undo commit", actions => actions.ResetAsync(Repository, "HEAD~1", ResetMode.Soft));
        yield return Case("delete tag", actions => actions.DeleteTagAsync(Repository, "v1"));
        yield return Case("rename remote", actions => actions.RenameRemoteAsync(Repository, "origin", "other"));
        yield return Case("reset files", actions => actions.DiscardChangesAsync(Repository, ["a.txt"]));
    }

    [TestCaseSource(nameof(Shown))]
    public async Task Local_command_should_show_its_output_and_wait_for_the_window(
        Func<RepositoryOperationsViewModel, Task<bool>> run)
    {
        using SemaphoreSlim closed = new(initialCount: 0);
        _viewModel.OutputClosed = () => closed.WaitAsync();

        Task<bool> running = run(_viewModel);
        _windows.Should().Be(1);
        _viewModel.OutputDirectory.Should().Be(Repository);
        _git.BoundOutput.Should().NotBeNull();

        _git.Complete(0);
        _viewModel.RemoteState.Should().Be(RemoteOperationState.Succeeded);
        running.IsCompleted.Should().BeFalse("upstream's dialog is modal");

        closed.Release();
        (await running).Should().BeTrue();
    }

    [TestCaseSource(nameof(Silent))]
    public async Task Command_upstream_runs_without_its_dialog_should_show_no_window(
        Func<RepositoryOperationsViewModel, Task<bool>> run)
    {
        Task<bool> running = run(_viewModel);
        _git.Complete(0);

        (await running).Should().BeTrue();
        _windows.Should().Be(0);
    }

    [Test]
    public async Task Failed_local_command_should_be_told_by_its_output()
    {
        Task<bool> running = _viewModel.AbortMergeAsync(Repository);
        _git.Fail(0, new GitOperationException("fatal: There is no merge to abort"));

        (await running).Should().BeFalse();
        _viewModel.IsErrorInOutput.Should().BeTrue();
    }

    [Test]
    public async Task Run_should_be_recorded_with_its_command_line()
    {
        OutputHistory history = new(depth: 5);
        _viewModel.History = history;

        Task<bool> running = _viewModel.AbortMergeAsync(Repository);
        _git.BoundOutput!.Report(new GitOutputLine("\"git\" merge --abort", IsProgress: false, IsCommand: true));
        _git.BoundOutput.Report(new GitOutputLine("done", IsProgress: false));
        _git.Complete(0);
        await running;

        history.History.Should().Contain($" \"git\" merge --abort{Environment.NewLine}done");
    }

    private static TestCaseData Case(string name, Func<RepositoryOperationsViewModel, Task<bool>> run)
        => new TestCaseData(run).SetArgDisplayNames(name);
}
