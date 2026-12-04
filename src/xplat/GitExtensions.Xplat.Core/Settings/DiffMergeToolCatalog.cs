using GitCommands;
using GitCommands.Git;

namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  The diff and merge tools that can run on this computer, for the settings editor to offer.
/// </summary>
public interface IDiffMergeToolCatalog
{
    /// <summary>
    ///  The tool names git can start here (<paramref name="diff"/> for diff tools, otherwise merge tools), the configured
    ///  one first. Empty when git cannot tell.
    /// </summary>
    Task<IReadOnlyList<string>> GetAvailableAsync(bool diff, CancellationToken cancellationToken = default);

    /// <summary>
    ///  Counts the <see cref="ClearAsync"/> calls, so a list read before one can tell it is out of date.
    /// </summary>
    int Generation { get; }

    /// <summary>
    ///  Upstream's <c>CustomDiffMergeToolProvider.ClearAsync</c> after the settings dialog closes: forgets the lists read,
    ///  as the settings may have added or removed a tool, so the next read asks git again.
    /// </summary>
    Task ClearAsync();
}

/// <summary>
///  Asks git through upstream's <see cref="CustomDiffMergeToolCache"/>, used as is: it runs <c>git difftool --tool-help</c>
///  (or mergetool), keeps the tools listed as available, including user-defined ones, and leaves out the ones that need a
///  terminal. git checks each tool's program on this OS, so the list is per OS without a list of paths in the fork
///  (PLAN.md M5: "detect the ones that exist on the current OS").
/// </summary>
public sealed class GitDiffMergeToolCatalog : IDiffMergeToolCatalog
{
    // Upstream's caches are static, so every catalog sees a clear.
    private static int _generation;

    public int Generation => Volatile.Read(ref _generation);

    public async Task ClearAsync()
    {
        await CustomDiffMergeToolCache.DiffToolCache.ClearAsync();
        await CustomDiffMergeToolCache.MergeToolCache.ClearAsync();
        Interlocked.Increment(ref _generation);
    }

    public async Task<IReadOnlyList<string>> GetAvailableAsync(bool diff, CancellationToken cancellationToken = default)
    {
        // --tool-help needs no repository; the user's folder gives git a working directory that always exists.
        GitModule module = new(new GitExecutorProvider(new GitDirectoryResolver()),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        CustomDiffMergeToolCache cache = diff ? CustomDiffMergeToolCache.DiffToolCache : CustomDiffMergeToolCache.MergeToolCache;
        return [.. await cache.GetToolsAsync(module, delay: 0, cancellationToken)];
    }
}
