namespace GitExtensions.XK.Core.Platform;

/// <summary>
///  What the app is called. It is a fork that installs, runs and keeps its settings beside Git Extensions, so everything
///  the user or the system tells the two apart by has its own name.
/// </summary>
public static class AppIdentity
{
    /// <summary>
    ///  The name shown to the user, the same as <c>AppSettings.ApplicationName</c> (a constant here, for XAML and
    ///  constant texts).
    /// </summary>
    public const string Name = "Git Extensions XK";

    /// <summary>
    ///  The executable without its extension, for commands when the process has no path. The project's
    ///  <c>AssemblyName</c> and publish-app.sh use the same name.
    /// </summary>
    public const string ExecutableName = "GitExtensionsXK";

    /// <summary>
    ///  The fork's repository, where the app's project page and issues are, so nothing about this app reaches upstream's
    ///  team. publish-app.sh and Installer.wxs give the same address as the packages' homepage.
    /// </summary>
    public const string RepositoryUrl = "https://github.com/KProskurdin/gitextensions";

    public const string IssuesUrl = RepositoryUrl + "/issues";
}
