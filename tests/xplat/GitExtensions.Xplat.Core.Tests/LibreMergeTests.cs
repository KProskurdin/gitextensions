using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Settings;
using NSubstitute;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class LibreMergeTests
{
    private const string Tool = "libremerge";
    private const string Program = "/Applications/LibreMerge.app/Contents/MacOS/LibreMerge";
    private const string MergeArguments =
        "-e -u -wl -wr -fm -dl Local -dm Merged -dr Remote \"$LOCAL\" \"$MERGED\" \"$REMOTE\"";

    private string _root = "";
    private string _bin = "";
    private string _applications = "";

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("xplat-libremerge-").FullName;
        _bin = Directory.CreateDirectory(Path.Join(_root, "bin")).FullName;
        _applications = Directory.CreateDirectory(Path.Join(_root, "Applications")).FullName;
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    [Test]
    public void IsRegistered_should_know_it_as_a_diff_and_merge_tool_except_on_Windows()
    {
        DiffMergeToolSettings.IsRegistered(Tool, diff: true).Should().Be(!OperatingSystem.IsWindows());
        DiffMergeToolSettings.IsRegistered(Tool, diff: false).Should().Be(!OperatingSystem.IsWindows());
    }

    [Test]
    public void SuggestCommand_should_give_its_commands_for_the_path()
    {
        DiffMergeToolSettings.SuggestCommand(Tool, diff: true, Program)
            .Should().Be($"\"{Program}\" -e -u \"$LOCAL\" \"$REMOTE\"");
        DiffMergeToolSettings.SuggestCommand(Tool, diff: false, Program).Should().Be($"\"{Program}\" {MergeArguments}");
    }

    [Test]
    public void ReadMergeTool_should_run_the_suggested_command_with_and_without_a_base()
    {
        Dictionary<string, string> config = new()
        {
            ["merge.guitool"] = Tool,
            [DiffMergeToolSettings.PathKey(diff: false, Tool)] = Program,
            [DiffMergeToolSettings.CommandKey(diff: false, Tool)] =
                DiffMergeToolSettings.ToGitSetting(DiffMergeToolSettings.SuggestCommand(Tool, diff: false, Program)),
        };

        MergeTool tool = ConflictsDialog.ReadMergeTool(key => config.GetValueOrDefault(key, ""), supportsGuiTool: true,
            isWindows: false, Found);

        tool.Should().Be(new MergeTool(Tool, MergeArguments, Program, null));
        ConflictsDialog.MergeToolArguments(ConflictsDialog.TwoWayMergeArguments(Tool, tool.Command!), null, "l", "r", "a b.txt")
            .Should().Be("-e -u -wl -wr -fm -dl Local -dm Merged -dr Remote \"l\" \"a b.txt\" \"r\"");

        static bool Found(string name, out string? fullPath)
        {
            fullPath = name;
            return true;
        }
    }

    [Test]
    public void ToolCommand_should_need_the_setting_as_git_does_not_know_the_tool()
    {
        SettingsChecklist.ToolCommand(Tool, diff: false, _ => null).Should().BeEmpty();
        SettingsChecklist.ToolCommand(Tool, diff: false, key => key == "mergetool.libremerge.cmd" ? "stored" : null)
            .Should().Be("stored");
    }

    [Test]
    [Platform(Exclude = "Win", Reason = "Windows has no executable bit")]
    public void FindProgram_should_prefer_the_command_to_an_AppImage()
    {
        string appImage = Install(_bin, "LibreMerge-1.10.0-x86_64.AppImage");
        Find().Should().Be(appImage);

        string command = Install(_applications, Tool);
        Find().Should().Be(command);
        LinuxDiffMergeTools.FindProgram("LibreMerge", isLinux: true, Folders()).Should().Be(command);
    }

    [Test]
    [Platform(Exclude = "Win", Reason = "Windows has no executable bit")]
    public void FindProgram_should_take_the_newest_AppImage_that_may_be_run()
    {
        string newest = Install(_applications, "LibreMerge-1.10.0-x86_64.AppImage");
        File.SetLastWriteTimeUtc(Install(_applications, "LibreMerge-1.9.0-x86_64.AppImage"), DateTime.UtcNow.AddDays(-7));
        string downloaded = Path.Join(_applications, "LibreMerge-1.11.0-x86_64.AppImage");
        File.WriteAllText(downloaded, "");
        File.SetLastWriteTimeUtc(downloaded, DateTime.UtcNow.AddDays(1));

        Find().Should().Be(newest);
    }

    [Test]
    [Platform(Exclude = "Win", Reason = "Windows has no executable bit")]
    public void FindProgram_should_find_nothing_when_not_installed_off_Linux_or_for_another_tool()
    {
        Find().Should().BeNull();

        Install(_bin, Tool);
        LinuxDiffMergeTools.FindProgram(Tool, isLinux: false, Folders()).Should().BeNull();
        LinuxDiffMergeTools.FindProgram("meld", isLinux: true, Folders()).Should().BeNull();
    }

    [Test]
    [Platform(Exclude = "Win", Reason = "Windows has no executable bit")]
    public async Task GetAvailableAsync_should_add_it_to_gits_tools_on_Linux_once()
    {
        Install(_bin, Tool);
        IDiffMergeToolCatalog git = Substitute.For<IDiffMergeToolCatalog>();
        git.GetAvailableAsync(diff: true).Returns(Task.FromResult<IReadOnlyList<string>>(["meld"]));
        git.GetAvailableAsync(diff: false).Returns(Task.FromResult<IReadOnlyList<string>>([Tool, "meld"]));
        InstalledDiffMergeToolCatalog catalog = new(git, isMacOS: false, [], isLinux: true, Folders());

        (await catalog.GetAvailableAsync(diff: true)).Should().Equal("meld", Tool);
        (await catalog.GetAvailableAsync(diff: false)).Should().Equal(Tool, "meld");
    }

    // One folder that does not exist, as a PATH may have.
    private string[] Folders() => [Path.Join(_root, "missing"), _bin, _applications];

    private string? Find() => LinuxDiffMergeTools.FindProgram(Tool, isLinux: true, Folders());

    private static string Install(string folder, string name)
    {
        string path = Path.Join(folder, name);
        File.WriteAllText(path, "");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return path;
    }
}
