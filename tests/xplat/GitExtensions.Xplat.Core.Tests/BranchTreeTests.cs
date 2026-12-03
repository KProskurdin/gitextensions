using AwesomeAssertions;
using GitExtensions.Xplat.Core.Repository;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class BranchTreeTests
{
    [Test]
    public void Build_should_group_local_branches_in_folders_and_remote_branches_by_remote()
    {
        IReadOnlyList<BranchTreeNode> roots = BranchTree.Build(
        [
            new BranchInfo("main", IsRemote: false, IsCurrent: true),
            new BranchInfo("feature/login", IsRemote: false, IsCurrent: false),
            new BranchInfo("feature/ui/menu", IsRemote: false, IsCurrent: false),
            new BranchInfo("origin/main", IsRemote: true, IsCurrent: false),
            new BranchInfo("origin/feature/login", IsRemote: true, IsCurrent: false),
            new BranchInfo("fork/main", IsRemote: true, IsCurrent: false),
        ]);

        roots.Select(root => root.Name).Should().Equal("Branches", "Remotes");
        BranchTreeNode local = roots[0];
        local.Children.Select(node => node.Display).Should().Equal("* main", "feature (2)");
        local.Children[1].Children.Select(node => node.Name).Should().Equal("login", "ui");
        local.Children[1].Children[0].Branch!.Name.Should().Be("feature/login");
        // As upstream's RemoteBranchTree: remotes by name.
        roots[1].Children.Select(node => node.Display).Should().Equal("fork (1)", "origin (2)");
        roots[1].Children[1].Children[1].Children.Single().Branch!.Name.Should().Be("origin/feature/login");
    }

    [Test]
    public void Build_should_leave_out_the_remote_group_when_there_are_no_remote_branches()
    {
        BranchTree.Build([new BranchInfo("main", IsRemote: false, IsCurrent: true)])
            .Should().ContainSingle().Which.Name.Should().Be("Branches");
    }

    [Test]
    public void Build_should_expand_the_folder_of_the_checked_out_branch()
    {
        IReadOnlyList<BranchTreeNode> roots = BranchTree.Build(
        [
            new BranchInfo("origin/team/x", IsRemote: true, IsCurrent: false),
            new BranchInfo("team/x", IsRemote: false, IsCurrent: true),
        ]);

        roots[0].Children.Single().IsExpanded.Should().BeTrue();
        roots[1].Children.Single().Children.Single().IsExpanded.Should().BeFalse("remote folders start collapsed");
        roots[0].Descendants().Count(node => node.Branch is not null).Should().Be(1);
    }

    [Test]
    public void Build_should_collapse_the_other_folders_and_the_remotes_as_upstreams_first_fill()
    {
        IReadOnlyList<BranchTreeNode> roots = BranchTree.Build(
        [
            new BranchInfo("origin/main", IsRemote: true, IsCurrent: false),
            new BranchInfo("feature/a/x", IsRemote: false, IsCurrent: false),
            new BranchInfo("main", IsRemote: false, IsCurrent: true),
        ]);

        (roots[0].IsExpanded, roots[1].IsExpanded).Should().Be((true, true));
        roots[0].Descendants().Skip(1).Where(node => node.Branch is null).Should().OnlyContain(folder => !folder.IsExpanded);
        roots[1].Children.Single().IsExpanded.Should().BeFalse("upstream expands only the remotes root");
    }
}
