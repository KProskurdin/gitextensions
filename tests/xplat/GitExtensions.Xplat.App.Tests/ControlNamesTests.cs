using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using AwesomeAssertions;

namespace GitExtensions.Xplat.App.Tests;

/// <summary>
///  What a screen reader says for the buttons and boxes that have no name of their own (<see cref="ControlNames"/>).
/// </summary>
[TestFixture]
public class ControlNamesTests
{
    [AvaloniaTest]
    public void A_button_with_a_picture_should_be_read_by_its_text_or_tool_tip()
    {
        Button withText = new()
        {
            Content = new StackPanel { Children = { new Image(), new AccessText { Text = "_Commit" } } },
        };
        Button withPicture = new() { Content = new Image() };
        ToolTip.SetTip(withPicture, "Choose a commit");
        HelpLink help = new();
        Window window = new() { Content = new StackPanel { Children = { withText, withPicture, help } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        NameOf(withText).Should().Be("Commit");
        NameOf(withPicture).Should().Be("Choose a commit");
        NameOf(help).Should().Be("Help");
        window.Close();
    }

    [AvaloniaTest]
    public void A_menu_item_should_be_read_by_its_header_and_its_tick()
    {
        MenuItem withText = new() { Header = "_Open" };
        MenuItem withTextBlock = new() { Header = new AccessText { Text = "_Push" } };
        MenuItem withPanel = new()
        {
            Header = new StackPanel { Children = { new Image(), new TextBlock { Text = "feature" } } },
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = true,
        };
        Window window = new() { Content = new Menu { Items = { withText, withTextBlock, withPanel } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        NameOf(withText).Should().Be("Open");
        NameOf(withTextBlock).Should().Be("Push");
        NameOf(withPanel).Should().Be("feature");
        ControlAutomationPeer.CreatePeerForElement(withPanel).GetProvider<IToggleProvider>()!.ToggleState.Should()
            .Be(ToggleState.On);
        window.Close();
    }

    [AvaloniaTest]
    public void A_box_should_be_read_by_the_label_beside_it()
    {
        TextBox inRow = new();
        Grid.SetColumn(inRow, 1);
        ComboBox besideButton = new();
        Grid nested = new() { Children = { besideButton, new Button() } };
        Grid.SetColumn(nested, 1);
        Grid.SetRow(nested, 1);
        TextBlock branch = new() { Text = "Branch" };
        Grid.SetRow(branch, 1);
        TextBox alone = new();
        Window window = new()
        {
            Content = new StackPanel
            {
                Children = { alone, new Grid { Children = { new TextBlock { Text = "Name" }, inRow, branch, nested } } },
            },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        NameOf(inRow).Should().Be("Name");
        NameOf(besideButton).Should().Be("Branch");
        NameOf(alone).Should().BeNullOrEmpty();
        branch.Text = "Zweig";
        NameOf(besideButton).Should().Be("Zweig", "the name follows a translated label");
        window.Close();
    }

    private static string? NameOf(Control control) => ControlAutomationPeer.CreatePeerForElement(control).GetName();
}
