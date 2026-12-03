using AwesomeAssertions;
using GitExtensions.Xplat.Core.CommitHistory;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class GridLabelsTests
{
    private static readonly GridViewOptions _all = new();

    [Test]
    public void Layout_should_leave_out_HEAD_and_sort_current_local_remote_then_tags()
    {
        IReadOnlyList<GridLabel> layout = GridLabels.Layout(
        [
            new RefLabel("HEAD", RefKind.Head),
            new RefLabel("v1", RefKind.Tag),
            new RefLabel("upstream/x", RefKind.RemoteBranch) { Remote = "upstream" },
            new RefLabel("b", RefKind.Branch),
            new RefLabel("main", RefKind.Branch) { IsCurrent = true },
        ], _all);

        layout.Select(label => (label.Text, label.Shape, label.IsCurrent)).Should().Equal(
            ("main", GridLabelShape.Rect, true),
            ("b", GridLabelShape.Rect, false),
            ("upstream/x", GridLabelShape.Rect, false),
            ("v1", GridLabelShape.PointLeft, false));
    }

    [Test]
    public void Layout_should_pair_a_branch_with_the_remote_branch_it_tracks_on_the_same_commit()
    {
        IReadOnlyList<GridLabel> layout = GridLabels.Layout(
        [
            new RefLabel("origin/main", RefKind.RemoteBranch) { Remote = "origin" },
            new RefLabel("main", RefKind.Branch) { IsCurrent = true, Upstream = "origin/main", AheadBehind = "↓↑" },
        ], _all);

        GridLabel pair = layout.Should().ContainSingle().Which;
        pair.Shape.Should().Be(GridLabelShape.PointRight);
        pair.Nestled!.Should().Match<GridLabel>(remote =>
            remote.Text == "origin" && remote.Shape == GridLabelShape.NotchLeft && remote.Kind == RefKind.RemoteBranch);
    }

    [Test]
    public void Layout_should_mark_the_merge_source_drawn_as_a_label_of_its_own_but_never_a_nestled_one()
    {
        RefLabel mergeSource = new("origin/main", RefKind.RemoteBranch) { Remote = "origin", IsMergeSource = true };

        GridLabels.Layout([mergeSource], _all).Should().ContainSingle().Which.IsMergeSource.Should().BeTrue();
        GridLabels.Layout([mergeSource with { AheadBehind = "↑" }], _all).Single().IsMergeSource.Should().BeTrue();

        GridLabel pair = GridLabels.Layout(
        [
            mergeSource,
            new RefLabel("main", RefKind.Branch) { IsCurrent = true, Upstream = "origin/main" },
        ], _all).Single();
        pair.IsMergeSource.Should().BeFalse();
        pair.Nestled!.IsMergeSource.Should().BeFalse("upstream draws a nestled remote without an icon");
    }

    [Test]
    public void Layout_should_add_the_ahead_and_behind_arrows_of_a_branch_tracked_elsewhere()
    {
        IReadOnlyList<GridLabel> layout = GridLabels.Layout(
        [
            new RefLabel("feature", RefKind.Branch) { Upstream = "origin/feature", AheadBehind = "↓" },
            new RefLabel("origin/other", RefKind.RemoteBranch) { Remote = "origin", AheadBehind = "↑" },
        ], _all);

        layout[0].Nestled!.Should().Match<GridLabel>(arrows =>
            arrows.Text == "↓" && arrows.Shape == GridLabelShape.NotchLeft && arrows.Ref == null);
        layout[1].Shape.Should().Be(GridLabelShape.NotchRight);
        layout[1].Nestled!.Shape.Should().Be(GridLabelShape.PointLeft);
    }

    [Test]
    public void Layout_should_shorten_a_remote_branch_named_as_the_single_local_branch_to_its_remote()
    {
        IReadOnlyList<GridLabel> layout = GridLabels.Layout(
        [
            new RefLabel("main", RefKind.Branch) { Upstream = "origin/main" },
            new RefLabel("origin/main", RefKind.RemoteBranch) { Remote = "origin" },
            new RefLabel("upstream/main", RefKind.RemoteBranch) { Remote = "upstream" },
        ], _all);

        layout.Select(label => label.Text).Should().Equal("main", "upstream");
    }

    [Test]
    public void Layout_should_name_the_remote_whose_color_a_label_takes()
    {
        IReadOnlyList<GridLabel> layout = GridLabels.Layout(
        [
            new RefLabel("main", RefKind.Branch) { Upstream = "origin/main", TrackingRemote = "origin" },
            new RefLabel("origin/main", RefKind.RemoteBranch) { Remote = "origin" },
            new RefLabel("feature", RefKind.Branch) { Upstream = "fork/feature", TrackingRemote = "fork", AheadBehind = "↑" },
            new RefLabel("fork/other", RefKind.RemoteBranch) { Remote = "fork" },
            new RefLabel("v1", RefKind.Tag),
        ], _all);

        layout.Select(label => (label.Text, label.Remote, label.Nestled?.Remote)).Should().Equal(
            ("feature", null, "fork"),
            ("main", null, "origin"),
            ("fork/other", "fork", null),
            ("v1", null, null));
    }

    [Test]
    public void Layout_should_hide_tags_and_remote_branches_as_the_view_menu_says()
    {
        RefLabel[] labels = [new("v1", RefKind.Tag), new("origin/x", RefKind.RemoteBranch), new("x", RefKind.Branch)];

        GridLabels.Layout(labels, new GridViewOptions(ShowTags: false, ShowRemoteBranches: false))
            .Select(label => label.Text).Should().Equal("x");
    }

    [Test]
    public void Layout_should_dash_a_label_the_superproject_has_too_and_add_its_other_refs_after()
    {
        IReadOnlyList<GridLabel> layout = GridLabels.Layout(
        [
            new RefLabel("main", RefKind.Branch) { IsCurrent = true },
            new RefLabel("v1", RefKind.Tag),
        ],
        _all,
        [
            new RefLabel("topic", RefKind.Branch),
            new RefLabel("main", RefKind.Branch),
            new RefLabel("v1", RefKind.RemoteBranch),
        ]);

        layout.Select(label => (label.Text, label.Kind, label.InSuperproject, label.Ref is null)).Should().Equal(
            ("main", RefKind.Branch, true, false),
            ("v1", RefKind.Tag, false, false),
            ("topic", RefKind.Branch, true, true),
            ("v1", RefKind.RemoteBranch, true, true));
        layout[2].Shape.Should().Be(GridLabelShape.Rect, "upstream draws the superproject's refs as plain labels");
    }

    [Test]
    public void Layout_should_draw_the_superproject_ref_of_a_nestled_remote_branch_again_as_upstream()
    {
        IReadOnlyList<GridLabel> layout = GridLabels.Layout(
        [
            new RefLabel("main", RefKind.Branch) { Upstream = "origin/main" },
            new RefLabel("origin/main", RefKind.RemoteBranch) { Remote = "origin" },
        ],
        _all,
        [new RefLabel("origin/main", RefKind.RemoteBranch)]);

        layout.Select(label => (label.Text, label.InSuperproject)).Should().Equal(("main", false), ("origin/main", true));
        layout[0].Nestled!.InSuperproject.Should().BeFalse();
    }

    [Test]
    public void Layout_should_show_at_most_four_superproject_refs_the_last_as_an_ellipsis()
    {
        RefLabel[] refs = [.. Enumerable.Range(1, 6).Select(i => new RefLabel($"b{i}", RefKind.Branch))];

        GridLabels.Layout([], _all, refs).Select(label => label.Text).Should().Equal("b1", "b2", "b3", "…");
        GridLabels.Layout([], _all, refs[..3]).Select(label => label.Text).Should().Equal("b1", "b2", "b3");
    }

    [Test]
    public void Marks_should_be_upstreams_superproject_info_labels()
    {
        SuperprojectLabels checkout = new() { CurrentCommit = "aaaa" };
        SuperprojectLabels conflict = new() { ConflictBase = "aaaa", ConflictLocal = "bbbb", ConflictRemote = "aaaa" };

        checkout.Marks("AAAA").Select(label => (label.Text, label.IsCurrent, label.IsMergeSource)).Should()
            .Equal(("", true, false));
        checkout.Marks("bbbb").Should().BeEmpty();
        conflict.Marks("aaaa").Select(label => label.Text).Should().Equal("Base", "Remote");
        conflict.Marks("bbbb").Should().ContainSingle().Which.Should().Match<GridLabel>(label =>
            label.Text == "Local" && label.IsMergeSource && label.InSuperproject && label.IsSuperprojectCommit
            && label.Ref == null);
    }

    [TestCase(true, "v2 [...]")]
    [TestCase(false, "v2")]
    public void Layout_should_mark_an_annotated_tag_while_its_messages_are_shown(bool showMessages, string expected)
    {
        IReadOnlyList<GridLabel> layout = GridLabels.Layout(
        [
            new RefLabel("v1", RefKind.Tag),
            new RefLabel("v2", RefKind.Tag) { IsAnnotated = true },
        ], new GridViewOptions(ShowAnnotatedTagsMessages: showMessages));

        layout.Select(label => label.Text).Should().Equal("v1", expected);
    }
}
