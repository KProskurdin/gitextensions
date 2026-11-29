using System.Text;
using GitCommands;
using GitCommands.Git;
using GitCommands.Settings;
using GitExtensions.Extensibility;
using GitExtensions.Extensibility.Git;
using GitExtensions.Extensibility.Settings;
using GitUI.UserControls;
using GitUIPluginInterfaces;

namespace GitExtensions.Xplat.Core.Diff;

/// <summary>
///  Upstream's "Copy AI prompt with selected diffs to clipboard" (b862ae895, <c>FileStatusList.CopyAiPromptToClipboard_Click</c>
///  and <c>DiffProvider</c>): the prompt prefix of the Detailed settings page, the unified diffs of the selected files, then
///  the prompt suffix.
/// </summary>
public static class AiDiffPrompt
{
    // Upstream FileStatusList texts.
    public const string Caption = "AI prompt";
    public const string NoChanges = "No changes found for the selected files.";
    public const string Copied = "AI prompt with {0} chars copied to clipboard.";

    // Upstream's contextLinesForAi.
    private const int ContextLines = 10;

    /// <summary>
    ///  The prompt for <paramref name="selection"/> with the prefix and suffix the repository's settings in effect give;
    ///  null when the selection has no changes to show.
    /// </summary>
    public static Task<string?> BuildAsync(DiffMenuSelection selection, string repositoryPath)
        => Task.Run(() =>
        {
            GitModule module = Repository.GitModules.Open(repositoryPath);
            SettingsSource settings = module.GetEffectiveSettings();
            return BuildAsync(selection, module, DetailedSettings.AiDiffPromptPrefix.ValueOrDefault(settings),
                DetailedSettings.AiDiffPromptSuffix.ValueOrDefault(settings));
        });

    /// <summary>
    ///  The prompt for <paramref name="selection"/> between <paramref name="prefix"/> and <paramref name="suffix"/>; null
    ///  when the selection has no changes to show.
    /// </summary>
    public static async Task<string?> BuildAsync(DiffMenuSelection selection, IGitModule module, string prefix, string suffix)
    {
        StringBuilder prompt = new();
        prompt.AppendLine(prefix);
        int lengthBeforeDiffs = prompt.Length;
        await AppendDiffsAsync(prompt, DiffFileMenu.Items(selection), module);
        return prompt.Length == lengthBeforeDiffs ? null : prompt.Append(suffix).ToString();
    }

    // Upstream's DiffProvider.AppendDiffsAsync: one git diff per pair of revisions; untracked files read from the disk as a
    // diff of a new file, so no git runs for them.
    private static async Task AppendDiffsAsync(StringBuilder prompt, IReadOnlyList<FileStatusItem> items, IGitModule module)
    {
        foreach (IGrouping<(GitRevision? First, GitRevision Second), FileStatusItem> group in
                 items.GroupBy(item => (item.FirstRevision, item.SecondRevision)))
        {
            // Upstream: the combined diff's artificial commit cannot be diffed explicitly.
            if (group.Key.First?.Guid == GitRevision.CombinedDiffGuid || group.Key.Second.Guid == GitRevision.CombinedDiffGuid)
            {
                continue;
            }

            foreach (GitItemStatus item in group.Select(item => item.Item).Where(item => !item.IsTracked))
            {
                FileInfo file = new(Path.Combine(module.WorkingDir, item.Name));
                if (file.LinkTarget is { } linkTarget)
                {
                    prompt.AppendLine($"{item.Name} -> {linkTarget}");
                    continue;
                }

                if (!file.Exists)
                {
                    continue;
                }

                string[] lines = await File.ReadAllLinesAsync(file.FullName);
                prompt.AppendLine("--- /dev/null");
                prompt.AppendLine($"+++ b/{item.Name}");
                prompt.AppendLine($"@@ -0,0 +1,{lines.Length} @@");
                foreach (string line in lines)
                {
                    prompt.Append('+').AppendLine(line);
                }
            }

            List<GitItemStatus> tracked = [.. group.Select(item => item.Item).Where(item => item.IsTracked)];
            if (tracked.Count == 0)
            {
                continue;
            }

            prompt.Append(await module.GitExecutable.GetOutputAsync(
                Commands.GetDiffs(group.Key.First, group.Key.Second, tracked, ContextLines)));
        }
    }
}
