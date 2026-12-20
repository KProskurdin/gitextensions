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

    [TestCase(40, true)]
    [TestCase(2000, false)]
    public void IsNarrow_should_be_true_for_a_short_message(int length, bool expected)
        => new MessageBoxViewModel(new FakeDialogHost(), new string('x', length), "Error",
            System.Windows.Forms.MessageBoxButtons.OK).IsNarrow.Should().Be(expected);

    // As upstream's "Push was rejected", which has its Cancel button before the links.
    [Test]
    public void Choices_should_have_the_first_command_link_as_default_before_the_other_buttons()
    {
        System.Windows.Forms.TaskDialogPage page = new() { Buttons = { System.Windows.Forms.TaskDialogButton.Cancel } };
        page.Buttons.Add(new System.Windows.Forms.TaskDialogCommandLinkButton("Pull"));
        page.Buttons.Add(new System.Windows.Forms.TaskDialogCommandLinkButton("Force push"));

        new MessageBoxViewModel(new FakeDialogHost(), page).Choices.Where(choice => choice.IsDefault)
            .Select(choice => choice.Text).Should().Equal("Pull");

        page.Buttons[1].Enabled = false;
        new MessageBoxViewModel(new FakeDialogHost(), page).Choices.Where(choice => choice.IsDefault)
            .Select(choice => choice.Text).Should().Equal("Force push");

        page.DefaultButton = System.Windows.Forms.TaskDialogButton.Cancel;
        new MessageBoxViewModel(new FakeDialogHost(), page).Choices.Single(choice => choice.IsDefault)
            .TaskButton.Should().Be(System.Windows.Forms.TaskDialogButton.Cancel);
    }

    [TestCase(Confirmation.Amend, MessageBoxIcon.Warning)]
    [TestCase(Confirmation.CommitWithoutBranch, MessageBoxIcon.Error)]
    [TestCase(Confirmation.BranchCheckout, MessageBoxIcon.Question)]
    [TestCase(Confirmation.StashDrop, MessageBoxIcon.Information)]
    public void IconOf_should_be_upstreams(Confirmation confirmation, MessageBoxIcon expected)
        => Confirmations.IconOf(confirmation).Should().Be(expected);
}
