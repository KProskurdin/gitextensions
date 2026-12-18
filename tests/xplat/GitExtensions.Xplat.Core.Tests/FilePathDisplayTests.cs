using AwesomeAssertions;
using GitCommands;
using GitExtensions.Xplat.Core.Repository;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class FilePathDisplayTests
{
    [TestCase("src/app/file.cs", TruncatePathMethod.None, "src/app/file.cs")]
    [TestCase("src/app/file.cs", TruncatePathMethod.Compact, "src/app/file.cs")]
    [TestCase("src/app/file.cs", TruncatePathMethod.TrimStart, "src/app/file.cs")]
    [TestCase("src/app/file.cs", TruncatePathMethod.FileNameOnly, "file.cs")]
    [TestCase("src/submodule/", TruncatePathMethod.FileNameOnly, "submodule")]
    public void Text_should_keep_only_the_file_name_for_filename_only(string path, TruncatePathMethod method,
        string expected)
    {
        FilePathDisplay.Text(path, method).Should().Be(expected);
    }

    [TestCase("b/new.cs", "a/old.cs", TruncatePathMethod.None, "b/new.cs (a/old.cs)")]
    [TestCase("b/new.cs", "a/old.cs", TruncatePathMethod.FileNameOnly, "new.cs (old.cs)")]
    [TestCase("b/same.cs", "a/same.cs", TruncatePathMethod.FileNameOnly, "same.cs")]
    [TestCase("b/new.cs", null, TruncatePathMethod.None, "b/new.cs")]
    public void Text_should_add_the_old_name_of_a_renamed_file(string path, string? oldPath, TruncatePathMethod method,
        string expected)
    {
        string text = FilePathDisplay.Text(path, oldPath, method);

        text.Should().Be(expected);
        FilePathDisplay.Text(text, method).Should().Be(expected, "the row's template writes the text once more");
    }

    [TestCase(ChangeKind.Modified, false, "SubmodulesManage")]
    [TestCase(ChangeKind.Modified, true, "SubmoduleDirty")]
    [TestCase(ChangeKind.Deleted, false, "FileStatusRemoved")]
    public void Image_should_be_upstreams_for_a_submodule(ChangeKind kind, bool dirty, string expected)
        => new FileChange("sub", kind, Staged: false) { IsSubmodule = true, IsSubmoduleDirty = dirty }
            .Image.Should().Be(expected);
}
