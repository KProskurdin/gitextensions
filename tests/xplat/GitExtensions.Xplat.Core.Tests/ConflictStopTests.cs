using AwesomeAssertions;
using GitExtensions.Xplat.Core.Operations;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

/// <summary>
///  A pull or a stash that stopped on conflicts: upstream's <c>FormPull.CheckMergeConflictsOnError</c> and
///  <c>MergeConflictHandler</c> instead of an error.
/// </summary>
internal sealed class ConflictStopTests
{
    private const string RepositoryPath = "/work/one";

    private FakeGitOperations _git = null!;
    private FakePrompts _prompts = null!;
    private RepositoryOperationsViewModel _viewModel = null!;
    private List<string> _changedPaths = null!;
    private List<string> _errors = null!;
    private bool _isRebasing;
    private bool _hasConflicts;

    [SetUp]
    public void SetUp()
    {
        _git = new FakeGitOperations();
        _isRebasing = false;
        _hasConflicts = false;
        _viewModel = new RepositoryOperationsViewModel(_git)
        {
            IsRebasing = _ => _isRebasing,
            HasConflicts = _ => _hasConflicts,
        };
        _prompts = new FakePrompts(_viewModel);
        _viewModel.ConflictPrompts = _prompts;
        _changedPaths = [];
        _viewModel.RepositoryChanged += (_, e) => _changedPaths.Add(e.RepositoryPath);
        _errors = [];
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RepositoryOperationsViewModel.ErrorMessage)
                && _viewModel.ErrorMessage is { } message)
            {
                _errors.Add(message);
            }
        };
    }

    // A rebase stopped for another reason than conflicts is continued in the rebase window, too; a merge pull never opens
    // it, as upstream checks the dialog's Rebase.
    [TestCase(PullAction.Merge, false, true, "resolve /work/one commit=True")]
    [TestCase(PullAction.Rebase, true, true, "rebase /work/one")]
    [TestCase(PullAction.Rebase, true, false, "rebase /work/one")]
    [TestCase(PullAction.Rebase, false, true, "resolve /work/one commit=True")]
    [TestCase(PullAction.Merge, true, true, "resolve /work/one commit=True")]
    public async Task PullAsync_should_ask_about_the_conflicts_instead_of_showing_an_error(PullAction action,
        bool isRebasing, bool hasConflicts, string prompt)
    {
        _isRebasing = isRebasing;
        _hasConflicts = hasConflicts;

        (await PullAsync(action)).Should().Be(PullOutcome.StoppedOnConflicts);

        _prompts.Shown.Should().Equal(prompt);
        _prompts.WasBusy.Should().BeFalse("the windows run operations of their own");
        _errors.Should().BeEmpty();
        _viewModel.RemoteState.Should().Be(RemoteOperationState.Failed, "the process window keeps git's output open");
        _changedPaths.Should().Equal(RepositoryPath);
    }

    [Test]
    public async Task PullAsync_should_show_the_error_and_reload_when_it_failed_without_conflicts()
    {
        (await PullAsync(PullAction.Rebase)).Should().Be(PullOutcome.Failed);

        _prompts.Shown.Should().BeEmpty();
        _errors.Should().Equal("failed");
        _changedPaths.Should().Equal(RepositoryPath);
    }

    [Test]
    public async Task PullAsync_should_not_ask_about_conflicts_after_a_failed_fetch_or_a_cancelled_pull()
    {
        _hasConflicts = true;

        (await PullAsync(PullAction.FetchOnly)).Should().Be(PullOutcome.Failed);
        (await PullAsync(PullAction.Merge, new OperationCanceledException())).Should().Be(PullOutcome.Failed);

        _prompts.Shown.Should().BeEmpty();
        _errors.Should().Equal("failed");
    }

    [Test]
    public async Task PullAsync_should_show_the_error_without_prompts()
    {
        _viewModel.ConflictPrompts = null;
        _hasConflicts = true;

        (await PullAsync(PullAction.Merge)).Should().Be(PullOutcome.Failed);

        _errors.Should().Equal("failed");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task PopStashAsync_and_ApplyStashAsync_should_offer_to_solve_the_conflicts_without_a_commit(bool pop)
    {
        _hasConflicts = true;
        _isRebasing = true;

        (await StashAsync(pop)).Should().BeFalse();

        _prompts.Shown.Should().Equal("resolve /work/one commit=False");
        _prompts.WasBusy.Should().BeFalse();
        _errors.Should().BeEmpty();
        _changedPaths.Should().Equal(RepositoryPath);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task PopStashAsync_and_ApplyStashAsync_should_show_the_error_when_they_failed_without_conflicts(bool pop)
    {
        (await StashAsync(pop)).Should().BeFalse();

        _prompts.Shown.Should().BeEmpty();
        _errors.Should().Equal("failed");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task PopStashAsync_and_ApplyStashAsync_should_show_gits_output(bool pop)
    {
        int started = 0;
        _viewModel.RemoteOperationStarted += (_, _) => started++;

        await StashAsync(pop);

        started.Should().Be(1);
        _git.OutputAt(0).Should().NotBeNull();
        _viewModel.OutputTitle.Should().Be(pop ? "Stash pop stash@{0}" : "Stash apply stash@{0}");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task PushAsync_should_show_the_error_only_when_the_caller_does_not_handle_it(bool isHandled)
    {
        Task<bool> push = _viewModel.PushAsync(RepositoryPath,
            new PushRequest("origin", "main", "", GitCommands.Git.ForcePushOptions.DoNotForce, Track: false),
            () => isHandled);
        _git.Fail(0, new GitOperationException("failed"));

        (await push).Should().BeFalse();
        _errors.Should().HaveCount(isHandled ? 0 : 1);
        _viewModel.RemoteState.Should().Be(RemoteOperationState.Failed);
        _changedPaths.Should().BeEmpty("a failed push changes nothing here");
    }

    private Task<PullOutcome> PullAsync(PullAction action, Exception? failure = null)
    {
        Task<PullOutcome> pull = _viewModel.PullAsync(RepositoryPath,
            new PullRequest("origin", "main", action, Prune: false, AutoStash: false));
        _git.Fail(_git.Count - 1, failure ?? new GitOperationException("failed"));
        return pull;
    }

    private Task<bool> StashAsync(bool pop)
    {
        Task<bool> stash = pop
            ? _viewModel.PopStashAsync(RepositoryPath, "stash@{0}")
            : _viewModel.ApplyStashAsync(RepositoryPath, "stash@{0}");
        _git.Fail(0, new GitOperationException("failed"));
        return stash;
    }

    private sealed class FakePrompts(RepositoryOperationsViewModel actions) : IConflictPrompts
    {
        public List<string> Shown { get; } = [];

        public bool WasBusy { get; private set; }

        public Task ContinueRebaseAsync(string repositoryPath) => ShowAsync($"rebase {repositoryPath}");

        public Task OfferToResolveConflictsAsync(string repositoryPath, bool offerCommit)
            => ShowAsync($"resolve {repositoryPath} commit={offerCommit}");

        private Task ShowAsync(string prompt)
        {
            Shown.Add(prompt);
            WasBusy |= actions.IsBusy;
            return Task.CompletedTask;
        }
    }
}
