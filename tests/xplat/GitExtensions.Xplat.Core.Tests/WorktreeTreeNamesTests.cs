using System.Collections;
using AwesomeAssertions;
using GitExtensions.Xplat.Core.Repository;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class WorktreeTreeNamesTests
{
    private static readonly string _root = Path.Combine(Path.GetTempPath(), "work");

    [Test]
    public void Split_should_name_the_worktrees_relative_to_the_main_worktrees_parent_without_their_shared_prefix()
    {
        Split(Path.Combine(_root, "demo"), Path.Combine(_root, "demo.worktrees", "feature-a"),
                Path.Combine(_root, "demo.worktrees", "feature-b"))
            .Should().Equal("demo", "feature-a", "feature-b");
    }

    [Test]
    public void Split_should_put_a_single_linked_worktree_in_its_folder()
    {
        Split(Path.Combine(_root, "demo"), Path.Combine(_root, "other", "wt"))
            .Should().Equal(["demo", "other/wt"], "one path shares no prefix");
    }

    [Test]
    public void Split_should_put_the_linked_worktrees_in_the_folders_below_their_shared_prefix_as_upstream()
    {
        Split(Path.Combine(_root, "project"), Path.Combine(_root, "project.worktrees", "agent", "task-1"),
                Path.Combine(_root, "project.worktrees", "plain"), Path.Combine(_root, "project", ".worktrees", "b", "two"))
            .Should().Equal("project", "project.worktrees/agent/task-1", "project.worktrees/plain", "project/.worktrees/b/two");
        Split(Path.Combine(_root, "project"), Path.Combine(_root, "project", ".worktrees", "a", "one"),
                Path.Combine(_root, "project", ".worktrees", "b", "two"))
            .Should().Equal(["project", "a/one", "b/two"], "the main worktree stays at the top level");
    }

    [Test]
    public void Split_should_show_a_worktree_outside_the_main_worktrees_parent_with_its_full_path_at_the_top_level()
    {
        string elsewhere = Path.Combine(Path.GetTempPath(), "elsewhere", "nested", "three");

        Split(Path.Combine(_root, "project"), Path.Combine(_root, "project.worktrees", "team", "one"),
                Path.Combine(_root, "project.worktrees", "team", "two"), elsewhere)
            .Should().Equal("project", "project.worktrees/team/one", "project.worktrees/team/two",
                Path.GetFullPath(elsewhere));
    }

    [Test]
    public void Split_should_name_the_leading_folder_of_a_full_path_by_its_variable()
    {
        string home = Path.Combine(Path.GetTempPath(), "home");
        Hashtable environment = new() { ["HOME"] = home, ["PATH"] = $"{home}{Path.PathSeparator}{_root}" };

        IReadOnlyList<string[]> names = WorktreeTreeNames.Split(
            [Path.Combine(_root, "project"), Path.Combine(home, "wt", "one")], () => environment);

        names[1].Should().Equal(OperatingSystem.IsWindows() ? $"%HOME%{Path.DirectorySeparatorChar}wt{Path.DirectorySeparatorChar}one"
            : "$HOME/wt/one");
    }

    [Test]
    public void FolderVariables_should_keep_one_variable_a_folder_a_special_one_else_the_shortest_name()
    {
        string folder = Path.Combine(Path.GetTempPath(), "shared");
        Hashtable environment = new()
        {
            ["LONGER_NAME"] = folder, ["SHORT"] = folder, ["relative"] = "relative/path",
            ["ROOT"] = Path.GetPathRoot(Path.GetTempPath())!,
        };

        WorktreeTreeNames.FolderVariables(environment).Should().Equal([("SHORT", folder)]);

        environment["Temp"] = folder;
        WorktreeTreeNames.FolderVariables(environment).Should().Equal([("TEMP", folder)], "upstream's special folder wins");
    }

    [Test]
    public void FolderVariables_should_skip_the_shells_working_folder_off_Windows()
    {
        Hashtable environment = new() { ["PWD"] = _root };

        WorktreeTreeNames.FolderVariables(environment).Should().HaveCount(OperatingSystem.IsWindows() ? 1 : 0);
    }

    [TestCase(new[] { "repo_dev", "repo_test" }, "repo_")]
    [TestCase(new[] { "apricot", "apple" }, "")]
    [TestCase(new[] { "a/x", "a/y" }, "a/")]
    [TestCase(new[] { "a/x", "ab" }, "")]
    [TestCase(new[] { "Team/x", "team/y" }, "", Description = "upstream dd34edf6c compares the case")]
    [TestCase(new[] { "only" }, "")]
    public void CommonPrefix_should_end_at_a_folder_or_a_word_boundary(string[] paths, string expected)
        => WorktreeTreeNames.CommonPrefix(paths).Should().Be(expected);

    // Each worktree's folders and name joined with "/", as the tree shows them.
    private static IEnumerable<string> Split(params string[] paths)
        => WorktreeTreeNames.Split(paths, () => new Hashtable()).Select(segments => string.Join('/', segments));
}
