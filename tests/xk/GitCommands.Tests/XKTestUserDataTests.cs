using System.Windows.Forms;
using CommonTestUtils;
using GitCommands;
using NUnit.Framework;

namespace GitCommandsTests;

/// <summary>
///  Tests must never reach the settings of the user running them: <c>TestAppSettingsAttribute</c> deletes the settings file,
///  which on macOS once was the user's own.
/// </summary>
internal sealed class XKTestUserDataTests
{
    [Test]
    public void The_settings_file_should_be_in_the_tests_own_folder()
    {
        string settingsFile = AppSettings.SettingsContainer.SettingsCache.SettingsFilePath;

        XKTestUserData.Contains(settingsFile).Should().BeTrue();
        settingsFile.Should().NotStartWith(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
    }

    [Test]
    public void The_variable_should_be_the_one_the_shim_reads()
    {
        Environment.GetEnvironmentVariable(Application.UserDataFolderVariable).Should().NotBeNullOrEmpty();
        XKTestUserData.Contains(Path.Combine(Application.UserAppDataPath, "file")).Should().BeTrue();
    }

    [Test]
    public void The_default_folder_should_be_the_apps_own_and_not_the_WinForms_apps()
    {
        const string ApplicationData = "/application-data";
        string folder = Application.DefaultUserAppDataPath(ApplicationData);

        // Upstream's AppSettings.ApplicationDataPath, which makes WinForms' folder version independent.
        string settingsFolder = folder.Replace(Application.ProductVersion, string.Empty)
            .Replace(AppSettings.ApplicationName, AppSettings.ApplicationId);

        settingsFolder.Should().Be(Path.Combine(ApplicationData, "GitExtensionsXK"));
    }

    [Test]
    public void The_id_that_names_the_local_data_folder_should_be_the_apps_own()
        => AppSettings.ApplicationId.Should().Be("GitExtensionsXK");

    [Test]
    public void The_repositorys_settings_files_should_keep_upstreams_name()
        => AppSettings.SettingsFileName.Should().Be("GitExtensions.settings", "teams share them, whichever app they use");
}
