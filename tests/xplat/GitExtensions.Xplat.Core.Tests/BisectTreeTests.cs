using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Repository;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

// Upstream's left panel Bisect tree (750cf7349): BisectTree and BisectNode.
internal sealed class BisectTreeTests
{
    private const string Good = "0123456789abcdef0123456789abcdef01234567";
    private const string Bad = "89abcdef0123456789abcdef0123456789abcdef";
    private const string Skip = "fedcba9876543210fedcba9876543210fedcba98";

    [Test]
    public void Parse_should_order_the_bad_ref_first_then_the_good_ones_then_the_others()
    {
        IReadOnlyList<BisectRef> refs = BisectRef.Parse(
            $"{Good}\trefs/bisect/good-{Good}\n{Skip}\trefs/bisect/skip-{Skip}\n{Bad}\trefs/bisect/bad\n"
            + $"{new string('0', 40)}\trefs/bisect/good-zero\n");

        refs.Select(bisect => (bisect.Display, bisect.Image)).Should().Equal(
            ("bad", "BisectBad"), ($"good-{Good[..8]}", "BisectGood"), ($"skip-{Skip[..8]}", "BisectSkip"));
        refs[1].CompleteName.Should().Be($"refs/bisect/good-{Good}");
    }

    [Test]
    public void Build_should_show_the_bisect_tree_first_only_while_there_are_bisect_refs()
    {
        IReadOnlyList<BisectRef> refs = BisectRef.Parse($"{Bad}\trefs/bisect/bad\n{Good}\trefs/bisect/good-{Good}\n");

        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(Objects(refs), RepoObjectsTree.Roots, text => text);

        roots[0].Should().Match<RepoObjectNode>(root => root.Kind == RepoObjectKind.BisectRoot && root.IsRoot && root.IsExpanded);
        roots[0].Children.Select(node => (node.Text, node.Image, node.ToolTip)).Should().Equal(
            ("bad", "BisectBad", "refs/bisect/bad"), ($"good-{Good[..8]}", "BisectGood", $"refs/bisect/good-{Good}"));
        RepoObjectsTree.RevisionOf(roots[0].Children[0]).Should().Be(Bad);
        roots.Skip(1).Select(root => root.Kind).Should().Equal(RepoObjectsTree.Roots);
        RepoObjectsTree.Build(Objects([]), RepoObjectsTree.Roots, text => text).Should()
            .NotContain(root => root.Kind == RepoObjectKind.BisectRoot);
    }

    [Test]
    public void A_bisect_ref_whose_commit_the_grid_does_not_show_should_be_hidden()
    {
        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(
            Objects(BisectRef.Parse($"{Bad}\trefs/bisect/bad\n{Good}\trefs/bisect/good-{Good}\n")), RepoObjectsTree.Roots,
            text => text);

        RepoObjectsTree.ShowHidden(roots, [new CommitRow(Bad, Bad[..8], "s", "a", "d", [])], text => text);

        roots[0].Children.Select(node => (node.IsHidden, node.Image)).Should().Equal((false, "BisectBad"), (true, "EyeClosed"));
    }

    [Test]
    public void The_bisect_tree_should_not_move_and_no_tree_should_move_above_it()
    {
        IReadOnlyList<RepoObjectNode> roots = RepoObjectsTree.Build(Objects(BisectRef.Parse($"{Bad}\trefs/bisect/bad\n")),
            RepoObjectsTree.Roots, text => text);
        RepoObjectMenuViewModel menu = new(text => text, _ => false);

        menu.Refresh(Input(roots, roots[0]));
        (menu.MoveUp.IsVisible, menu.MoveDown.IsVisible).Should().Be((false, false));
        menu.Refresh(Input(roots, roots[1]));
        (menu.MoveUp.IsVisible, menu.MoveUp.IsEnabled, menu.MoveDown.IsEnabled).Should().Be((true, false, true));
    }

    private static RepoObjects Objects(IReadOnlyList<BisectRef> bisectRefs)
        => new([], [], [], [], null, [], new Dictionary<string, string>(), new Dictionary<string, string>(), "/work/repo",
            BisectRefs: bisectRefs);

    private static RepoObjectMenuInput Input(IReadOnlyList<RepoObjectNode> roots, RepoObjectNode node)
        => new(roots, node, IsOpen: true, SelectedRevisionCount: 1, RemoteCount: 0, HasRemoteWebUrl: false,
            IsBareRepository: false);
}
