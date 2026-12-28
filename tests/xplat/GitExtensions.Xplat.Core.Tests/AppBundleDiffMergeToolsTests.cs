using GitExtensions.Xplat.Core.Settings;
using NSubstitute;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class AppBundleDiffMergeToolsTests
{
    private const string DiffMergeProgram = "DiffMerge.app/Contents/MacOS/DiffMerge";

    private string _root = "";
    private string _systemApplications = "";
    private string _userApplications = "";

    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(Path.GetTempPath(), "xplat-apps-" + Guid.NewGuid().ToString("N"));
        _systemApplications = Path.Combine(_root, "Applications");
        _userApplications = Path.Combine(_root, "user", "Applications");
        Directory.CreateDirectory(_systemApplications);
        Directory.CreateDirectory(_userApplications);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    [Test]
    public void FindProgram_should_find_the_program_inside_the_bundle_of_either_folder()
    {
        Install(_userApplications);

        AppBundleDiffMergeTools.FindProgram("diffmerge", isMacOS: true, Folders())
            .Should().Be(Path.Join(_userApplications, DiffMergeProgram));
        AppBundleDiffMergeTools.FindProgram("DiffMerge", isMacOS: true, Folders())
            .Should().Be(Path.Join(_userApplications, DiffMergeProgram), "git's tool names are matched as upstream's are");
    }

    [Test]
    public void FindProgram_should_prefer_the_computers_applications()
    {
        Install(_systemApplications);
        Install(_userApplications);

        AppBundleDiffMergeTools.FindProgram("diffmerge", isMacOS: true, Folders())
            .Should().Be(Path.Join(_systemApplications, DiffMergeProgram));
    }

    [Test]
    public void FindProgram_should_find_nothing_when_not_installed_off_macOS_or_for_another_tool()
    {
        AppBundleDiffMergeTools.FindProgram("diffmerge", isMacOS: true, Folders()).Should().BeNull();

        Install(_systemApplications);
        AppBundleDiffMergeTools.FindProgram("diffmerge", isMacOS: false, Folders()).Should().BeNull();
        AppBundleDiffMergeTools.FindProgram("meld", isMacOS: true, Folders()).Should().BeNull();
    }

    [Test]
    public void FindProgram_should_find_LibreMerge_inside_its_bundle()
    {
        const string libreMergeProgram = "LibreMerge.app/Contents/MacOS/LibreMerge";
        Directory.CreateDirectory(Path.Join(_systemApplications, "LibreMerge.app", "Contents", "MacOS"));
        File.WriteAllText(Path.Join(_systemApplications, libreMergeProgram), "");

        AppBundleDiffMergeTools.FindProgram("libremerge", isMacOS: true, Folders())
            .Should().Be(Path.Join(_systemApplications, libreMergeProgram));
        AppBundleDiffMergeTools.WithInstalled(["meld"], isMacOS: true, Folders()).Should().Equal("meld", "libremerge");
    }

    [Test]
    public void WithInstalled_should_add_an_installed_tool_after_gits_once()
    {
        Install(_systemApplications);

        AppBundleDiffMergeTools.WithInstalled(["meld", "vscode"], isMacOS: true, Folders())
            .Should().Equal("meld", "vscode", "diffmerge");
        AppBundleDiffMergeTools.WithInstalled(["diffmerge", "meld"], isMacOS: true, Folders())
            .Should().Equal("diffmerge", "meld");
        AppBundleDiffMergeTools.WithInstalled(["meld"], isMacOS: false, Folders()).Should().Equal("meld");
    }

    [Test]
    public async Task GetAvailableAsync_should_add_the_installed_tools_to_gits()
    {
        Install(_systemApplications);
        IDiffMergeToolCatalog git = Substitute.For<IDiffMergeToolCatalog>();
        git.GetAvailableAsync(diff: false).Returns(Task.FromResult<IReadOnlyList<string>>(["kdiff3"]));
        git.GetAvailableAsync(diff: true).Returns(Task.FromResult<IReadOnlyList<string>>(["meld"]));
        InstalledDiffMergeToolCatalog catalog = new(git, isMacOS: true, Folders(), isLinux: false, []);

        (await catalog.GetAvailableAsync(diff: false)).Should().Equal("kdiff3", "diffmerge");
        (await catalog.GetAvailableAsync(diff: true)).Should().Equal("meld", "diffmerge");
    }

    [Test]
    public void SuggestCommand_should_give_diffmerge_gits_merge_arguments_off_Windows()
    {
        const string program = "/Applications/DiffMerge.app/Contents/MacOS/DiffMerge";

        DiffMergeToolSettings.SuggestCommand("diffmerge", diff: false, program, isWindows: false)
            .Should().Be($"\"{program}\" --merge --result=\"$MERGED\" \"$LOCAL\" \"$BASE\" \"$REMOTE\"");
        DiffMergeToolSettings.SuggestCommand("diffmerge", diff: true, program, isWindows: false)
            .Should().Be($"\"{program}\" \"$LOCAL\" \"$REMOTE\"");
        DiffMergeToolSettings.SuggestCommand("diffmerge", diff: false, "C:/DiffMerge/sgdm.exe", isWindows: true)
            .Should().Be("\"C:/DiffMerge/sgdm.exe\" -merge -result=\"$MERGED\" \"$LOCAL\" \"$BASE\" \"$REMOTE\"",
                "on Windows upstream's command stays");
    }

    private string[] Folders() => [_systemApplications, _userApplications];

    private static void Install(string applications)
    {
        string bundleFolder = Path.Join(applications, "DiffMerge.app", "Contents", "MacOS");
        Directory.CreateDirectory(bundleFolder);
        File.WriteAllText(Path.Join(applications, DiffMergeProgram), "");
    }
}
