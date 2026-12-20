using System.Diagnostics;
using System.Text;
using AwesomeAssertions;
using GitCommands;
using GitCommands.Logging;
using GitExtensions.Extensibility;
using GitUI;
using Microsoft.VisualStudio.Threading;
using NUnit.Framework;

namespace GitCommandsTests;

/// <summary>
///  POSIX counterparts of <c>ExecutableTests</c>, which start <c>ping.exe</c> and <c>cmd.exe</c>. <c>sleep</c> replaces
///  <c>ping</c>, and a shell that has to wait for a child process replaces <c>cmd /c</c>. Upstream's
///  <c>Start_should_leave_shell_standard_error_unredirected</c> has no counterpart: shell execution opens a file or URL here,
///  and does not run a command with arguments.
/// </summary>
[Platform(Include = "Linux,MacOsX")]
// Mirrors: ExecutableTests
internal sealed class XplatLinuxExecutableTests
{
    private const string Shell = "sh";
    private const string Sleep = "sleep";

    // More output than a pipe holds, so a process whose output is not read would never end.
    private const int LineCount = 4096;
    private const int ExitCode = 7;

    [Test]
    public async Task Dispose_should_preserve_exited_process_diagnostics([Values] bool throwOnErrorExit)
    {
        const string errorLine = "Diagnostics must survive disposal after native process exit.";
        using CancellationTokenSource cts = new(TimeSpan.FromSeconds(30));
        IExecutable executable = new Executable(Shell);
        using IProcess process = executable.Start(
            $"-c \"sleep 1; {{ {EchoLines(errorLine)}; }} >&2; exit {ExitCode}\"",
            throwOnErrorExit: throwOnErrorExit,
            cancellationToken: cts.Token);
        CommandLogEntry command = CommandLog.Commands.Last();
        command.ProcessId.Should().NotBeNull();
        using Process nativeProcess = Process.GetProcessById(command.ProcessId.GetValueOrDefault());
        Task<int> exitTask = process.WaitForExitAsync(cts.Token);
        await nativeProcess.WaitForExitAsync(cts.Token);
        process.Dispose();
        string expectedStandardError = Lines(errorLine);
        if (throwOnErrorExit)
        {
            Func<Task> waitForExit = () => process.WaitForExitAsync(cts.Token);
            (await waitForExit.Should().ThrowAsync<ExternalOperationException>())
                .Which.InnerException?.Message.Should().Be(expectedStandardError.Trim());
        }
        else
        {
            (await exitTask).Should().Be(ExitCode);
        }

        process.StandardError.Should().Be(expectedStandardError);
        command.Error.Should().Be(expectedStandardError.Trim());
    }

    [Test]
    public async Task Start_should_leave_console_standard_error_unredirected()
    {
        using CancellationTokenSource cts = new(TimeSpan.FromSeconds(30));
        IExecutable executable = new Executable(Shell);
        using IProcess process = executable.Start(
            "-c \"exit 0\"",
            createWindow: true,
            throwOnErrorExit: false,
            cancellationToken: cts.Token);

        (await process.WaitForExitAsync(cts.Token)).Should().Be(0);
        CommandLog.Commands.Last().Error.Should().BeNull();
    }

    [Test]
    public async Task Start_should_preserve_output_ownership([Values] bool redirectOutput, [Values] bool waitSynchronously)
    {
        const string outputLine = "Output exceeding the pipe buffer must be drained without blocking.";
        using CancellationTokenSource cts = new(TimeSpan.FromSeconds(30));
        IExecutable executable = new Executable(Shell);
        using IProcess process = executable.Start(
            $"-c \"{EchoLines(outputLine)}\"",
            redirectOutput: redirectOutput,
            outputEncoding: redirectOutput ? Encoding.Default : null,
            cancellationToken: cts.Token);
        Task<string> outputTask = redirectOutput
            ? process.StandardOutput.ReadToEndAsync(cts.Token)
            : Task.FromResult(string.Empty);
        int exitCode = waitSynchronously
            ? await Task.Run(process.WaitForExit).WithCancellation(cts.Token)
            : await process.WaitForExitAsync(cts.Token);

        exitCode.Should().Be(0);
        string output = await outputTask;
        output.Should().Be(redirectOutput ? Lines(outputLine) : "");
    }

    [Test]
    public async Task WaitForExitAsync_should_preserve_standard_error([Values] bool throwOnErrorExit)
    {
        const string errorLine = "Complete standard error must be preserved for diagnostics.";
        using CancellationTokenSource cts = new(TimeSpan.FromSeconds(30));
        IExecutable executable = new Executable(Shell);
        using IProcess process = executable.Start(
            $"-c \"{{ {EchoLines(errorLine)}; }} >&2; exit {ExitCode}\"",
            throwOnErrorExit: throwOnErrorExit,
            cancellationToken: cts.Token);
        string expectedStandardError = Lines(errorLine);
        string expectedError = expectedStandardError.Trim();
        if (throwOnErrorExit)
        {
            Func<Task> waitForExit = () => process.WaitForExitAsync(cts.Token);
            (await waitForExit.Should().ThrowAsync<ExternalOperationException>())
                .Which.InnerException?.Message.Should().Be(expectedError);
        }
        else
        {
            (await process.WaitForExitAsync(cts.Token)).Should().Be(ExitCode);
        }

        process.StandardError.Should().Be(expectedStandardError);
        CommandLog.Commands.Last().Error.Should().Be(expectedError);
    }

