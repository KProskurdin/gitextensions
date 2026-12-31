using AwesomeAssertions;
using GitExtensions.XK.Core.Platform;
using NUnit.Framework;

namespace GitExtensions.XK.Core.Tests;

internal sealed class ShellExtensionFilesTests
{
    private const string Installed = "installed";

    private static readonly string _installed32 = Path.Join(Installed, ShellExtensionFiles.ShellEx32Name);
    private static readonly string _installed64 = Path.Join(Installed, ShellExtensionFiles.ShellEx64Name);

    [Test]
    public void Find_should_look_in_the_folder_of_an_installed_git_extensions()
    {
        ShellExtensionFiles.Find(ShellExtensionFiles.ShellEx32Name, Installed, Files(_installed32)).Should().Be(_installed32);
        ShellExtensionFiles.Find(ShellExtensionFiles.ShellEx32Name, Installed, Files()).Should().BeNull();
        ShellExtensionFiles.Find(ShellExtensionFiles.ShellEx32Name, null, Files(_installed32)).Should().BeNull();
    }

    [Test]
    public void Exist_should_need_the_64_bit_file_on_a_64_bit_windows_only()
    {
        ShellExtensionFiles.Exist(Installed, is64BitWindows: true, Files(_installed32)).Should().BeFalse();
        ShellExtensionFiles.Exist(Installed, is64BitWindows: false, Files(_installed32)).Should().BeTrue();
        ShellExtensionFiles.Exist(Installed, is64BitWindows: true, Files(_installed32, _installed64)).Should().BeTrue();
    }

    [Test]
    public void All_should_be_both_files_on_a_64_bit_windows_64_bit_first()
    {
        ShellExtensionFiles.All(Installed, is64BitWindows: true, Files(_installed32, _installed64))
            .Should().Equal(_installed64, _installed32);
        ShellExtensionFiles.All(Installed, is64BitWindows: false, Files(_installed32, _installed64))
            .Should().Equal(_installed32);
    }

    [Test]
    public void All_should_fail_without_a_file()
    {
        Action register = () => ShellExtensionFiles.All(Installed, is64BitWindows: true, Files(_installed32));

        register.Should().Throw<FileNotFoundException>().Which.FileName.Should().Be(ShellExtensionFiles.ShellEx64Name);
    }

    private static Func<string, bool> Files(params string[] files) => files.Contains;
}
