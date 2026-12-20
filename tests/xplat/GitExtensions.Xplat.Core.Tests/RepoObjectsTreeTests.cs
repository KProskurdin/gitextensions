using AwesomeAssertions;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Repository;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class RepoObjectsTreeTests
{
    private const string RepositoryPath = "/work/repo";

    [Test]
    public void Build_should_show_the_trees_in_the_given_order_with_upstreams_root_images()
    {
        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(Objects(), RepoObjectsTree.Roots, text => text);

        roots.Select(root => (root.Text, root.Image, root.IsExpanded)).Should().Equal(
            ("Branches", "BranchLocalRoot", true),
            ("Remotes", "BranchRemoteRoot", true),
            ("Worktrees", "WorkTree", true),
            ("Tags", "TagHorizontal", false),
            ("Submodules", "FolderSubmodule", true),
            ("Stashes", "Stash", false));
        RepoObjectsTree.Build(Objects(), [RepoObjectKind.StashesRoot, RepoObjectKind.BranchesRoot], text => $"<{text}>")
            .Select(root => root.Text).Should().Equal("<Stashes>", "<Branches>");
    }

    [Test]
    public void Build_should_show_branches_with_their_images_ahead_behind_and_the_current_one_bold()
    {
        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(Objects(), RepoObjectsTree.Roots, text => text);

        RepoObjectNode branches = roots[0];
        branches.Children.Select(node => (node.Kind, node.Text, node.Image, node.IsBold)).Should().Equal(
            (RepoObjectKind.LocalBranch, "main (1↑)", "BranchLocal", true),
            (RepoObjectKind.Folder, "feature", "BranchFolder", false));
        branches.Children[1].Item.Should().Be("feature");
        branches.Children[1].Children.Single().Branch!.Name.Should().Be("feature/x");

        RepoObjectNode remotes = roots[1];
        remotes.Children.Select(node => (node.Kind, node.Text, node.Image)).Should().Equal(
            (RepoObjectKind.Remote, "origin", "GitHub"),
            (RepoObjectKind.Remote, "upstream", "Remote"));
        remotes.Children[0].ToolTip.Should().Be("https://github.com/me/repo.git");
        remotes.Children[0].Children.Single().Should().Match<RepoObjectNode>(node =>
            node.Kind == RepoObjectKind.RemoteBranch && node.Text == "main (1↓)" && node.Image == "BranchRemote");
        remotes.Children[1].Children.Should().BeEmpty("a remote without branches is listed too, as upstream's");
    }

    [Test]
    public void Build_should_list_inactive_remotes_last_in_upstreams_inactive_folder()
    {
        RepoObjects objects = Objects() with
        {
            InactiveRemotes = ["old"],
            RemoteUrls = new Dictionary<string, string> { ["origin"] = "https://github.com/me/repo.git", ["old"] = "/srv/old.git" },
        };

        RepoObjectNode remotes = RepoObjectsTree.Build(objects, RepoObjectsTree.Roots, text => $"<{text}>")[1];

        RepoObjectNode folder = remotes.Children[^1];
        (folder.Kind, folder.Text, folder.Image, folder.IsExpanded).Should()
            .Be((RepoObjectKind.InactiveRemotes, "<[ Inactive ]>", "EyeClosed", false));
        folder.Children.Single().Should().Match<RepoObjectNode>(node =>
            node.Kind == RepoObjectKind.Remote && node.Text == "old" && node.IsInactive && node.ToolTip == "/srv/old.git");
        remotes.Children.Where(node => node.Kind == RepoObjectKind.Remote).Should().OnlyContain(node => !node.IsInactive);
    }

    [Test]
    public void Build_should_list_worktrees_tags_in_folders_submodules_and_stashes()
    {
        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(Objects(), RepoObjectsTree.Roots, text => text);

        roots[2].Children.Select(node => (node.Text, node.IsBold)).Should().Equal(("repo", true), ("other", false), ("gone", false));
        roots[3].Children.Select(node => (node.Kind, node.Text)).Should().Equal(
            (RepoObjectKind.Tag, "v1"), (RepoObjectKind.Folder, "release"));
        roots[3].Children[1].Children.Single().Item.Should().Be("release/2.0");
        roots[4].Children.Single().Text.Should().Be("repo (main)", "upstream's submodule tree starts at the top project");
        roots[5].Children.Single().Text.Should().Be("@{0}: WIP on main");
    }

    [Test]
    public void Build_should_show_a_worktrees_state_in_its_image_color_and_tooltip()
    {
        WorktreeInfo gone = new("/work/gone", "gone", IsMain: false, IsDeleted: true, Branch: "old", Sha1: "0123456789abcdef");
        RepoObjects objects = Objects() with
        {
            Worktrees =
            [
                new WorktreeInfo(RepositoryPath, "repo", IsMain: true, IsDeleted: false, Branch: "main"),
                gone with { IsPrunable = true, PrunableReason = "gitdir file points to non-existent location" },
                gone with { Path = "/media/usb", IsLocked = true, LockReason = "on a removable drive" },
                new WorktreeInfo("/work/locked", "locked", IsMain: false, IsDeleted: false, GitWorktreeHeadType.Detached,
                    Sha1: "0123456789abcdef") { IsLocked = true },
            ],
        };

        List<RepoObjectNode> worktrees = RepoObjectsTree.Build(objects, RepoObjectsTree.Roots, text => $"<{text}>")[2].Children;

        worktrees.Select(node => (node.Image, node.IsDimmed)).Should().Equal(
            ("WorkTree", false), ("DeleteFile", true), ("Lock", true), ("Lock", false));
        worktrees.Select(node => node.ToolTip).Should().Equal(
            $"{RepositoryPath} (current)\nBranch: main",
            "/work/gone (deleted)\nBranch: old\nHEAD: 0123456\n<Prunable: gitdir file points to non-existent location>",
            "/media/usb (deleted)\nBranch: old\nHEAD: 0123456\n<Locked: on a removable drive>",
            "/work/locked\nBranch: detached at 0123456\nHEAD: 0123456\n<Locked>");
    }

    [Test]
    public void Build_should_mark_a_branch_checked_out_in_another_worktree_as_upstreams_badge_and_tooltip()
    {
        RepoObjects objects = Objects() with
        {
            Worktrees =
            [
                new WorktreeInfo(RepositoryPath, "repo", IsMain: true, IsDeleted: false, Branch: "main"),
                new WorktreeInfo("/work/x", "x", IsMain: false, IsDeleted: false, Branch: "feature/x"),
            ],
        };

        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(objects, RepoObjectsTree.Roots, text => $"<{text}>");

        RepoObjectNode main = Branch(roots, "main");
        RepoObjectNode x = Branch(roots, "feature/x");
        (x.IsInOtherWorktree, x.Image, x.ToolTip).Should().Be((true, "BranchLocalWorktree", "<Checked out in worktree /work/x>"));
        (main.Worktree?.Path, main.IsInOtherWorktree, main.Image).Should()
            .Be((RepositoryPath, false, "BranchLocal"), "the current branch is bold instead");

        RepoObjectsTree.ShowMerged(roots, ["refs/heads/feature/x"], selected: null, text => text);

        (x.Image, x.ToolTip).Should().Be(("BranchLocalMergedWorktree",
            "'x' is contained in the currently selected commit\n<Checked out in worktree /work/x>"));

        RepoObjectNode worktree = roots[2].Children[1];
        RepoObjectsTree.Counterpart(roots, x).Should().BeSameAs(worktree);
        RepoObjectsTree.Counterpart(roots, worktree).Should().BeSameAs(x);
        RepoObjectsTree.Counterpart(roots, roots[2].Children[0]).Should().BeSameAs(main);
    }

    [Test]
    public void Build_should_mark_no_branch_while_the_worktrees_tree_is_hidden()
    {
        RepoObjects objects = Objects() with
        {
            Worktrees = [new WorktreeInfo("/work/x", "x", IsMain: false, IsDeleted: false, Branch: "feature/x")],
        };

        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(objects, [RepoObjectKind.BranchesRoot], text => text);

        RepoObjectNode x = Branch(roots, "feature/x");
        (x.Worktree, x.Image).Should().Be((null, "BranchLocal"));
        RepoObjectsTree.Counterpart(roots, x).Should().BeNull();
    }

    [Test]
    public void Build_should_put_the_worktrees_in_their_folders_compacting_chains_as_upstream()
    {
        RepoObjects objects = Objects() with
        {
            Worktrees =
            [
                new WorktreeInfo(RepositoryPath, "repo", IsMain: true, IsDeleted: false),
                LinkedWorktree("/work/repo.worktrees/x/y", ["x"]),
                LinkedWorktree("/work/repo.worktrees/x/y/z/w", ["x", "y", "z"]),
                LinkedWorktree("/work/repo.worktrees/a/b/c/one", ["a", "b", "c"]),
                LinkedWorktree("/work/repo.worktrees/plain", []),
            ],
        };

        RepoObjectNode worktrees = RepoObjectsTree.Build(objects, RepoObjectsTree.Roots, text => text)[2];

        Dump(worktrees).Should().Equal(
            "repo", "x/", "  y", "  y/z/", "    w", "a/b/c/", "  one", "plain");
        RepoObjectNode chain = worktrees.Children[2];
        string chainDirectory = Path.GetDirectoryName("/work/repo.worktrees/a/b/c/one")!;
        (chain.Image, chain.Key, chain.IsExpanded).Should().Be(("BranchFolder", $"{worktrees.Key}/{chainDirectory}/", false));
        chain.Item.Should().Be(new WorktreeFolderInfo("a/b/c", chainDirectory));
        worktrees.Children[1].Children[1].Item.Should()
            .Be(new WorktreeFolderInfo("x/y/z", Path.GetDirectoryName("/work/repo.worktrees/x/y/z/w")!));
    }

    [Test]
    public void Build_should_expand_the_folders_of_the_current_worktree()
    {
        RepoObjects objects = Objects() with
        {
            RepositoryPath = "/work/repo.worktrees/a/b/c/one",
            Worktrees =
            [
                new WorktreeInfo(RepositoryPath, "repo", IsMain: true, IsDeleted: false),
                LinkedWorktree("/work/repo.worktrees/a/b/c/one", ["a", "b", "c"]),
                LinkedWorktree("/work/repo.worktrees/d/two", ["d"]),
            ],
        };

        RepoObjectNode worktrees = RepoObjectsTree.Build(objects, RepoObjectsTree.Roots, text => text)[2];

        worktrees.Children.Skip(1).Select(folder => (folder.Text, folder.IsExpanded)).Should().Equal(("a/b/c", true), ("d", false));
        worktrees.Children[1].Children.Single().IsBold.Should().BeTrue();
    }

    [Test]
    public void KeepExpansion_should_keep_a_worktree_folder_split_out_of_an_expanded_chain_expanded()
    {
        RepoObjects before = Objects() with
        {
            Worktrees =
            [
                new WorktreeInfo(RepositoryPath, "repo", IsMain: true, IsDeleted: false),
                LinkedWorktree("/work/repo.worktrees/a/b/one", ["a", "b"]),
                LinkedWorktree("/work/repo.worktrees/d/two", ["d"]),
            ],
        };
        IReadOnlyList<RepoObjectNode> previous = RepoObjectsTree.Build(before, RepoObjectsTree.Roots, text => text);
        previous[2].Children[1].IsExpanded = true;
        RepoObjects after = before with
        {
            Worktrees = [.. before.Worktrees, LinkedWorktree("/work/repo.worktrees/a/three", ["a"]),
                LinkedWorktree("/work/repo.worktrees/e/four", ["e"])],
        };

        IReadOnlyList<RepoObjectNode> next = RepoObjectsTree.Build(after, RepoObjectsTree.Roots, text => text);
        RepoObjectsTree.KeepExpansion(previous, next);

        Dump(next[2]).Should().Equal("repo", "a/", "  b/", "    one", "  three", "d/", "  two", "e/", "  four");
        next[2].Children.Skip(1).Select(folder => (folder.Text, folder.IsExpanded)).Should().Equal(
            ("a", true), ("d", false), ("e", false));
        next[2].Children[1].Children[0].IsExpanded.Should().BeTrue("the expanded chain held it");
    }

    [Test]
    public void Build_should_put_the_submodules_below_the_top_project_in_folders_compacting_single_folder_chains()
    {
        SubmoduleStructure structure = new(new SubmoduleProject("repo (main)", "/work/repo/", IsCurrent: true, "", "/work/repo/"),
            [
                Submodule("deep/a/b/c (main)", "/work/repo/deep/a/b/c/", "deep/a/b/c", "/work/repo/"),
                Submodule("docs (no branch)", "/work/repo/docs/", "docs", "/work/repo/") with
                {
                    Status = SubmoduleStatus.FastForward, AddedAndRemoved = " (+2)",
                    ToolTip = "Submodule docs",
                },
                Submodule("ext/lib (main)", "/work/repo/ext/lib/", "ext/lib", "/work/repo/"),
                Submodule("ext/lib/inner (main)", "/work/repo/ext/lib/inner/", "inner", "/work/repo/ext/lib/"),
            ],
            IsBareRepository: false);

        RepoObjectNode top = RepoObjectsTree.Build(Objects() with { Submodules = structure }, [RepoObjectKind.SubmodulesRoot],
            text => text)[0].Children.Single();

        (top.Kind, top.Text, top.IsBold, top.Image).Should().Be((RepoObjectKind.Submodule, "repo (main)", true, "FolderSubmodule"));
        top.Children.Select(node => (node.Kind, node.Text, node.IsItalic)).Should().Equal(
            (RepoObjectKind.SubmoduleFolder, "deep/a/b", true),
            (RepoObjectKind.Submodule, "docs (no branch) (+2)", false),
            (RepoObjectKind.SubmoduleFolder, "ext", true));
        top.Children[0].Children.Single().Text.Should().Be("c (main)");
        (top.Children[1].Image, top.Children[1].ToolTip).Should().Be(("SubmoduleRevisionUp", "Submodule docs"));
        RepoObjectNode lib = top.Children[2].Children.Single();
        lib.Text.Should().Be("lib (main)", "a folder whose only child is a submodule is not compacted");
        lib.Children.Single().Text.Should().Be("inner (main)", "a submodule's own submodules are below it");
        top.Descendants().Should().OnlyContain(node => node.IsExpanded, "upstream expands the whole tree on its first fill");
        top.Descendants().Select(node => node.Key).Should().OnlyHaveUniqueItems();
    }

    [Test]
    public void RevisionOf_should_go_to_the_related_branch_with_upstreams_Alt()
    {
        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(Objects() with
        {
            RelatedBranches = new Dictionary<string, string>
            {
                ["main"] = "refs/remotes/origin/main", ["origin/main"] = "refs/heads/main",
            },
        }, RepoObjectsTree.Roots, text => text);
        RepoObjectNode main = BranchNode(roots, "main");
        RepoObjectNode remote = BranchNode(roots, "origin/main");

        (RepoObjectsTree.RevisionOf(main), RepoObjectsTree.RevisionOf(main, relatedBranch: true))
            .Should().Be(("main", "refs/remotes/origin/main"));
        RepoObjectsTree.RevisionOf(remote, relatedBranch: true).Should().Be("refs/heads/main");
        RepoObjectsTree.RevisionOf(BranchNode(roots, "feature/x"), relatedBranch: true)
            .Should().Be("feature/x", "a branch without upstream's ahead and behind data has no related branch");
    }

    [Test]
    public void SubmoduleProject_should_show_upstreams_name_branch_counts_and_status_image()
    {
        SubmoduleProject project = Submodule("Externals/conemu-inside (no branch)", "/r/Externals/conemu-inside/",
            "Externals/conemu-inside", "/r/");

        (project.Name, project.DisplayText, project.Image).Should().Be(("conemu-inside", "conemu-inside (no branch)", "FolderSubmodule"));
        (project with { Status = SubmoduleStatus.Rewind, IsDirty = true }).Image
            .Should().Be("SubmoduleRevisionDownDirty");
        (project with { Status = SubmoduleStatus.Unknown, IsDirty = true }).Image
            .Should().Be("SubmoduleDirty");
        (project with { Status = SubmoduleStatus.Modified }).Image
            .Should().Be("FileStatusModified");
        Submodule("lib", "/r/lib/", "lib", "/r/").DisplayText.Should().Be("lib", "without upstream's ShowRepoCurrentBranch there is no branch");
    }

    [Test]
    public void KeepExpansion_should_carry_the_expanded_state_over_to_the_same_nodes()
    {
        IReadOnlyList<RepoObjectNode> before = RepoObjectsTree.Build(Objects(), RepoObjectsTree.Roots, text => text);
        before[0].IsExpanded = false;
        before[3].IsExpanded = true;
        IReadOnlyList<RepoObjectNode> after = RepoObjectsTree.Build(Objects(), RepoObjectsTree.Roots, text => text);

        RepoObjectsTree.KeepExpansion(before, after);

        after[0].IsExpanded.Should().BeFalse();
        after[3].IsExpanded.Should().BeTrue();
        after[1].IsExpanded.Should().BeTrue();
    }

    [Test]
    public void PathTo_should_list_the_nodes_from_the_root_down_to_the_node()
    {
        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(Objects(), RepoObjectsTree.Roots, text => text);

        RepoObjectsTree.PathTo(roots, BranchNode(roots, "origin/main")).Select(node => node.Name).Should()
            .Equal("Remotes", "origin", "main");
        RepoObjectsTree.PathTo(roots, new RepoObjectNode(RepoObjectKind.Tag, "gone", "TagHorizontal")).Should().BeEmpty();
    }

    [Test]
    public void ShowMerged_should_mark_contained_branches_except_those_at_the_selected_commit()
    {
        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(Objects(), RepoObjectsTree.Roots, text => text);
        CommitRow selected = Row("abc", new RefLabel("main", RefKind.Branch));

        RepoObjectsTree.ShowMerged(roots, ["refs/heads/main", "refs/heads/feature/x", "refs/remotes/origin/main"], selected,
            text => $"<{text}>");

        RepoObjectNode main = BranchNode(roots, "main");
        RepoObjectNode feature = BranchNode(roots, "feature/x");
        RepoObjectNode remote = BranchNode(roots, "origin/main");
        main.IsMerged.Should().BeFalse("upstream leaves out the refs of the selected commit itself");
        main.Image.Should().Be("BranchLocal");
        main.ToolTip.Should().BeNull();
        (feature.IsMerged, feature.Image).Should().Be((true, "BranchLocalMerged"));
        feature.ToolTip.Should().Be("<'{0}' is contained in the currently selected commit>".Replace("{0}", "x"),
            "upstream's text names the node, not the full branch name");
        (remote.IsMerged, remote.Image).Should().Be((true, "BranchRemoteMerged"));

        RepoObjectsTree.ShowMerged(roots, [], selected: null, text => text);

        roots.SelectMany(root => root.Descendants()).Should().OnlyContain(node => !node.IsMerged);
        feature.Image.Should().Be("BranchLocal");
        feature.ToolTip.Should().BeNull();
    }

    [Test]
    public void ShowMerged_should_keep_a_nodes_own_tooltip_once_it_is_no_longer_merged()
    {
        RepoObjectNode node = new(RepoObjectKind.LocalBranch, "x", "BranchLocal", new BranchInfo("x", IsRemote: false, IsCurrent: false))
        {
            ToolTip = "own",
        };
        List<string?> changed = [];
        node.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        RepoObjectsTree.ShowMerged([node], ["refs/heads/x"], selected: null, text => text);
        node.ToolTip.Should().Be("'x' is contained in the currently selected commit");
        RepoObjectsTree.ShowMerged([node], [], selected: null, text => text);

        node.ToolTip.Should().Be("own");
        changed.Should().Contain([nameof(RepoObjectNode.IsMerged), nameof(RepoObjectNode.Image), nameof(RepoObjectNode.ToolTip)]);
    }

    [Test]
    public void ShowHidden_should_hide_the_branches_tags_and_stashes_the_grid_has_not_loaded()
    {
        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(Objects(), RepoObjectsTree.Roots, text => text);
        CommitRow[] loaded =
        [
            Row("abc", new RefLabel("main", RefKind.Branch), new RefLabel("v1", RefKind.Tag)),
            Row("def", new RefLabel("origin/main", RefKind.RemoteBranch)),
            Row("stash") with { ReflogSelector = "refs/stash@{0}" },
        ];

        RepoObjectsTree.ShowHidden(roots, loaded, text => $"<{text}>");

        List<RepoObjectNode> nodes = [.. roots.SelectMany(root => root.Descendants())];
        RepoObjectNode feature = BranchNode(roots, "feature/x");
        RepoObjectNode release = nodes.Single(node => node.Item as string == "release/2.0");
        (feature.IsHidden, feature.Image).Should().Be((true, "EyeClosed"));
        feature.ToolTip.Should().Be("<'{0}' is not currently visible>".Replace("{0}", "feature/x"),
            "upstream's text names the branch's full path");
        (release.IsHidden, release.Image, release.ToolTip).Should().Be((true, "EyeClosed", null));
        BranchNode(roots, "main").IsHidden.Should().BeFalse();
        BranchNode(roots, "origin/main").IsHidden.Should().BeFalse();
        nodes.Single(node => node.Item as string == "v1").Image.Should().Be("TagHorizontal");
        nodes.Single(node => node.Kind == RepoObjectKind.Stash).IsHidden.Should().BeFalse();
        nodes.Where(node => node.Kind is RepoObjectKind.Folder or RepoObjectKind.Worktree or RepoObjectKind.Submodule
                or RepoObjectKind.Remote || node.IsRoot)
            .Should().OnlyContain(node => !node.IsHidden, "upstream checks the nodes with a revision only");

        RepoObjectsTree.ShowHidden(roots, [], text => text);

        nodes.Single(node => node.Kind == RepoObjectKind.Stash).Image.Should().Be("EyeClosed");
        RepoObjectsTree.ShowHidden(roots, [Row("x", new RefLabel("feature/x", RefKind.Branch))], text => text);
        feature.IsHidden.Should().BeFalse();
        feature.Image.Should().Be("BranchLocal");
        feature.ToolTip.Should().BeNull();
    }

    [Test]
    public void ShowHidden_should_win_over_the_merged_image_and_tooltip()
    {
        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(Objects(), RepoObjectsTree.Roots, text => text);
        RepoObjectNode feature = BranchNode(roots, "feature/x");
        RepoObjectsTree.ShowMerged(roots, ["refs/heads/feature/x"], selected: null, text => text);

        RepoObjectsTree.ShowHidden(roots, [], text => text);

        (feature.IsMerged, feature.Image, feature.ToolTip).Should()
            .Be((true, "EyeClosed", "'feature/x' is not currently visible"), "as upstream's BaseBranchLeafNode.ApplyStyle");
    }

    [Test]
    public void MergedBranchesCommit_should_ask_about_the_latest_selected_commit_and_head_for_an_artificial_one()
    {
        RepoObjectsTree.MergedBranchesCommit([]).Should().BeNull();
        RepoObjectsTree.MergedBranchesCommit([Row("abc"), Row("def")]).Should().Be("abc");
        RepoObjectsTree.MergedBranchesCommit([Row(ArtificialCommits.WorkTreeHash)]).Should().Be("HEAD");
        RepoObjectsTree.MergedBranchesCommit([Row(ArtificialCommits.IndexHash)]).Should().Be("HEAD");
    }

    [Test]
    public void KeepsMerged_should_be_true_only_when_the_grid_followed_the_trees_branch_or_tag()
    {
        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(Objects(), RepoObjectsTree.Roots, text => text);
        RepoObjectNode main = BranchNode(roots, "main");
        RepoObjectNode tag = roots.SelectMany(root => root.Descendants()).Single(node => node.Item as string == "v1");
        CommitRow atMain = Row("abc", new RefLabel("main", RefKind.Branch), new RefLabel("v1", RefKind.Tag));

        RepoObjectsTree.KeepsMerged([], node: null).Should().BeTrue();
        RepoObjectsTree.KeepsMerged([atMain], main).Should().BeTrue();
        RepoObjectsTree.KeepsMerged([atMain], tag).Should().BeTrue();

        RepoObjectsTree.KeepsMerged([], main).Should().BeFalse("upstream clears the merged branches then");
        RepoObjectsTree.KeepsMerged([atMain], node: null).Should().BeFalse();
        RepoObjectsTree.KeepsMerged([atMain, Row("def")], main).Should().BeFalse();
        RepoObjectsTree.KeepsMerged([Row("def")], main).Should().BeFalse();
        RepoObjectsTree.KeepsMerged([Row("abc", new RefLabel("main", RefKind.RemoteBranch))], main).Should()
            .BeFalse("a remote branch of the same name is another ref");
        RepoObjectsTree.KeepsMerged([atMain], roots[0]).Should().BeFalse("upstream compares the commits of branches and tags only");
    }

    private static CommitRow Row(string hash, params RefLabel[] labels)
        => new(hash, hash, "subject", "author", "date", Labels: labels);

    private static RepoObjectNode BranchNode(IReadOnlyList<RepoObjectNode> roots, string name)
        => roots.SelectMany(root => root.Descendants()).Single(node => node.Branch?.Name == name);

    // The tree below a node as upstream's tests dump it: two spaces a level, a folder with a "/".
    private static IEnumerable<string> Dump(RepoObjectNode node, string indent = "")
        => node.Children.SelectMany(child => Dump(child, indent + "  ")
            .Prepend($"{indent}{child.Text}{(child.Kind == RepoObjectKind.WorktreeFolder ? "/" : "")}"));

    private static WorktreeInfo LinkedWorktree(string path, string[] folders)
        => new(path, Path.GetFileName(path), IsMain: false, IsDeleted: false)
        {
            TreeText = Path.GetFileName(path), TreeFolders = folders,
        };

    private static RepoObjectNode Branch(IReadOnlyList<RepoObjectNode> roots, string name)
        => roots[0].Descendants().Single(node => node.Branch?.Name == name);

    private static SubmoduleProject Submodule(string text, string path, string localPath, string superPath)
        => new(text, path, IsCurrent: false, localPath, superPath);

    private static RepoObjects Objects() => new(
        [
            new BranchInfo("main", IsRemote: false, IsCurrent: true),
            new BranchInfo("feature/x", IsRemote: false, IsCurrent: false),
            new BranchInfo("origin/main", IsRemote: true, IsCurrent: false),
        ],
        ["origin", "upstream"],
        ["v1", "release/2.0"],
        [new StashInfo("stash@{0}", "WIP on main")],
        new SubmoduleStructure(new SubmoduleProject("repo (main)", "/work/repo/", IsCurrent: true, "", "/work/repo/"), [],
            IsBareRepository: false),
        [
            new WorktreeInfo(RepositoryPath, "repo", IsMain: true, IsDeleted: false),
            new WorktreeInfo("/work/other", "other", IsMain: false, IsDeleted: false),
            new WorktreeInfo("/work/gone", "gone", IsMain: false, IsDeleted: true),
        ],
        new Dictionary<string, string> { ["main"] = "1↑", ["origin/main"] = "1↓" },
        new Dictionary<string, string> { ["origin"] = "https://github.com/me/repo.git", ["upstream"] = "/srv/repo.git" },
        RepositoryPath);
}
