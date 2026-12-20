using NUnit.Framework;
using NUnit.Framework.Interfaces;

// Marks upstream tests as ignored, with a reason, when they run on a platform they assert Windows semantics for.
// Ignored tests are listed in the test report, so the gap stays visible. The upstream test files are not edited;
// Linux-specific expectations live in XplatLinuxExpectations.cs.
[assembly: GitCommandsTests.XplatSkipOnNonWindows]

namespace GitCommandsTests;

[AttributeUsage(AttributeTargets.Assembly)]
public sealed class XplatSkipOnNonWindowsAttribute : Attribute, ITestAction
{
    private const string WindowsPathInput = "Windows path syntax as input (drive letters, backslashes, UNC); '\\' is an ordinary filename character on this OS";
    private const string WindowsOnlyFeature = "Windows-only feature (WSL, Cygwin, cmd.exe batch limits, CreateProcess errors)";
    private const string PlatformNativeExpectation = "Expects Windows line endings or Windows path separators; Linux behavior is covered in XplatLinuxExpectations";
    private const string WindowsFileLock = "Locks a file (FileShare.None) to make deleting its folder fail; macOS and Linux delete an open file, so the deletion succeeds";
    private const string WinFormsMessageLoop = "Needs the UI synchronization context that WinForms' Form installs; the shim's Form installs none, so the JoinableTaskContext of STA tests has none, and vs-threading then makes SwitchToMainThreadAsync no switch at all. Covered by upstream's own WinForms test run";
    private const string WindowsProgram = "Starts or looks for a Windows program (ping.exe, cmd.exe, notepad.exe), which a WSL session finds through its Windows PATH but macOS and plain Linux do not; POSIX programs are used in XplatLinuxExecutableTests and XplatLinuxDiffMergeToolConfigurationTests";