    [Test]
    public async Task WaitForExitAsync_should_observe_output_drain_cancellation()
    {
        using CancellationTokenSource cts = new();
        await cts.CancelAsync();
        IExecutable executable = new Executable(Shell);
        using IProcess process = executable.Start("-c \"exit 0\"", cancellationToken: cts.Token);
        Func<Task> waitForExit = () => process.WaitForExitAsync();

        await waitForExit.Should().ThrowAsync<OperationCanceledException>();
    }

    [Test]
    public async Task Process_shall_be_killed_on_cancellation()
    {
        TimeSpan cancelDelay = TimeSpan.FromSeconds(1);

        await TaskScheduler.Default;

        using CancellationTokenSource cts = new();

        IExecutable executable = new Executable(Sleep);
        IProcess process = executable.Start($"{cancelDelay.TotalSeconds + 60}", cancellationToken: cts.Token);
        DateTime startedAt = DateTime.Now;

        await Task.Delay(cancelDelay);
        await cts.CancelAsync();

        // The process is killed on dispose but not before.
        using (CancellationTokenSource ctsWaitExit = new())
        {
            try
            {
                ctsWaitExit.CancelAfter(cancelDelay);
                int exitCode = await process.WaitForExitAsync(ctsWaitExit.Token);
                Assert.Fail($"should not have exited, received: {exitCode}");
            }
            catch (OperationCanceledException)
            {
            }
        }

        process.Dispose();

        TimeSpan durationWaitTimeout = DateTime.Now - startedAt;
        durationWaitTimeout.Should().BeGreaterThan(1.5 * cancelDelay).And.BeLessThan(4 * cancelDelay);

        CommandLogEntry? cmd = CommandLog.Commands.LastOrDefault();
        (cmd?.Exception?.Message).Should().Be("Process killed");
    }

    [Test]
    public async Task WaitForProcessExitAsync_shall_return_latest_after_timeout()
    {
        TimeSpan halfRuntime = TimeSpan.FromSeconds(3);

        await TaskScheduler.Default;

        IExecutable executable = new Executable(Sleep);
        using IProcess process = executable.Start($"{halfRuntime.TotalSeconds * 2}");

        // Wait for the exit, but cancel the wait while the process is still running.
        using CancellationTokenSource cts = new();
        DateTime startedAt = DateTime.Now;
        cts.CancelAfter(halfRuntime);
        try
        {
            await process.WaitForExitAsync(cts.Token); // may or may not throw on cancel
        }
        catch (OperationCanceledException)
        {
            // The wait was given up on purpose; the process keeps running and is waited for below.
        }

        TimeSpan durationWaitTimeout = DateTime.Now - startedAt;
        durationWaitTimeout.Should().BeGreaterThan(0.5 * halfRuntime).And.BeLessThan(1.5 * halfRuntime);

        await process.WaitForExitAsync(CancellationToken.None);

        TimeSpan durationExit = DateTime.Now - startedAt;
        durationExit.Should().BeGreaterThan(1.5 * halfRuntime).And.BeLessThan(2.5 * halfRuntime);
    }

    // "; true" keeps the shell from replacing itself with sleep, so killing the shell leaves a child holding its output
    // pipes open, the same shape as cmd.exe running ping upstream.
    [TestCase(Sleep, "4")]
    [TestCase(Shell, "-c \"sleep 4; true\"")]
    public async Task ExecuteAsync_shall_return_latest_after_timeout(string exeFile, string arguments)
    {
        const int cancelDelay = 1000;
        const int exitDelay = cancelDelay;

        using CancellationTokenSource cancellationTokenSource = new();
        CancellationToken cancellationToken = cancellationTokenSource.Token;
        IExecutable executable = new Executable(exeFile);

        Exception? exception = null;
        ExecutionResult? executionResult = null;

        _ = ThreadHelper.JoinableTaskFactory.RunAsync(ExecuteAsync, JoinableTaskCreationOptions.LongRunning);

        await Task.Delay(cancelDelay);
        await cancellationTokenSource.CancelAsync();
        await Task.Delay(exitDelay);

        exception.Should().NotBeNull();
        exception.Should().BeAssignableTo<OperationCanceledException>();
        executionResult.Should().BeNull();
        return;

        async Task ExecuteAsync()
        {
            try
            {
                await TaskScheduler.Default.SwitchTo(alwaysYield: true);
                executionResult = await executable.ExecuteAsync(arguments, outputEncoding: Encoding.Default, cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                exception = ex;
            }
        }
    }

    private static string EchoLines(string line) => $"i=0; while [ $i -lt {LineCount} ]; do echo '{line}'; i=$((i + 1)); done";

    private static string Lines(string line) => string.Concat(Enumerable.Repeat(line + Environment.NewLine, LineCount));
}
