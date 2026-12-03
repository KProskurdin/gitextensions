using AwesomeAssertions;
using GitExtensions.Xplat.Core.Repository;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class WorktreeTreeNamesTests
{
    [Test]
    public void Of_should_name_the_worktrees_relative_to_the_main_worktrees_parent_without_their_shared_prefix()
    {
        string root = Path.Combine(Path.GetTempPath(), "work");

        WorktreeTreeNames.Of(
            [
                Path.Combine(root, "demo"),
                Path.Combine(root, "demo.worktrees", "feature-a"),
                Path.Combine(root, "demo.worktrees", "feature-b"),
            ])
            .Should().Equal("demo", "feature-a", "feature-b");
    }

    [Test]
    public void Of_should_keep_a_single_linked_worktrees_folder()
    {
        string root = Path.Combine(Path.GetTempPath(), "work");

        WorktreeTreeNames.Of([Path.Combine(root, "demo"), Path.Combine(root, "other", "wt")])
            .Should().Equal(["demo", Path.Combine("other", "wt")], "one path shares no prefix");
    }

    [TestCase(new[] { "repo_dev", "repo_test" }, "repo_")]
    [TestCase(new[] { "apricot", "apple" }, "")]
    [TestCase(new[] { "a/x", "a/y" }, "a/")]
    [TestCase(new[] { "a/x", "ab" }, "")]
    [TestCase(new[] { "only" }, "")]
    public void CommonPrefix_should_end_at_a_folder_or_a_word_boundary(string[] paths, string expected)
        => WorktreeTreeNames.CommonPrefix(paths).Should().Be(expected);
}
