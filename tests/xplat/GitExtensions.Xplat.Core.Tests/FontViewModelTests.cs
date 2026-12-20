using AwesomeAssertions;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class FontViewModelTests
{
    [Test]
    public void The_font_in_use_should_be_selected_even_when_it_is_not_installed()
    {
        FontViewModel viewModel = new(new FakeDialogHost(), ["Arial"], new FontSetting("Missing", 10, Bold: true));

        viewModel.Families.Should().Equal("Missing", "Arial");
        (viewModel.Family, viewModel.Style!.Bold, viewModel.Style.Italic, viewModel.ListedSize).Should()
            .Be(("Missing", true, false, "10"));
        viewModel.Font.Should().Be(new FontSetting("Missing", 10, Bold: true));
    }

    [Test]
    public async Task Ok_should_close_with_the_font_chosen()
    {
        FakeDialogHost host = new();
        FontViewModel viewModel = new(host, ["Arial", "Consolas"], new FontSetting("Arial", 9));
        viewModel.Family = "Consolas";
        viewModel.Style = viewModel.Styles[^1];
        viewModel.Size = "13";
        viewModel.ListedSize.Should().BeNull("the list has no 13");

        await viewModel.OkCommand.ExecuteAsync(null);

        host.Result.Should().Be(new FontSetting("Consolas", 13, Bold: true, Italic: true));
    }

    [TestCase("")]
    [TestCase("big")]
    [TestCase("0")]
    [TestCase("1000")]
    public async Task Ok_should_refuse_a_size_that_is_none(string size)
    {
        FakeDialogHost host = new();
        FontViewModel viewModel = new(host, ["Arial"], new FontSetting("Arial", 9)) { Size = size };
        viewModel.Font.Should().BeNull();

        await viewModel.OkCommand.ExecuteAsync(null);

        host.Messages.Should().ContainSingle();
        host.IsClosed.Should().BeFalse();
    }
}
