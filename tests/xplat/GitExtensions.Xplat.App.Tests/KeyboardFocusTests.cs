using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using GitCommands;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

// What has the keyboard focus without a click, and what assistive technology can press.
internal sealed class KeyboardFocusTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    private TestRepository _repo = null!;

    [SetUp]
    public void Setup() => _repo = new TestRepository();

    [TearDown]
    public void TearDown() => _repo.Dispose();

    [AvaloniaTest]
    public void The_commit_list_has_the_focus_when_a_repository_is_open_and_keeps_it_when_its_rows_are_replaced()
    {
        MainWindow window = Open();
        ListBox grid = window.FindControl<ListBox>("CommitList")!;
        WaitUntil(() => grid.IsKeyboardFocusWithin);

        object? rows = grid.ItemsSource;
        UiClicks.Raise(window.FindControl<MenuItem>("RefreshMenuItem")!, MenuItem.ClickEvent);

        WaitUntil(() => !ReferenceEquals(grid.ItemsSource, rows) && !window.IsBusy && grid.IsKeyboardFocusWithin);
        window.Close();
    }

    [AvaloniaTest]
    public void The_commit_window_focuses_the_unstaged_files_then_the_message_then_amend()
    {
        MainWindow window = Open();

        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        CommitWindow unstaged = OpenCommitWindow(window);
        WaitForFocus(unstaged, "UnstagedList");
        unstaged.Close();

        _repo.Run("add", "a.txt");
        CommitWindow staged = OpenCommitWindow(window);
        WaitForFocus(staged, "CommitMessageBox");
        staged.Close();

        // A new main window: this one has the staged file listed until the commit window has read the changes again.
        window.Close();
        _repo.Run("reset", "-q", "--hard");
        window = Open();
        CommitWindow clean = OpenCommitWindow(window);
        WaitForFocus(clean, "AmendCheck");
        clean.Close();
        window.Close();
    }

    [AvaloniaTest]
    public void A_tab_can_be_pressed_through_accessibility()
    {
        PageTab first = new() { Header = "First" };
        PageTab second = new() { Header = "Second" };
        Window window = new() { Content = new TabControl { Items = { first, second } } };
        window.Show();
        AutomationPeer peer = ControlAutomationPeer.CreatePeerForElement(second);

        peer.GetAutomationControlType().Should().Be(AutomationControlType.TabItem);
        peer.GetProvider<IInvokeProvider>()!.Invoke();

        second.IsSelected.Should().BeTrue();
        window.Close();
    }

    private MainWindow Open()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => !window.IsBusy);
        return window;
    }

    private static CommitWindow OpenCommitWindow(MainWindow window)
    {
        Button button = window.FindControl<Button>("CommitDialogButton")!;
        WaitUntil(() => button.IsEnabled && !window.OwnedWindows.OfType<CommitWindow>().Any());
        UiClicks.Raise(button, Button.ClickEvent);
        WaitUntil(() => window.OwnedWindows.OfType<CommitWindow>().Any());
        return window.OwnedWindows.OfType<CommitWindow>().Single();
    }

    private static void WaitForFocus(Window window, string name)
    {
        Control control = window.FindControl<Control>(name)!;
        WaitUntil(() => control.IsKeyboardFocusWithin,
            () => $"{name} to have the focus, which {window.FocusManager.GetFocusedElement()?.ToString() ?? "nothing"} has");
    }

    private static void WaitUntil(Func<bool> condition, Func<string>? what = null)
    {
        DateTime deadline = DateTime.UtcNow + _timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail($"Timed out waiting for {what?.Invoke() ?? "the UI"}");
            }

            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(20);
        }
    }
}
