using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using GitExtensions.Xplat.Ui;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

internal sealed class ModalWindowTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    // On macOS a window repaints from inside a Core Animation commit, and Avalonia runs the dispatcher's jobs down to
    // UiThreadRender there (TopLevelImpl.Paint), and down to Default while it handles input. A modal window opened by
    // such a job ran its nested loop inside the commit, and no window could draw until it closed: the build server's
    // error boxes showed as empty transparent frames. Default is the lowest of those priorities.
    [AvaloniaTest]
    public void Show_from_another_thread_should_not_run_in_a_render_pass()
    {
        Dispatcher.UIThread.RunJobs();
        bool created = false;
        Task<Window> shown = Task.Run(() => ModalWindow.Show(() =>
        {
            created = true;
            Window window = new();
            window.Opened += (_, _) => window.Close();
            return window;
        }, owner: null));
        SpinWait.SpinUntil(() => Dispatcher.UIThread.HasJobsWithPriority(DispatcherPriority.Background), _timeout)
            .Should().BeTrue();

        Dispatcher.UIThread.RunJobs(DispatcherPriority.Default);
        created.Should().BeFalse();

        PumpUntilCompleted(shown);
        created.Should().BeTrue();
    }

    [AvaloniaTest]
    public void Wait_from_another_thread_should_not_run_in_a_render_pass()
    {
        Dispatcher.UIThread.RunJobs();
        bool started = false;
        bool result = false;
        Task waited = Task.Run(() => result = ModalWindow.Wait(() =>
        {
            started = true;
            return Task.FromResult(true);
        }));
        SpinWait.SpinUntil(() => Dispatcher.UIThread.HasJobsWithPriority(DispatcherPriority.Background), _timeout)
            .Should().BeTrue();

        Dispatcher.UIThread.RunJobs(DispatcherPriority.Default);
        started.Should().BeFalse();

        PumpUntilCompleted(waited);
        result.Should().BeTrue();
    }

    private static void PumpUntilCompleted(Task task)
    {
        SpinWait.SpinUntil(() =>
        {
            Dispatcher.UIThread.RunJobs();
            return task.IsCompleted;
        }, _timeout).Should().BeTrue();
    }
}
