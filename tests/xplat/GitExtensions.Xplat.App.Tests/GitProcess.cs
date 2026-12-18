using System.Diagnostics;
using AwesomeAssertions;

namespace GitExtensions.Xplat.App.Tests;

/// <summary>
///  Runs git directly for test setup and checks, independent of the code under test.
/// </summary>
internal static class GitProcess
{
    private const int _deleteAttempts = 100;
    private static readonly TimeSpan _deleteRetryDelay = TimeSpan.FromMilliseconds(50);

    public static string Run(string workingDir, params string[] arguments)
    {
        (int exitCode, string output, string error) = Execute(workingDir, arguments);
        exitCode.Should().Be(0, error);
        return output;
    }

    /// <summary>
    ///  Runs git for a setup step that is expected to fail, such as a merge that stops for conflicts, and returns its exit code.
    /// </summary>
    public static int RunAllowingFailure(string workingDir, params string[] arguments) =>
        Execute(workingDir, arguments).ExitCode;

    /// <summary>
    ///  Runs git for a check a test polls while the app's git is still working: its output, or null when git failed, as
    ///  it can while the app's git rewrites a file it reads (on Windows, ".git/config: Permission denied").
    /// </summary>
    public static string? TryRun(string workingDir, params string[] arguments)
    {
        (int exitCode, string output, _) = Execute(workingDir, arguments);
        return exitCode == 0 ? output : null;
    }

    private static (int ExitCode, string Output, string Error) Execute(string workingDir, string[] arguments)
    {
        ProcessStartInfo info = new("git")
        {
            WorkingDirectory = workingDir, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(info) ?? throw new InvalidOperationException("git did not start");
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output, error);
    }

    public static void DeleteFolder(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        // A git process that just exited can still hold its working directory for a moment, and one a window started in the
        // background can still add or remove its lock files (index.lock), so retry from the attributes on, long enough for a busy machine.
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                // git writes read-only object files, which Windows refuses to delete.
                foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                Directory.Delete(path, recursive: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < _deleteAttempts)
            {
                Thread.Sleep(_deleteRetryDelay);
            }
        }
    }
}
