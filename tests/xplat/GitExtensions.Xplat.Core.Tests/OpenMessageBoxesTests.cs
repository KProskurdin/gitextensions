using AwesomeAssertions;
using GitExtensions.Xplat.Core.Presentation;
using NUnit.Framework;
using DialogResult = System.Windows.Forms.DialogResult;
using MessageBoxButtons = System.Windows.Forms.MessageBoxButtons;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class OpenMessageBoxesTests
{
    private const string Closed = "closed";

    [Test]
    public void Show_should_answer_a_box_already_open_as_closed_without_showing_it()
    {
        OpenMessageBoxes boxes = new();
        int shown = 0;
        string? inner = null;

        string outer = boxes.Show(["Azure DevOps error", "bad token"], () =>
        {
            shown++;
            inner = boxes.Show(["Azure DevOps error", "bad token"], () =>
            {
                shown++;
                return "chosen";
            }, Closed);
            return "chosen";
        }, Closed);

        outer.Should().Be("chosen");
        inner.Should().Be(Closed);
        shown.Should().Be(1);
    }

    [Test]
    public void Show_should_show_a_box_of_other_content_while_one_is_open()
    {
        OpenMessageBoxes boxes = new();
        string? inner = null;

        boxes.Show(["Caption", "first"], () =>
        {
            inner = boxes.Show(["Caption", "second"], () => "chosen", Closed);
            return "chosen";
        }, Closed);

        inner.Should().Be("chosen");
    }

    [Test]
    public void Show_should_show_the_box_again_once_it_has_closed()
    {
        OpenMessageBoxes boxes = new();
        boxes.Show(["Caption", "text"], () => "first", Closed);

        boxes.Show(["Caption", "text"], () => "second", Closed).Should().Be("second");
    }

    [Test]
    public void Show_should_show_the_box_again_after_it_has_thrown()
    {
        OpenMessageBoxes boxes = new();
        Action failing = () => boxes.Show<string>(["Caption", "text"], () => throw new InvalidOperationException(), Closed);
        failing.Should().Throw<InvalidOperationException>();

        boxes.Show(["Caption", "text"], () => "shown", Closed).Should().Be("shown");
    }

    [Test]
    public async Task Show_should_answer_only_one_of_two_threads_asking_at_once()
    {
        OpenMessageBoxes boxes = new();
        using ManualResetEventSlim firstOpen = new();
        using ManualResetEventSlim release = new();
        Task<string> first = Task.Run(() => boxes.Show(["Caption", "text"], () =>
        {
            firstOpen.Set();
            release.Wait(TimeSpan.FromSeconds(20));
            return "chosen";
        }, Closed));
        firstOpen.Wait(TimeSpan.FromSeconds(20)).Should().BeTrue();

        string second = await Task.Run(() => boxes.Show(["Caption", "text"], () => "chosen", Closed));
        release.Set();

        second.Should().Be(Closed);
        (await first).Should().Be("chosen");
    }

    [TestCase(MessageBoxButtons.OK, DialogResult.OK)]
    [TestCase(MessageBoxButtons.OKCancel, DialogResult.Cancel)]
    [TestCase(MessageBoxButtons.YesNoCancel, DialogResult.Cancel)]
    [TestCase(MessageBoxButtons.YesNo, DialogResult.None)]
    public void ClosedResult_should_be_WinForms_answer_of_a_closed_box(MessageBoxButtons buttons, DialogResult expected)
        => MessageBoxViewModel.ClosedResult(buttons).Should().Be(expected);
}
