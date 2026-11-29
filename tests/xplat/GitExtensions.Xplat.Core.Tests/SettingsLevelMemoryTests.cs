using GitExtensions.Extensibility.Settings;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class SettingsLevelMemoryTests
{
    [Test]
    public void Recall_should_give_the_level_last_chosen_on_the_page()
    {
        SettingsLevelMemory memory = new();
        SettingLevel[] offered = [SettingLevel.Effective, SettingLevel.Local, SettingLevel.Global];

        memory.Recall("GitConfigTab", offered).Should().BeNull("nothing was chosen yet");
        memory.Remember("GitConfigTab", SettingLevel.Local);
        memory.Remember("GitConfigTab", SettingLevel.Global);

        memory.Recall("GitConfigTab", offered).Should().Be(SettingLevel.Global);
        memory.Recall("DetailedTab", offered).Should().BeNull("each page keeps its own");
    }

    [Test]
    public void Recall_should_give_nothing_when_the_page_does_not_offer_the_level_now()
    {
        SettingsLevelMemory memory = new();
        memory.Remember("DetailedTab", SettingLevel.Local);

        memory.Recall("DetailedTab", [SettingLevel.Global]).Should().BeNull("without a repository only the global level");
    }
}
