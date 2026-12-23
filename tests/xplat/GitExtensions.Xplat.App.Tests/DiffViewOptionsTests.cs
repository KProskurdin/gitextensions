using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GitCommands;
using GitCommands.Settings;
using GitExtensions.Xplat.Core.Diff;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

internal sealed class DiffViewOptionsTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    private TestRepository _repo = null!;

    [SetUp]
    public void Setup()
    {
        _repo = new TestRepository();
        TestAppBuilder.Preferences.ResetDiffOptions();
        Hotkeys.Load(null);
    }

    [TearDown]
    public void TearDown()
    {
        TestAppBuilder.Preferences.DiffVerticalRulerPosition = 0;
        TestAppBuilder.Preferences.ResetDiffOptions();
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void The_toolbar_changes_whitespace_context_and_entire_file_and_the_diff_follows()
    {
        string[] original = [.. Enumerable.Range(1, 20).Select(i => $"line {i}")];
        File.WriteAllLines(Path.Combine(_repo.Path, "a.txt"), original);
        _repo.Run("commit", "-q", "-am", "twenty lines");
        string[] changed = [.. original];
        changed[9] = "line  10";
        File.WriteAllLines(Path.Combine(_repo.Path, "a.txt"), changed);
        DiffView diff = Show();

        WaitUntil(() => Added(diff) == 1);
        diff.Lines.Count(line => line.Text.StartsWith(' ')).Should().Be(6);

        diff.FindControl<ToolToggleButton>("IgnoreWhitespaceChangeToggle")!.IsChecked = true;
        WaitUntil(() => Added(diff) == 0);

        diff.FindControl<ToolToggleButton>("IgnoreWhitespaceChangeToggle")!.IsChecked = false;

        // The toolbar shows while the pointer is on the viewer, and only a shown button can be clicked.
        ((Window)TopLevel.GetTopLevel(diff)!).MouseMove(new Avalonia.Point(450, 300));
        Click(diff, "IncreaseContextButton");
        WaitUntil(() => diff.Lines.Count(line => line.Text.StartsWith(' ')) == 8);
        diff.Options.ContextLines.Should().Be(4);

        diff.FindControl<ToggleButton>("EntireFileToggle")!.IsChecked = true;
        WaitUntil(() => diff.Lines.Count(line => line.Text.StartsWith(' ')) == 19);
        diff.FindControl<Button>("IncreaseContextButton")!.IsEnabled.Should().BeFalse();

        // Kept for the next view in this run, as upstream's runtime settings.
        TestAppBuilder.Preferences.InitialDiffOptions().Should()
            .Be(new DiffOptions(IgnoreWhitespaceKind.None, ContextLines: 3, ShowEntireFile: false));
        diff.Options.Should().Be(new DiffOptions(IgnoreWhitespaceKind.None, ContextLines: 4, ShowEntireFile: true));
    }

    [AvaloniaTest]
    public void Upstreams_hotkeys_change_the_options_while_the_diff_has_the_focus()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        DiffView diff = Show();
        DiffTextView list = diff.FindControl<DiffTextView>("DiffList")!;

        Press(list, Key.E, Hotkeys.CommandModifier);
        Press(list, Key.W, Hotkeys.CommandModifier | KeyModifiers.Shift);
        diff.Options.Should().Be(new DiffOptions(IgnoreWhitespaceKind.AllSpace, ShowEntireFile: true));

        Press(list, Key.E, Hotkeys.CommandModifier);
        Press(list, Key.OemMinus, Hotkeys.CommandModifier);
        Press(list, Key.OemMinus, Hotkeys.CommandModifier);
        diff.Options.ContextLines.Should().Be(1);
    }

    [AvaloniaTest]
    public void The_diff_viewer_tab_saves_the_remember_choices_and_the_current_view_as_default()
    {
        TestAppBuilder.Preferences.SetDiffOptions(new DiffOptions(IgnoreWhitespaceKind.Eol, ShowEntireFile: true));
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();
        UiClicks.Raise(Find<MenuItem>(window, "SettingsMenuItem"), MenuItem.ClickEvent);
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);

        Find<CheckBox>(settings, "RememberIgnoreWhitespaceCheck").IsChecked.Should().BeTrue();
        UiClicks.Raise(Find<Button>(settings, "SaveDiffDefaultsButton"), Button.ClickEvent);
        Find<CheckBox>(settings, "RememberIgnoreWhitespaceCheck").IsChecked = false;
        Find<CheckBox>(settings, "RememberContextLinesCheck").IsChecked = true;
        UiClicks.Raise(Find<Button>(settings, "SaveButton"), Button.ClickEvent);
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        TestAppBuilder.Preferences.RememberIgnoreWhiteSpacePreference.Should().BeFalse();
        TestAppBuilder.Preferences.RememberNumberOfContextLines.Should().BeTrue();

        // Not remembered, so a new view starts from the saved default rather than this run's choice.
        TestAppBuilder.Preferences.SetDiffOptions(new DiffOptions(IgnoreWhitespaceKind.AllSpace));
        TestAppBuilder.Preferences.InitialDiffOptions().IgnoreWhitespace.Should().Be(IgnoreWhitespaceKind.Eol);
    }

    [AvaloniaTest]
    public void A_code_files_diff_has_upstreams_syntax_colors_and_a_text_file_has_none()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "Program.cs"), "int x = 1;\n");
        _repo.Run("add", "Program.cs");
        _repo.Run("commit", "-q", "-m", "code");
        File.WriteAllText(Path.Combine(_repo.Path, "Program.cs"), "int x = 1;\n// changed\n");
        DiffView diff = new();
        Window window = new() { Content = diff, Width = 900, Height = 600 };
        window.Show();
        Task load = diff.ShowAsync(_repo.Path, commitHash: null, "Program.cs", staged: false, "Program.cs");
        WaitUntil(() => load.IsCompleted);

        DiffLineItem added = diff.Lines.Single(line => line.Text == "+// changed");
        string.Concat(added.Runs!.Select(run => run.Text)).Should().Be("+// changed");
        added.Runs!.Select(run => run.Foreground).Should()
            .OnlyContain(brush => brush == null, "upstream's marker of an added line has its own text color");
        diff.Lines.Single(line => line.Text == " int x = 1;").Runs!.Select(run => run.Foreground).Should()
            .Contain(brush => brush != null, "an unchanged line has the definition's colors");
        diff.Lines.Single(line => line.Text.StartsWith("@@", StringComparison.Ordinal)).Runs.Should()
            .NotBeNull("upstream's editor colors git's own lines by the file's type too");
        Dispatcher.UIThread.RunJobs();
        diff.FindControl<DiffTextView>("DiffList")!.Editor.Text.Should().Contain("+// changed", "the editor shows the lines");

        diff.ShowText("notes.txt", "plain text");
        diff.Lines.Single().Runs.Should().BeNull();
        diff.ShowText("Program.cs", "int x;");
        diff.Lines.Single().Runs!.Select(run => run.Text).Should().Equal("int", " ", "x", ";");
    }

    [AvaloniaTest]
    public void Nonprinting_characters_syntax_highlighting_and_the_ruler_follow_the_view_and_its_settings()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "Program.cs"), "int x = 1;\n");
        _repo.Run("add", "Program.cs");
        _repo.Run("commit", "-q", "-m", "code");
        File.WriteAllText(Path.Combine(_repo.Path, "Program.cs"), "int x = 1;\n\tint y;\n");
        TestAppBuilder.Preferences.DiffVerticalRulerPosition = 80;
        DiffView diff = new();
        Window window = new() { Content = diff, Width = 900, Height = 600 };
        window.Show();
        Task load = diff.ShowAsync(_repo.Path, commitHash: null, "Program.cs", staged: false, "Program.cs");
        WaitUntil(() => load.IsCompleted);
        diff.Lines.Single(line => line.Text.StartsWith("+\t", StringComparison.Ordinal)).Runs.Should().NotBeNull();
        Dispatcher.UIThread.RunJobs();
        Avalonia.Controls.Shapes.Line ruler = diff.FindControl<Avalonia.Controls.Shapes.Line>("VerticalRuler")!;
        ruler.IsVisible.Should().BeTrue();
        ruler.StartPoint.X.Should().BeGreaterThan(88 + (79 * 4), "column 80 is past the line numbers");

        // As upstream: the markers for spaces, tabs and line ends, on git's own lines and an unchanged line's first space too; no new
        // git diff.
        diff.FindControl<ToggleButton>("NonPrintingToggle")!.IsChecked = true;
        DiffLineItem added = diff.Lines.Single(line => line.Text.StartsWith("+»", StringComparison.Ordinal));
        string.Concat(added.Runs!.Select(run => run.Text)).Should().Be("+»\tint·y;\\n", "upstream's default is the text");
        diff.Lines.Single(line => line.Text.StartsWith('·')).Text.Should().Be("·int·x·=·1;\\n");
        DiffLineItem hunk = diff.Lines.Single(line => line.Text.StartsWith("@@·", StringComparison.Ordinal));
        string.Concat(hunk.Runs!.Select(run => run.Text)).Should().Be(hunk.Text).And.EndWith("·@@\\n");
        TestAppBuilder.Preferences.InitialDiffOptions().ShowNonPrintingChars.Should().BeFalse(
            "not remembered by default, so a new view starts without them");
        diff.FindControl<ToggleButton>("NonPrintingToggle")!.IsChecked = false;

        diff.FindControl<ToggleButton>("SyntaxHighlightingToggle")!.IsChecked = false;
        diff.Lines.Should().OnlyContain(line => line.Runs == null);
        TestAppBuilder.Preferences.InitialDiffOptions().ShowSyntaxHighlighting.Should().BeFalse(
            "remembered by default, as upstream");

        diff.ShowText("Program.cs", "int x;");
        diff.Lines.Single().Runs.Should().NotBeNull("a file's text is always highlighted");
        window.Close();
    }

    [AvaloniaTest]
    public void The_diff_viewer_tab_saves_the_new_settings_and_the_diff_tab_lists_every_diff_tool()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();
        UiClicks.Raise(Find<MenuItem>(window, "SettingsMenuItem"), MenuItem.ClickEvent);
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        Find<CheckBox>(settings, "ShowAllDiffToolsCheck").IsChecked.Should().BeTrue();
        Find<CheckBox>(settings, "RememberSyntaxHighlightingCheck").IsChecked.Should().BeTrue();
        Find<CheckBox>(settings, "RememberNonPrintingCheck").IsChecked = true;
        Find<CheckBox>(settings, "chkOmitUninterestingDiff").IsChecked.Should().BeFalse();
        Find<CheckBox>(settings, "chkOmitUninterestingDiff").IsChecked = true;
        Find<NumericUpDown>(settings, "VerticalRulerBox").Value = 72;
        Find<NumericUpDown>(settings, "MaxDiffFileSize").Value.Should().Be(5, "upstream's default");
        Find<NumericUpDown>(settings, "MaxDiffFileSize").Value = 0;
        UiClicks.Raise(Find<Button>(settings, "SaveButton"), Button.ClickEvent);
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());
        TestAppBuilder.Preferences.RememberShowNonPrintingCharsPreference.Should().BeTrue();
        TestAppBuilder.Preferences.DiffVerticalRulerPosition.Should().Be(72);
        TestAppBuilder.Preferences.MaxDiffFileSizeMb.Should().Be(0, "0 is upstream's \"no limit\" (6b4f8bd55)");
        TestAppBuilder.Preferences.OmitUninterestingDiff.Should().BeTrue();
        window.Close();
    }

    [AvaloniaTest]
    public void The_toolbar_shows_while_the_pointer_is_on_a_diff_and_next_change_goes_on_from_the_first_one()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed\n");
        DiffView diff = Show();
        Window window = (Window)TopLevel.GetTopLevel(diff)!;
        StackPanel toolbar = diff.FindControl<StackPanel>("DiffToolbar")!;
        toolbar.IsVisible.Should().BeFalse();

        window.MouseMove(new Avalonia.Point(450, 300));
        Dispatcher.UIThread.RunJobs();

        toolbar.IsVisible.Should().BeTrue();
        diff.Lines[diff.FindControl<DiffTextView>("DiffList")!.SelectedIndex].Text.Should()
            .StartWith("-", "a diff opens at its first change");
        Click(diff, "NextChangeButton");
        diff.Lines[diff.FindControl<DiffTextView>("DiffList")!.SelectedIndex].Text.Should()
            .Be("+changed", "git's line about the missing newline separates it from the removed ones");

        diff.ShowText("a.txt", "text");
        toolbar.IsVisible.Should().BeFalse("a file's text has no diff options");
        window.Close();
    }

    [AvaloniaTest]
    public async Task The_menu_copies_a_version_and_offers_line_staging_only_when_the_window_asks()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed\n");
        DiffView diff = Show();
        DiffTextView list = diff.FindControl<DiffTextView>("DiffList")!;

        OpenMenu(list);

        diff.FindControl<MenuItem>("StageLinesMenuItem")!.IsVisible.Should().BeFalse();
        diff.FindControl<MenuItem>("EntireFileMenuItem")!.IsVisible.Should().BeTrue();

        diff.LineAction = DiffLineAction.Stage;
        list.SelectedIndex = diff.Lines.ToList().FindIndex(line => line.Text == "+changed");
        OpenMenu(list);

        diff.FindControl<MenuItem>("StageLinesMenuItem")!.IsVisible.Should().BeTrue();
        diff.FindControl<MenuItem>("StageLinesMenuItem")!.IsEnabled.Should().BeTrue();
        UiClicks.Raise(diff.FindControl<MenuItem>("CopyNewVersionMenuItem")!, MenuItem.ClickEvent);
        Task<string?> text = TopLevel.GetTopLevel(diff)!.Clipboard!.TryGetTextAsync();
        WaitUntil(() => text.IsCompleted);
        (await text).Should().Be("changed");
    }

    [AvaloniaTest]
    public void Treat_all_files_as_text_shows_a_binary_files_changes_in_this_viewer_only()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "\0abc\n");
        _repo.Run("add", "a.txt");
        _repo.Run("commit", "-q", "-m", "binary");
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "\0abd\n");
        DiffView diff = Show();
        WaitUntil(() => diff.Lines.Any(line => line.Text.StartsWith("Binary files", StringComparison.Ordinal)));
        DiffTextView lines = diff.FindControl<DiffTextView>("DiffList")!;
        OpenMenu(lines);
        MenuItem item = lines.ContextMenu!.Items.OfType<MenuItem>().Single(entry => entry.Name == "TreatAllFilesAsTextMenuItem");
        item.IsVisible.Should().BeTrue("upstream offers it for a diff");

        // A check item toggles itself on a click, which a raised click event does not do (MVVM.md, Menu check items).
        item.IsChecked = true;

        WaitUntil(() => Added(diff) == 1);
        item.IsChecked.Should().BeTrue();
        new DiffView().Options.TreatAllFilesAsText.Should().BeFalse("upstream's choice belongs to one viewer");

        diff.ShowText("a.txt", "text");
        OpenMenu(lines);
        item.IsVisible.Should().BeFalse("a file's text has no diff to treat");
    }

    [AvaloniaTest]
    public void The_encoding_box_reads_the_diff_again_in_the_chosen_encoding_as_upstreams()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "café\n");
        _repo.Run("add", "a.txt");
        _repo.Run("commit", "-q", "-m", "utf-8");
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "café!\n");

        // Upstream's list comes from the user's settings; ASCII reads the UTF-8 "é" differently.
        System.Text.Encoding ascii = new System.Text.ASCIIEncoding();
        bool added = AppSettings.AvailableEncodings.TryAdd(ascii.WebName, ascii);
        try
        {
            DiffView diff = Show();
            WaitUntil(() => diff.Lines.Any(line => line.Text == "+café!"));
            ComboBox encodings = diff.FindControl<ComboBox>("EncodingBox")!;

            encodings.SelectedItem = ascii.EncodingName;

            WaitUntil(() => !diff.IsLoading && diff.Lines.Any(line => line.Text.StartsWith("+caf", StringComparison.Ordinal))
                                            && !diff.Lines.Any(line => line.Text == "+café!"));
            diff.Options.Encoding!.EncodingName.Should().Be(ascii.EncodingName);
            new DiffView().Options.Encoding.Should().BeNull("a new viewer reads in the repository's encoding again");
        }
        finally
        {
            if (added)
            {
                AppSettings.AvailableEncodings.Remove(ascii.WebName);
            }
        }
    }

    [AvaloniaTest]
    public void The_nonprinting_marks_have_upstreams_grays_but_a_changed_lines_spaces_its_text_color()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "marks.txt"), "a b\n\tc\n");
        _repo.Run("add", "marks.txt");
        _repo.Run("commit", "-q", "-m", "marks");
        File.WriteAllText(Path.Combine(_repo.Path, "marks.txt"), "a b\n\tc\nd e\n");
        DiffView diff = new();
        Window window = new() { Content = diff };
        window.Show();
        try
        {
            Task load = diff.ShowAsync(_repo.Path, commitHash: null, "marks.txt", staged: false, "marks.txt");
            WaitUntil(() => load.IsCompleted);
            diff.FindControl<ToggleButton>("NonPrintingToggle")!.IsChecked = true;

            Color space = Color.Parse("#B6B6C0");
            Color end = Color.Parse("#CACAD2");
            Parts("·a·b\\n").Should().Equal(("·", space), ("a", null), ("·", space), ("b", null), ("\\n", end));
            Parts("·»\tc\\n").Should().Equal(("·»", space), ("\tc", null), ("\\n", end));
            Parts("+++·b/marks.txt\\n").Should().Equal(("+++", null), ("·", space), ("b/marks.txt", null), ("\\n", end));
            Parts("@@·-1,2·+1,3·@@\\n").Should().Equal(("@@·-1,2·+1,3·@@", null), ("\\n", end));
            Parts("+d·e\\n").Should().Equal(("+d·e", null), ("\\n", end));
        }
        finally
        {
            diff.FindControl<ToggleButton>("NonPrintingToggle")!.IsChecked = false;
            window.Close();
        }

        return;

        IEnumerable<(string Text, Color? Foreground)> Parts(string text)
            => diff.Lines.Single(line => line.Text == text).Runs!.Select(run => (run.Text, (run.Foreground as ISolidColorBrush)?.Color));
    }

    [AvaloniaTest]
    public void The_end_of_line_marks_follow_show_eol_marker_as_glyph()
    {
        DiffView diff = new();
        Window window = new() { Content = diff };
        window.Show();
        diff.FindControl<ToggleButton>("NonPrintingToggle")!.IsChecked = true;
        try
        {
            diff.ShowText("a.txt", "one\r\ntwo\n");
            diff.Lines.Select(line => line.Text).Should().Equal(@"one\r\n", @"two\n", "");

            TestAppBuilder.Preferences.ShowEolMarkerAsGlyph = true;
            diff.ShowText("a.txt", "one\r\ntwo\nlast");
            diff.Lines.Select(line => line.Text).Should().Equal("one¤", "two¶", "last");
        }
        finally
        {
            TestAppBuilder.Preferences.ShowEolMarkerAsGlyph = false;
            diff.FindControl<ToggleButton>("NonPrintingToggle")!.IsChecked = false;
            window.Close();
        }
    }

    private static void OpenMenu(Control list)
    {
        list.RaiseEvent(new ContextRequestedEventArgs());
        Dispatcher.UIThread.RunJobs();
        list.ContextMenu!.Close();
    }

    private DiffView Show()
    {
        DiffView diff = new();
        Window window = new() { Content = diff, Width = 900, Height = 600 };
        window.Show();
        DiffView shown = diff;
        Dispatcher.UIThread.RunJobs();
        Task load = shown.ShowAsync(_repo.Path, commitHash: null, "a.txt", staged: false, "a.txt");
        WaitUntil(() => load.IsCompleted);
        return shown;
    }

    // Added lines, without the "+++ b/file" header.
    private static int Added(DiffView diff)
        => diff.Lines.Count(line =>
            line.Text.StartsWith('+') && !line.Text.StartsWith("+++", StringComparison.Ordinal));

    private static void Press(Control control, Key key, KeyModifiers modifiers)
    {
        control.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers
        });
        Dispatcher.UIThread.RunJobs();
    }

    private static void Click(Control parent, string name)
        => UiClicks.Raise(parent.FindControl<Button>(name)!, Button.ClickEvent);

    private static T Find<T>(Window window, string name) where T : Control
        => window.FindControl<T>(name) ?? throw new InvalidOperationException($"Control {name} not found");

    private static void WaitUntil(Func<bool> condition)
    {
        DateTime deadline = DateTime.UtcNow + _timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail("Timed out waiting for the UI");
            }

            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(20);
        }
    }
}
