using CommonTestUtils;
using GitCommands;
using GitExtensions.Extensibility;
using GitExtensions.Plugins.DeleteUnusedBranches;

namespace DeleteUnusedBranchesTests;

// The fork's view model of upstream's DeleteUnusedBranchesForm, with upstream's session refs (f00065009).
public sealed class XplatDeleteUnusedBranchesViewModelTests
{
    private const string SessionRefsFilters = "--exclude=refs/agents/** --exclude=refs/copilot/**";

    private ReferenceRepository _repository = null!;
    private RecordingHost _host = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new ReferenceRepository();
        _host = new RecordingHost();
    }

    [TearDown]
    public void TearDown() => _repository.Dispose();

    [Test]
    public void Opening_should_neither_warn_about_unmerged_branches_nor_clear_but_a_later_change_should()
    {
        DeleteUnusedBranchesViewModel viewModel = NewViewModel(includeUnmerged: true);

        _host.Messages.Should().BeEmpty();
        viewModel.IncludeUnmergedBranches = false;
        viewModel.IncludeUnmergedBranches = true;

        _host.Messages.Should().Equal("Delete: Deleting unmerged branches will result in dangling commits. Use with caution!");
    }

    [Test]
    public async Task Refresh_should_list_the_session_refs_after_the_branches_only_when_asked_for()
    {
        Git($"branch merged {_repository.CommitHash}");
        Git($"update-ref refs/agents/a/1 {_repository.CommitHash}");
        Git($"update-ref refs/keep/b {_repository.CommitHash}");
        DeleteUnusedBranchesViewModel viewModel = NewViewModel(includeSessionRefs: false, regex: "^merged$");

        await viewModel.RefreshCommand.ExecuteAsync(null);
        viewModel.Rows.Select(row => row.Name).Should().Equal("merged");

        viewModel.IncludeSessionRefs = true;
        await viewModel.RefreshCommand.ExecuteAsync(null);

        viewModel.Rows.Select(row => (row.Name, row.Branch.IsSessionRef)).Should().Equal(
            ("merged", false), ("refs/agents/a/1", true));
        viewModel.Rows.Should().OnlyContain(row => row.Delete, "their commits are older than 0 days");
        (viewModel.StatusText, viewModel.SelectAll, viewModel.RefreshText).Should().Be(("2/2 branches selected.", true, "Search branches"));
    }

    [Test]
    public async Task Delete_should_warn_about_the_session_refs_then_delete_them_with_the_branches()
    {
        Git($"branch merged {_repository.CommitHash}");
        Git($"update-ref refs/agents/a/1 {_repository.CommitHash}");
        DeleteUnusedBranchesViewModel viewModel = NewViewModel(includeSessionRefs: true);
        await viewModel.RefreshCommand.ExecuteAsync(null);

        await viewModel.DeleteCommand.ExecuteAsync(null);

        _host.Questions.Should().ContainSingle().Which.Should().StartWith("Are you sure to delete 2 selected branches?")
            .And.Contain("1 of them are agentic session refs.");
        _repository.Module.GitExecutable.GetOutput("for-each-ref --format=%(refname)").Should()
            .NotContain("refs/heads/merged").And.NotContain("refs/agents/");
        (viewModel.HasDeletedBranch, _host.RepositoryChanges, viewModel.IsWorking).Should().Be((true, 1, false));
        viewModel.Rows.Should().BeEmpty("the search ran again");
    }

    [Test]
    public async Task Delete_without_a_ticked_row_should_tell_to_tick_one_and_answered_no_should_delete_nothing()
    {
        Git($"branch merged {_repository.CommitHash}");
        DeleteUnusedBranchesViewModel viewModel = NewViewModel();
        await viewModel.RefreshCommand.ExecuteAsync(null);
        viewModel.SelectAll = false;

        await viewModel.DeleteCommand.ExecuteAsync(null);
        _host.Errors.Should().Equal("Delete: Select branches to delete using checkboxes in '' column.");

        viewModel.SelectAll = true;
        _host.Answer = false;
        await viewModel.DeleteCommand.ExecuteAsync(null);

        _repository.Module.GitExecutable.GetOutput("branch --list merged").Should().Contain("merged");
        viewModel.HasDeletedBranch.Should().BeFalse();
    }

    private void Git(string arguments) => _repository.Module.GitExecutable.RunCommand(arguments).Should().BeTrue();

    private DeleteUnusedBranchesViewModel NewViewModel(bool includeUnmerged = false, bool includeSessionRefs = false,
        string? regex = null)
    {
        string current = _repository.Module.GetSelectedBranch();
        DeleteUnusedBranchesFormSettings settings = new(daysOlderThan: 0, current, removeDeleteRemoteBranchesFromFlag: false,
            "origin", userRegexToFilterBranchesFlag: regex is not null, regex ?? "", regexCaseInsensitiveFlag: false,
            regexInvertedFlag: false, includeUnmerged, includeSessionRefs);
        return new DeleteUnusedBranchesViewModel(settings, _repository.Module.GitExecutable, () => current,
            () => SessionRefsFilters, _host);
    }

    private sealed class RecordingHost : IDeleteUnusedBranchesHost
    {
        public List<string> Messages { get; } = [];

        public List<string> Errors { get; } = [];

        public List<string> Questions { get; } = [];

        public bool Answer { get; set; } = true;

        public int RepositoryChanges { get; private set; }

        public void ShowMessage(string text, string caption, bool error) => (error ? Errors : Messages).Add($"{caption}: {text}");

        public bool Confirm(string text, string caption)
        {
            Questions.Add(text);
            return Answer;
        }

        public void ShowError(string text, string caption) => Errors.Add($"{caption}: {text}");

        public void Close()
        {
        }

        public void OpenPluginSettings()
        {
        }

        public void NotifyRepositoryChanged() => RepositoryChanges++;
    }
}
