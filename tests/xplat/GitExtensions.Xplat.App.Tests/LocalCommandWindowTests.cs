using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using GitCommands;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

/// <summary>
///  Upstream's process dialog for local commands, with real git: modal over the window that ran the command, which waits
///  until it is closed ("Keep dialog open" is upstream's default).
/// </summary>
internal sealed class LocalCommandWindowTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    private TestRepository _repo = null!;

    [SetUp]
    public void SetUp()
    {
        _repo = new TestRepository();
        TestAppBuilder.Preferences.ResetConfirmations();
        TestAppBuilder.Preferences.CloseProcessDialog = false;
    }

    [TearDown]
    public void TearDown()
    {
        TestAppBuilder.Preferences.CloseProcessDialog = true;
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void A_new_branch_shows_its_command_over_the_dialog_which_closes_after_it()
    {
        MainWindow window = OpenWindow();
        UiClicks.Click(Find<MenuItem>(window, "CreateBranchMenuItem"));
        CreateBranchWindow dialog = WaitForOwned<CreateBranchWindow>(window);
        WaitUntil(() => dialog.BranchLoaded.IsCompleted);
        Find<TextBox>(dialog, "BranchNameBox").Text = "topic";
        Dispatcher.UIThread.RunJobs();
        UiClicks.Click(Find<Button>(dialog, "CreateButton"));

        ProcessWindow process = WaitForOwned<ProcessWindow>(dialog);
        WaitUntil(() => process.ViewModel.StateImage == "StatusBadgeSuccess");
        process.IsDialog.Should().BeTrue();
        process.Title.Should().Be("Done", "upstream's title tells the result once the command has ended");
        process.ViewModel.OutputLines[0].Should().Contain("topic");
        _repo.Run("branch", "--show-current").Trim().Should().Be("topic");
        dialog.IsVisible.Should().BeTrue("the dialog waits for the process window");

        process.Close();
        WaitUntil(() => !dialog.IsVisible && !window.IsBusy);
        window.Close();
    }

    [AvaloniaTest]
    public void A_local_command_that_fails_is_told_by_the_process_window_alone()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "content");
        _repo.Run("add", "new.txt");
        string hooks = Path.Combine(_repo.Path, ".git", "hooks");
        Directory.CreateDirectory(hooks);
        string hook = Path.Combine(hooks, "pre-commit");
        File.WriteAllText(hook, "#!/bin/sh\necho refused by the hook >&2\nexit 1\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        MainWindow window = OpenWindow();
        UiClicks.Click(Find<Control>(window, "CommitDialogButton"));
        CommitWindow commit = WaitForOwned<CommitWindow>(window);
        WaitUntil(() => Find<Button>(commit, "CommitButton").IsEnabled);
        Find<TextBox>(commit, "CommitMessageBox").Text = "message";
        UiClicks.Click(Find<Button>(commit, "CommitButton"));

        ProcessWindow process = WaitForOwned<ProcessWindow>(commit);
        WaitUntil(() => process.ViewModel.StateImage == "StatusBadgeError");
        process.ViewModel.OutputLines.Should().Contain("refused by the hook");
        process.Close();
        Dispatcher.UIThread.RunJobs();

        commit.IsVisible.Should().BeTrue("the message is kept to try again");
        commit.OwnedWindows.Should().BeEmpty();
        window.OwnedWindows.OfType<ErrorWindow>().Should().BeEmpty();
        window.Close();
    }

    private MainWindow OpenWindow()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => !window.IsBusy);
        return window;
    }

    private static T WaitForOwned<T>(Window owner) where T : Window
    {
        WaitUntil(() => owner.OwnedWindows.OfType<T>().Any());
        return owner.OwnedWindows.OfType<T>().Single();
    }

    private static T Find<T>(Window window, string name) where T : Control
        => window.FindControl<T>(name) ?? throw new InvalidOperationException($"Control {name} not found");

    private static void WaitUntil(Func<bool> condition)
    {
        DateTime deadline = DateTime.UtcNow + _timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail("Timed out waiting for the UI");
            }

            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(20);
        }
    }
}
