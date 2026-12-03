using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

// Upstream's SettingsCheckBox picture: shown while its option has a tooltip, with that tooltip, and opening the option's
// section of the user manual when clicked.
internal sealed class SettingsToolTipIconTests
{
    private readonly List<string> _opened = [];
    private Action<string> _open = null!;

    [SetUp]
    public void Setup()
    {
        _open = DialogHelp.Open;
        DialogHelp.Open = _opened.Add;
    }

    [TearDown]
    public void TearDown() => DialogHelp.Open = _open;

    [AvaloniaTest]
    public void The_icon_shows_its_options_tooltip_while_there_is_one_and_opens_the_manual_section_when_clicked()
    {
        CheckBox option = new() { Content = "Option" };
        SettingsToolTipIcon icon = new() { For = option, ManualAnchor = "diff-appearance" };
        Window window = new()
        {
            Width = 300,
            Height = 100,
            Content = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { option, icon } },
        };
        window.Show();

        icon.IsVisible.Should().BeFalse("upstream shows the picture only for an option with a tooltip");

        ToolTip.SetTip(option, "Set by the page's code");
        icon.IsVisible.Should().BeTrue();
        ToolTip.GetTip(icon).Should().Be("Set by the page's code");
        icon.Source.Should().NotBeNull();

        window.UpdateLayout();
        Point middle = icon.TranslatePoint(new Point(icon.Bounds.Width / 2, icon.Bounds.Height / 2), window)!.Value;
        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        _opened.Should().ContainSingle().Which.Should().EndWith("#diff-appearance");
        window.Close();
    }

    [AvaloniaTest]
    public void The_diff_viewer_page_shows_upstreams_icons_also_for_a_tooltip_its_code_sets()
    {
        SettingsWindow settings = new(TestAppBuilder.Preferences, repositoryPath: null);
        settings.Show();
        Dispatcher.UIThread.RunJobs();

        CheckBox allParents = settings.FindControl<CheckBox>("ShowDiffForAllParentsCheck")!;
        SettingsToolTipIcon icon = ((Panel)allParents.Parent!).Children.OfType<SettingsToolTipIcon>().Single();

        icon.IsVisible.Should().BeTrue();
        ToolTip.GetTip(icon).Should().Be(ToolTip.GetTip(allParents)).And.NotBeNull();
        ((Panel)settings.FindControl<CheckBox>("BlameDetectMoveInFileCheck")!.Parent!).Children
            .OfType<SettingsToolTipIcon>().Single().IsWarning.Should().BeTrue("upstream warns about the blame's line numbers");
        settings.Close();
    }
}
