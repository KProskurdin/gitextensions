using AwesomeAssertions;
using GitExtensions.Xplat.Core.Presentation;
using GitExtensions.Xplat.Core.Settings;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;
using TaskDialogIcon = System.Windows.Forms.TaskDialogIcon;

namespace GitExtensions.Xplat.Core.Tests;

[TestFixture]
public class MessageBoxViewModelTests
{
    [TestCase(TaskDialogIcon.Information, MessageBoxIcon.Information)]
    [TestCase(TaskDialogIcon.Warning, MessageBoxIcon.Warning)]
    [TestCase(TaskDialogIcon.Error, MessageBoxIcon.Error)]
    [TestCase(null, MessageBoxIcon.None)]
    public void A_task_dialog_should_show_its_pages_icon(TaskDialogIcon? icon, MessageBoxIcon expected)
        => new MessageBoxViewModel(new FakeDialogHost(), new System.Windows.Forms.TaskDialogPage { Icon = icon })
            .Icon.Should().Be(expected);

    [TestCase(Confirmation.Amend, MessageBoxIcon.Warning)]
    [TestCase(Confirmation.CommitWithoutBranch, MessageBoxIcon.Error)]
    [TestCase(Confirmation.BranchCheckout, MessageBoxIcon.Question)]
    [TestCase(Confirmation.StashDrop, MessageBoxIcon.Information)]
    public void IconOf_should_be_upstreams(Confirmation confirmation, MessageBoxIcon expected)
        => Confirmations.IconOf(confirmation).Should().Be(expected);
}