    // Method-level so passing cases of the same method stay excluded too. Each entry needs a per-test decision before
    // it counts as Linux coverage.
    private static readonly (string Method, string Reason)[] _skips =
    [
        ("GitCommandsTests.CommitMessageManagerTests.WriteCommitMessageToFileAsync_no_bom", PlatformNativeExpectation),
        ("GitCommandsTests.DiffMergeTools.DiffMergeToolConfigurationManagerTests.LoadDiffMergeToolConfig_should_create_tool_config_if_tool_unregistered_but_exists_path", WindowsProgram),
        ("GitCommandsTests.DiffMergeTools.DiffMergeToolConfigurationManagerTests.LoadDiffMergeToolConfig_should_create_tool_config_with_userSuppliedPath_if_tool_unregistered", WindowsPathInput),
        ("GitCommandsTests.ExecutableTests.Dispose_should_preserve_exited_process_diagnostics", WindowsProgram),
        ("GitCommandsTests.ExecutableTests.ExecuteAsync_shall_return_latest_after_timeout", WindowsProgram),
        ("GitCommandsTests.ExecutableTests.Process_shall_be_killed_on_cancellation", WindowsProgram),
        ("GitCommandsTests.ExecutableTests.Start_should_leave_console_standard_error_unredirected", WindowsProgram),
        ("GitCommandsTests.ExecutableTests.Start_should_leave_shell_standard_error_unredirected", WindowsProgram),
        ("GitCommandsTests.ExecutableTests.Start_should_preserve_output_ownership", WindowsProgram),
        ("GitCommandsTests.ExecutableTests.WaitForExitAsync_should_observe_output_drain_cancellation", WindowsProgram),
        ("GitCommandsTests.ExecutableTests.WaitForExitAsync_should_preserve_standard_error", WindowsProgram),
        ("GitCommandsTests.ExecutableTests.WaitForProcessExitAsync_shall_return_latest_after_timeout", WindowsProgram),
        ("GitCommandsTests.FullPathResolverTests.Resolve_combines_paths", WindowsPathInput),
        ("GitCommandsTests.FullPathResolverTests.Resolve_does_not_throw_on_invalid_workingDir", WindowsPathInput),
        ("GitCommandsTests.FullPathResolverTests.Resolve_handles_system_filenames", WindowsPathInput),
        ("GitCommandsTests.FullPathResolverTests.Resolve_should_return_full_path", WindowsPathInput),
        ("GitCommandsTests.FullPathResolverTests.Resolve_should_return_long_full_path", WindowsPathInput),
        ("GitCommandsTests.FullPathResolverTests.Resolve_should_return_original_path_if_rooted", WindowsPathInput),
        ("GitCommandsTests.Git.ExecutableExtensionsTests.RunBatchCommand_can_handle_max_length_arguments", WindowsOnlyFeature),
        ("GitCommandsTests.Git.ExecutableExtensionsTests.RunBatchCommand_throw_when_cmd_exceed_max_length", WindowsOnlyFeature),
        ("GitCommandsTests.Git.GitBranchNameNormaliserTest.Normalise_rule04", PlatformNativeExpectation),
        ("GitCommandsTests.Git.GitDirectoryResolverTests.Resolve_should_return_resolved_full_path_from_git_file_if_present", WindowsPathInput),
        ("GitCommandsTests.Git.GitDirectoryResolverTests.Resolve_submodule_real_filesystem", WindowsPathInput),
        ("GitCommandsTests.Git.GitExecutorTests.GitExecutable_for_wsl_working_dir_uses_exec_to_bypass_the_distro_shell", WindowsOnlyFeature),
        ("GitCommandsTests.Git.GitModuleWorktreeTests.GetWorktrees_should_handle_path_with_spaces", WindowsPathInput),
        ("GitCommandsTests.Git.GitModuleWorktreeTests.GetWorktrees_should_parse_multiple_worktrees", WindowsPathInput),
        ("GitCommandsTests.Git.GitModuleWorktreeTests.GetWorktrees_should_parse_single_worktree_with_branch", WindowsPathInput),
        ("GitCommandsTests.Git.GitModuleWorktreeTests.ParseWorktrees_should_parse_locked_and_prunable_with_either_separator", WindowsPathInput),
        ("GitCommandsTests.GitModuleTests.GetRemotes_should_parse_correctly_configured_remotes", WindowsPathInput),
        ("GitCommandsTests.GitModuleTests.GetTagMessage", PlatformNativeExpectation),
        ("GitCommandsTests.Helpers.PathUtilTest.FindAncestors", WindowsPathInput),
        ("GitCommandsTests.Helpers.PathUtilTest.GetDisplayPath", WindowsPathInput),
        ("GitCommandsTests.Helpers.PathUtilTest.GetPathForGitExecution_GetWindowsPath_default", WindowsPathInput),
        ("GitCommandsTests.Helpers.PathUtilTest.GetPathForGitExecution_unexpected_usage", WindowsPathInput),
        ("GitCommandsTests.Helpers.PathUtilTest.GetPathForGitExecution_wsl", WindowsOnlyFeature),
        ("GitCommandsTests.Helpers.PathUtilTest.GetWindowsPath_wsl", WindowsOnlyFeature),
        ("GitCommandsTests.Helpers.PathUtilTest.IsValidPathChar_should_return_expected", PlatformNativeExpectation),
        ("GitCommandsTests.Helpers.PathUtilTest.ToCygwinPathTest", WindowsOnlyFeature),
        ("GitCommandsTests.Helpers.PathUtilTest.ToMountPathTest", WindowsOnlyFeature),
        ("GitCommandsTests.Helpers.PathUtilTest.ToWslPathTest", WindowsOnlyFeature),
        ("GitCommandsTests.PathEqualityComparerTests.Equals", PlatformNativeExpectation),
        ("GitCommandsTests.UserRepositoryHistory.LocalRepositoryManagerTests.AddAsMostRecentAsync_should_add_new_path_as_top_entry", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.LocalRepositoryManagerTests.AddAsMostRecentAsync_should_move_existing_path_as_top_entry", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.LocalRepositoryManagerTests.AddAsMostRecentAsync_should_move_only_first_existing_path_as_top_entry", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.LocalRepositoryManagerTests.AddAsMostRecentAsync_should_not_move_if_path_already_as_top_entry", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RecentRepoSplitterTests.SplitRecentRepos_should_distinguish_wsl_distributions_by_path", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RecentRepoSplitterTests.SplitRecentRepos_should_extend_unc_labels_until_unique", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RecentRepoSplitterTests.SplitRecentRepos_should_label_drive_and_unc_with_same_suffix", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RecentRepoSplitterTests.SplitRecentRepos_should_mark_colliding_drives", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RecentRepoSplitterTests.SplitRecentRepos_should_mark_colliding_filesystems", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RecentRepoSplitterTests.SplitRecentRepos_should_not_mark_filesystems_with_distinct_path_suffixes", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RecentRepoSplitterTests.SplitRecentRepos_should_not_mark_unique_wsl_captions", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RecentRepoSplitterTests.SplitRecentRepos_should_omit_common_server_parts_of_unc_labels", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RecentRepoSplitterTests.SplitRecentRepos_Should_split_depending_anchor", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RecentRepoSplitterTests.SplitRecentRepos_Should_split_depending_anchor_and_sort_alphabetically", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RecentRepoSplitterTests.SplitRecentRepos_Should_split_depending_anchor_and_sort_alphabetically_Hiding_Top_Repo_In_Recent_list", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RecentRepoSplitterTests.SplitRecentRepos_Should_use_most_significant_folder_as_caption", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RepositoryDescriptionProviderTests.RepositoryDescriptionProvider_should_handle_subrepos", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RepositoryDescriptionProviderTests.RepositoryDescriptionProvider_should_not_skip_uninformative_root_repo_name", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RepositoryDescriptionProviderTests.RepositoryDescriptionProvider_should_not_skip_uninformative_submodule_name_to_parent_repo", WindowsPathInput),
        ("GitCommandsTests.UserRepositoryHistory.RepositoryDescriptionProviderTests.RepositoryDescriptionProvider_should_skip_uninformative_submodule_name", WindowsPathInput),
        ("GitCommandsTests_Git.CommandsTests.AddSubmoduleCmd", WindowsPathInput),
        ("GitCommandsTests_Git.CommandsTests.ApplyDiffPatchCmd", WindowsPathInput),
        ("GitCommandsTests_Git.CommandsTests.ApplyMailboxPatchCmd", WindowsPathInput),
        ("GitCommandsTests_Git.CommandsTests.MergeBranchCmd", WindowsPathInput),
        ("GitCommandsTests_Git.CommandsTests.PushTagCmd", WindowsPathInput),

        // POSIX counterparts in XplatLinuxCommandsTests.
        ("GitCommandsTests_Git.CommandsTests.TryRemoveWorktree_should_let_git_remove_the_worktree", WindowsPathInput),
        ("GitCommandsTests_Git.CommandsTests.TryRemoveWorktree_should_report_both_errors_if_the_directory_cannot_be_deleted_either", WindowsFileLock),
    ];

    // Skipped on every OS, Windows included, as the shadow build has no WinForms.
    private static readonly (string Method, string Reason)[] _skipsOnEveryOs =
    [
        ("GitCommandsTests.AsyncLoaderTests.Load_performed_on_thread_pool_and_result_handled_via_callers_context", WinFormsMessageLoop),
    ];

    public ActionTargets Targets => ActionTargets.Test;

    public void BeforeTest(ITest test)
    {
        if (test.Method is null)
        {
            return;
        }

        // FullName carries the parameter list; the method identity is everything before it.
        string method = test.FullName.Split('(')[0];
        foreach ((string skipped, string reason) in _skipsOnEveryOs)
        {
            if (method == skipped)
            {
                throw new IgnoreException($"Not run in the shadow build: {reason}.");
            }
        }

        if (OperatingSystem.IsWindows())
        {
            return;
        }

        foreach ((string skipped, string reason) in _skips)
        {
            if (method == skipped)
            {
                throw new IgnoreException($"Not run on this platform: {reason}.");
            }
        }
    }

    public void AfterTest(ITest test)
    {
    }
}
