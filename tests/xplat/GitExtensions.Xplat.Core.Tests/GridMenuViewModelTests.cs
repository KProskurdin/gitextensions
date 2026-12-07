using AwesomeAssertions;
using GitExtensions.Xplat.Core.CommitHistory;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class GridMenuViewModelTests
{
    private const string Hash = "1234567812345678123456781234567812345678";

    private static readonly GridRefMenus _noRefs = new([], [], [], RebaseOnTopOf: null, [], [], [], [], IsHeadOfCurrentBranch: false);

    [Test]
    public void The_compare_items_and_select_in_left_panel_should_follow_the_selection()
    {
        GridMenuViewModel viewModel = new();
        GridMenuRef tag = new("v1", IsRemote: false);

        viewModel.Refresh(Row(Hash), _noRefs with { SelectInLeftPanel = [tag] }, editorAvailable: true,
            hasBuildReport: false, hasPullRequest: false,
            new GridCompareState(HasCurrentBranch: true, HasFirstAndSelected: false, HasBase: true));

        viewModel.SingleSelectInLeftPanel.Should().Be(tag);
        viewModel.CanCompareToWorkingDirectory.Should().BeTrue();
        viewModel.CanCompareWithCurrentBranch.Should().BeTrue();
        viewModel.CanCompareSelectedCommits.Should().BeFalse();
        viewModel.CanCompareToBase.Should().BeTrue();

        viewModel.Refresh(Row(ArtificialCommits.WorkTreeHash), _noRefs with { SelectInLeftPanel = [tag, tag] },
            editorAvailable: true, hasBuildReport: false, hasPullRequest: false);

        viewModel.SingleSelectInLeftPanel.Should().BeNull("several refs are a submenu");
        viewModel.CanCompareToWorkingDirectory.Should().BeFalse("the working directory is not compared to itself");
        viewModel.CanCompareToBase.Should().BeFalse();

        viewModel.BaseSelected();
        viewModel.CanCompareToBase.Should().BeTrue();
    }

    [Test]
    public void A_commit_should_offer_its_actions_and_hide_the_working_directorys()
    {
        GridMenuViewModel viewModel = new(supportsAmend: () => true);
        List<string?> changed = [];
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        viewModel.Refresh(Row(Hash), _noRefs, editorAvailable: true, hasBuildReport: false, hasPullRequest: false);

        changed.Should().Equal(string.Empty);
        viewModel.IsCommitItemVisible.Should().BeTrue();
        viewModel.IsArtificialItemVisible.Should().BeFalse();
        viewModel.IsStashItemVisible.Should().BeFalse();
        viewModel.IsAmendVisible.Should().BeTrue();
        viewModel.IsCheckoutBranchVisible.Should().BeFalse("no branch points at the commit");
        viewModel.CanRebaseOn.Should().BeFalse();
        viewModel.IsBuildReportVisible.Should().BeFalse();
    }

    [Test]
    public void The_working_directory_row_should_offer_only_its_reset_and_commit()
    {
        GridMenuViewModel viewModel = new();

        viewModel.Refresh(Row(ArtificialCommits.WorkTreeHash), _noRefs with
        {
            Checkout = [new GridMenuRef("main", IsRemote: false)],
        }, editorAvailable: true, hasBuildReport: false, hasPullRequest: false);

        viewModel.IsArtificial.Should().BeTrue();
        viewModel.IsArtificialItemVisible.Should().BeTrue();
        viewModel.IsCommitItemVisible.Should().BeFalse();
        viewModel.IsCheckoutBranchVisible.Should().BeFalse("upstream offers no commit actions on an artificial row");
        viewModel.IsAmendVisible.Should().BeFalse();
    }

    // Upstream's bareRepositoryOrArtificial: a bare repository hides what needs a working tree, the rest stays.
    [Test]
    public void A_commit_of_a_bare_repository_should_hide_the_actions_that_need_a_working_tree()
    {
        GridMenuViewModel viewModel = new(supportsAmend: () => true);
        GridMenuRef main = new("main", IsRemote: false);

        viewModel.Refresh(Row(Hash), _noRefs with
        {
            Checkout = [main], Merge = [main], Push = [main], Delete = [main], DeleteTags = [main],
        }, editorAvailable: true, hasBuildReport: false, hasPullRequest: false, bareRepository: true);

        viewModel.IsCommitItemVisible.Should().BeTrue("copy and create a tag here still apply");
        viewModel.IsWorkTreeCommitItemVisible.Should().BeFalse();
        viewModel.IsCheckoutBranchVisible.Should().BeFalse();
        viewModel.IsMergeBranchVisible.Should().BeFalse();
        viewModel.IsPushBranchVisible.Should().BeFalse();
        viewModel.CanDeleteBranch.Should().BeFalse();
        viewModel.IsDeleteBranchVisible.Should().BeFalse();
        viewModel.IsAmendVisible.Should().BeFalse();
        viewModel.IsDeleteTagVisible.Should().BeTrue();

        viewModel.Refresh(Row(Hash), _noRefs with { Checkout = [main] }, editorAvailable: true, hasBuildReport: false,
            hasPullRequest: false);

        viewModel.IsWorkTreeCommitItemVisible.Should().BeTrue();
        viewModel.IsCheckoutBranchVisible.Should().BeTrue();
    }

    [Test]
    public void The_ref_submenus_should_show_when_they_have_refs_and_separators_alone_do_not_count()
    {
        GridMenuViewModel viewModel = new();

        viewModel.Refresh(Row(Hash), _noRefs with
        {
            Checkout = [null, new GridMenuRef("feature", IsRemote: false)],
            Push = [new GridMenuRef("feature", IsRemote: false)],
            Delete = [null],
            RebaseOnTopOf = "feature",
            IsHeadOfCurrentBranch = true,
        }, editorAvailable: false, hasBuildReport: true, hasPullRequest: true);

        viewModel.IsCheckoutBranchVisible.Should().BeTrue();
        viewModel.IsPushBranchVisible.Should().BeTrue();
        viewModel.IsMergeBranchVisible.Should().BeFalse();
        viewModel.IsDeleteBranchVisible.Should().BeTrue("upstream shows delete, disabled, on the current branch's head");
        viewModel.CanDeleteBranch.Should().BeFalse();
        viewModel.CanRebaseOn.Should().BeTrue();
        viewModel.CanRebaseInteractive.Should().BeFalse("an interactive rebase needs an editor");
        viewModel.IsBuildReportVisible.Should().BeTrue();
        viewModel.IsPullRequestVisible.Should().BeTrue();
    }

    [Test]
    public void A_stash_row_should_offer_the_stash_items_and_amend_only_where_git_can()
    {
        GridMenuViewModel viewModel = new(supportsAmend: () => false);

        viewModel.Refresh(Row(Hash) with { ReflogSelector = "refs/stash@{0}" }, _noRefs, editorAvailable: true,
            hasBuildReport: false, hasPullRequest: false);

        viewModel.IsStashItemVisible.Should().BeTrue();
        viewModel.IsAmendVisible.Should().BeFalse();
    }

    private static CommitRow Row(string hash) => new(hash, hash[..8], "subject", "Ann", "2026-11-15");
}
