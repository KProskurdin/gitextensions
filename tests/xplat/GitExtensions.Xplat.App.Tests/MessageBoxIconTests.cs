using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using AwesomeAssertions;
using MessageBoxButtons = System.Windows.Forms.MessageBoxButtons;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;

namespace GitExtensions.Xplat.App.Tests;

/// <summary>
///  The icons, default buttons and size of the shell's message boxes and questions, as WinForms' message boxes.
/// </summary>
[TestFixture]
public class MessageBoxIconTests
{
    [AvaloniaTest]
    [TestCase(MessageBoxIcon.Error)]
    [TestCase(MessageBoxIcon.Question)]
    [TestCase(MessageBoxIcon.Warning)]
    [TestCase(MessageBoxIcon.Information)]
    public void A_message_box_should_show_its_icon(MessageBoxIcon icon)
    {
        MessageBoxWindow box = new("Text", "Caption", MessageBoxButtons.OK, icon);
        box.Show();

        Image image = box.FindControl<Image>("MessageIcon")!;
        image.IsVisible.Should().BeTrue();
        image.Source.Should().NotBeNull();
        image.Source!.Size.Width.Should().BeGreaterThan(0);
        box.CanMinimize.Should().BeFalse();
        box.Close();
    }

    [AvaloniaTest]
    public void A_message_box_without_an_icon_should_leave_no_space_for_it_and_grow_with_its_text()
    {
        MessageBoxWindow shortBox = new("Text", "Caption", MessageBoxButtons.OK);
        MessageBoxWindow longBox = new(string.Join(' ', Enumerable.Repeat("a long text", 40)), "Caption", MessageBoxButtons.OK);
        shortBox.Show();
        longBox.Show();
        Dispatcher.UIThread.RunJobs();

        shortBox.FindControl<Image>("MessageIcon")!.IsVisible.Should().BeFalse();
        shortBox.Bounds.Width.Should().BeLessThan(longBox.Bounds.Width);
        longBox.Bounds.Width.Should().BeLessThanOrEqualTo(640, "the text wraps");
        shortBox.Close();
        longBox.Close();
    }

    [AvaloniaTest]
    [TestCase(false)]
    [TestCase(true)]
    public void A_question_should_have_one_default_button_and_escape_should_decline(bool defaultIsCancel)
    {
        ConfirmWindow question = new("Sure?", "Yes", "Caption", cancelText: "No", defaultIsCancel: defaultIsCancel);
        question.Show();

        question.FindControl<Button>("ConfirmButton")!.IsDefault.Should().Be(!defaultIsCancel);
        Button cancel = question.FindControl<Button>("CancelButton")!;
        (cancel.IsDefault, cancel.IsCancel).Should().Be((defaultIsCancel, true));
        question.Close();
    }
}
