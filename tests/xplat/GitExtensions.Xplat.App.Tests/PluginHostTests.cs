using System.Globalization;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using GitCommands;
using GitExtensions.Extensibility.Git;
using GitExtensions.Extensibility.Plugins;
using GitExtensions.Extensibility.Settings;
using GitExtensions.Xplat.Core.Plugins;
using GitExtensions.Xplat.Core.Scripts;
using GitExtensions.Xplat.Core.Settings;
using GitExtensions.Xplat.Ui;
using GitUI.ScriptsEngine;
using GitUIPluginInterfaces;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

internal sealed class PluginHostTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    private TestRepository _repo = null!;
    private RecordingPlugin _plugin = null!;

    [SetUp]
    public void Setup()
    {
        _repo = new TestRepository();
        _plugin = new RecordingPlugin();
        TestAppBuilder.UsePlugins(_plugin);
    }

    [TearDown]
    public void TearDown()
    {
        TestAppBuilder.UsePlugins();
        TestAppBuilder.Scripts.Save([]);
        ((IDisposable)_plugin).Dispose();
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void The_plugins_menu_lists_the_plugins_and_runs_them_on_the_open_repository()
    {
        MainWindow window = NewWindow();
        window.Show();
        MenuItem item = WaitForPluginItem(window);

        // A repository plugin is off on the dashboard, as upstream's UpdatePluginMenu turns it off.
        item.IsEnabled.Should().BeFalse();
        Open(window, _repo.Path);

        // The plugins move to the repository at the end of the opening, after the window is no longer busy.
        WaitUntil(() => item.IsEnabled);
        UiClicks.Raise(item, MenuItem.ClickEvent);

        _plugin.ExecutedIn.Should().ContainSingle().Which.Should().Be(_repo.Path);
    }

    [AvaloniaTest]
    public void Plugins_move_with_the_repository_and_are_unregistered_when_the_window_closes()
    {
        MainWindow window = NewWindow();
        window.Show();
        WaitForPluginItem(window);
        Open(window, _repo.Path);

        // The plugins move to the repository at the end of the opening, after the window is no longer busy.
        WaitUntil(() => _plugin.Calls.Contains($"register {_repo.Path}"));
        Click(window, "CloseRepositoryMenuItem");
        window.Close();

        // As upstream's SetGitModule: unregistered from the dashboard before the repository, and back to the dashboard.
        _plugin.Calls.Should().Equal(
            "register ",
            "unregister ",
            $"register {_repo.Path}",
            $"unregister {_repo.Path}",
            "register ",
            "unregister ");
    }

    [AvaloniaTest]
    public void Plugins_are_registered_with_the_active_browse_window_only()
    {
        MainWindow first = NewWindow();
        first.Show();
        WaitForPluginItem(first);
        Open(first, _repo.Path);
        WaitUntil(() => _plugin.Calls.Contains($"register {_repo.Path}"));
        using TestRepository other = new();
        MainWindow second = NewWindow();
        second.Show();
        WaitForPluginItem(second);
        Open(second, other.Path);
        first.Activate();
        Dispatcher.UIThread.RunJobs();
        _plugin.Commands!.Module.WorkingDir.Should().StartWith(_repo.Path);
        _plugin.Calls.Clear();

        // Upstream's plugins are shared and some keep the last host (BackgroundFetch, GitHub3): one window holds them.
        second.Activate();
        Dispatcher.UIThread.RunJobs();
        _plugin.Calls.Should().Equal($"unregister {_repo.Path}", $"register {other.Path}");
        _plugin.Commands!.Module.WorkingDir.Should().StartWith(other.Path);

        // Closing the window that holds them hands them to the window left.
        _plugin.Calls.Clear();
        second.Close();
        _plugin.Calls.Should().Equal($"unregister {other.Path}", $"register {_repo.Path}");
    }

    [AvaloniaTest]
    public void Plugins_follow_a_window_a_browse_window_owns_when_it_becomes_active()
    {
        MainWindow first = NewWindow();
        first.Show();
        WaitForPluginItem(first);
        Open(first, _repo.Path);
        using TestRepository other = new();
        MainWindow second = NewWindow();
        second.Show();
        WaitForPluginItem(second);
        Open(second, other.Path);
        second.Activate();
        Dispatcher.UIThread.RunJobs();
        _plugin.Commands!.Module.WorkingDir.Should().StartWith(other.Path);

        // The commit window raises its browse window's plugin events, so activating it moves the plugins there.
        Window owned = new();
        owned.Show(first);
        owned.Activate();
        Dispatcher.UIThread.RunJobs();

        _plugin.Commands!.Module.WorkingDir.Should().StartWith(_repo.Path);
    }

    [AvaloniaTest]
    public void A_plugin_can_stop_the_commit_window_from_opening_and_hears_when_it_closes()
    {
        MainWindow window = NewWindow();
        window.Show();
        WaitForPluginItem(window);
        Open(window, _repo.Path);
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        WaitUntil(() => Find<Button>(window, "CommitDialogButton").IsEnabled);

        _plugin.CancelCommit = true;
        Click(window, "CommitDialogButton");
        Dispatcher.UIThread.RunJobs();
        window.OwnedWindows.OfType<CommitWindow>().Should().BeEmpty();

        _plugin.CancelCommit = false;
        Click(window, "CommitDialogButton");
        WaitUntil(() => window.OwnedWindows.OfType<CommitWindow>().Any());
        window.OwnedWindows.OfType<CommitWindow>().Single().Close();

        _plugin.Calls.Should().ContainInOrder("pre commit", "pre commit", "post commit True");
    }

    [AvaloniaTest]
    public void Plugin_settings_are_edited_on_the_plugins_tab_and_the_plugin_hears_about_it()
    {
        MainWindow window = NewWindow();
        window.Show();
        WaitForPluginItem(window);

        Click(window, "PluginSettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        settings.GoToPage(settings.PageTree[2].Children[0]);
        Find<TabControl>(settings, "Tabs").SelectedItem.Should().Be(Find<TabItem>(settings, "PluginsTab"));
        settings.SelectedPluginEditor!.Title.Should().Be(RecordingPlugin.PluginName);
        // The settings' editors are the page's items, made by its layout.
        settings.UpdateLayout();
        TextBox arguments = Find<StackPanel>(settings, "PluginSettingsPanel").GetLogicalDescendants()
            .OfType<TextBox>().First();
        arguments.Text = "fetch --prune";
        CheckBox enabled = Find<StackPanel>(settings, "PluginSettingsPanel").GetLogicalDescendants()
            .OfType<CheckBox>().Single();
        enabled.IsChecked = true;
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        TestAppBuilder.PluginSettings.Values.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            [$"{RecordingPlugin.PluginId}.Arguments"] = "fetch --prune",
            [$"{RecordingPlugin.PluginId}.Enabled"] = "true",
        });
        WaitUntil(() => _plugin.Calls.Contains("post settings True"));
    }

    [AvaloniaTest]
    public void Plugin_settings_are_edited_at_the_chosen_settings_source()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        WaitForPluginItem(window);

        Click(window, "PluginSettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        settings.GoToPage(settings.PageTree[2].Children[0]);
        settings.UpdateLayout();
        SettingsSourceHeader levels = settings.SourceHeaderOf(Find<TabItem>(settings, "PluginsTab"));
        levels.Levels.Should().Equal(
            SettingLevel.Effective, SettingLevel.Local, SettingLevel.Distributed, SettingLevel.Global);
        Find<StackPanel>(settings, "PluginSettingsPanel").IsEffectivelyEnabled.Should()
            .BeFalse("upstream shows the effective settings read-only");
        levels.Level = SettingLevel.Local;
        settings.UpdateLayout();
        Find<StackPanel>(settings, "PluginSettingsPanel").GetLogicalDescendants().OfType<TextBox>().First().Text =
            "local only";
        // OK is off while git config is read, which saving would write blanks over.
        WaitUntil(() => settings.IsGitConfigLoaded);
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        AppServices.PluginSettings.Open(_repo.Path, SettingLevel.Local)
            .GetValue($"{RecordingPlugin.PluginId}.Arguments").Should().Be("local only");
        TestAppBuilder.PluginSettings.Values.Should().BeEmpty();
    }

    [AvaloniaTest]
    public void The_plugins_tab_lists_plugin_files_that_could_not_be_loaded_with_the_reason()
    {
        AppServices.Plugins = new FixedPluginCatalog(_plugin)
        {
            Skipped =
            [
                new SkippedPlugin("GitExtensions.Old.dll", "/plugins/GitExtensions.Old.dll", "Built for Windows.")
            ],
        };
        MainWindow window = NewWindow();
        window.Show();
        WaitForPluginItem(window);

        Click(window, "PluginSettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        IReadOnlyList<SettingsPageNode> plugins = settings.PageTree[2].Children;
        plugins.Select(node => node.Title).Should()
            .Equal(RecordingPlugin.PluginName, "GitExtensions.Old.dll (not loaded)");
        settings.GoToPage(plugins[1]);

        Find<TextBlock>(settings, "PluginTitleText").Text.Should().Be("GitExtensions.Old.dll");
        Find<StackPanel>(settings, "PluginSettingsPanel").GetLogicalDescendants().OfType<TextBlock>()
            .Select(text => text.Text).Should().Contain("This plugin is not loaded. Built for Windows.");
        settings.Close();
    }

    [AvaloniaTest]
    public void A_plugin_asking_for_a_dialog_the_app_does_not_have_gets_an_error_not_a_crash()
    {
        MainWindow window = NewWindow();
        window.Show();
        MenuItem item = WaitForPluginItem(window);
        Open(window, _repo.Path);

        // A WinForms form, which the new shell cannot show; every Start...Dialog has its window.
        _plugin.OnExecute = args =>
        {
            args.GitUICommands.ShowModelessForm(args.OwnerForm, requiresValidWorkingDir: false, preEvent: null,
                postEvent: null, () => new System.Windows.Forms.Form());
            return false;
        };

        UiClicks.Raise(item, MenuItem.ClickEvent);

        WaitUntil(() => window.OwnedWindows.OfType<ErrorWindow>().Any());
    }

    [AvaloniaTest]
    public async Task A_plugin_that_failed_to_load_shows_its_error_and_OK_copies_it()
    {
        FailedPlugin failed = new(new InvalidOperationException("broken plugin"));
        TestAppBuilder.UsePlugins(_plugin, failed);
        MainWindow window = NewWindow();
        window.Show();
        WaitForPluginItem(window);
        MenuItem item = Find<MenuItem>(window, "PluginsMenu").Items.OfType<MenuItem>().Single(entry => entry.Tag == failed);

        UiClicks.Raise(item, MenuItem.ClickEvent);

        WaitUntil(() => window.OwnedWindows.OfType<MessageBoxWindow>().Any());
        MessageBoxWindow box = window.OwnedWindows.OfType<MessageBoxWindow>().Single();
        box.Title.Should().Be("Plugin loading failure");
        Find<TextBlock>(box, "MessageText").Text.Should().Contain("broken plugin").And.EndWith("Copy error details to clipboard?");
        box.GetLogicalDescendants().OfType<Button>().Single(button => button.Name == "OKButton")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        // The details reach the clipboard after the box is closed, so it is read until they are there.
        DateTime deadline = DateTime.UtcNow + _timeout;
        while (await ClipboardTextAsync(window) != failed.Error)
        {
            DateTime.UtcNow.Should().BeBefore(deadline, "the error details are copied to the clipboard");
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(20);
        }
    }

    [AvaloniaTest]
    public void A_plugin_reads_the_selected_commit_and_goes_to_a_ref_through_BrowseRepo()
    {
        MainWindow window = NewWindow();
        window.Show();
        MenuItem item = WaitForPluginItem(window);
        Open(window, _repo.Path);
        WaitUntil(() => item.IsEnabled);
        ListBox commits = Find<ListBox>(window, "CommitList");
        commits.SelectedItem = commits.Items.OfType<Core.CommitHistory.CommitListItem>().Single(row => row.Row.Subject == "first");
        WaitUntil(() => window.SelectedRevisions is [{ Subject: "first" }]);
        GitUIPluginInterfaces.GitRevision? selected = null;
        _plugin.OnExecute = args =>
        {
            selected = args.GitUICommands.BrowseRepo!.GetLatestSelectedRevision();
            args.GitUICommands.BrowseRepo.GoToRef("HEAD", showNoRevisionMsg: true);
            return false;
        };

        UiClicks.Raise(item, MenuItem.ClickEvent);

        selected.Should().NotBeNull();
        selected!.Subject.Should().Be("first");
        selected.ParentIds.Should().BeEmpty();
        selected.ObjectId.ToString().Should().Be(_repo.Run("rev-parse", "HEAD~1").Trim());
        WaitUntil(() => window.SelectedRevisions is [{ Subject: "second" }]);
    }

    [AvaloniaTest]
    public void A_plugins_stash_save_runs_the_stash_and_answers_once_it_is_done()
    {
        MainWindow window = NewWindow();
        window.Show();
        WaitForPluginItem(window);
        Open(window, _repo.Path);
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");

        // The call waits until the process window has closed, and that stays open when git fails: closed here, so that a
        // failure tells git's message instead of stopping the run.
        string output = "";
        using IDisposable closer = Window.WindowOpenedEvent.AddClassHandler<ProcessWindow>((process, _) =>
            process.ViewModel.PropertyChanged += (_, _) =>
            {
                if (process.ViewModel.StateImage == "StatusBadgeError" && output.Length == 0)
                {
                    output = string.Join(Environment.NewLine, process.ViewModel.OutputLines.Prepend("git failed:"));
                    Dispatcher.UIThread.Post(process.Close);
                }
            });

        bool stashed = _plugin.Commands!.StashSave(owner: null, includeUntrackedFiles: false, message: "from a plugin");

        output.Should().BeEmpty();
        stashed.Should().BeTrue();

        _repo.Run("stash", "list").Should().Contain("from a plugin");
        File.ReadAllText(Path.Combine(_repo.Path, "a.txt")).Should().NotBe("changed");
    }

    [AvaloniaTest]
    public void A_plugins_dialog_answers_with_the_dialog_once_it_has_closed()
    {
        MainWindow window = NewWindow();
        window.Show();
        WaitForPluginItem(window);
        Open(window, _repo.Path);

        // The call waits in a nested frame, as upstream's ShowDialog: the dialog is cancelled from within it.
        bool opened = false;
        using IDisposable closer = Window.WindowOpenedEvent.AddClassHandler<CreateTagWindow>((tag, _) =>
        {
            opened = true;
            Dispatcher.UIThread.Post(tag.Close);
        });

        _plugin.Commands!.StartCreateTagDialog().Should().BeFalse("the dialog was cancelled");

        opened.Should().BeTrue();
    }

    [AvaloniaTest]
    public void A_plugins_RunCommand_runs_the_verb_on_the_open_repository()
    {
        MainWindow window = NewWindow();
        window.Show();
        WaitForPluginItem(window);
        Open(window, _repo.Path);

        _plugin.Commands!.RunCommand(["gitex", "commit", "--quiet"]).Should().BeTrue("nothing to commit is no failure");
        _plugin.Commands.RunCommand(["gitex"]).Should().BeFalse("without a verb there is nothing to run");
    }

    [AvaloniaTest]
    public void A_plugins_browse_dialog_is_another_browse_window_on_the_repository()
    {
        MainWindow window = NewWindow();
        window.Show();
        WaitForPluginItem(window);
        Open(window, _repo.Path);
        using TestRepository other = new();
        MainWindow? opened = null;
        using IDisposable watch = Window.WindowOpenedEvent.AddClassHandler<MainWindow>((browse, _) => opened = browse);

        _plugin.Commands!.WithWorkingDirectory(other.Path).StartBrowseDialog(owner: null).Should().BeTrue();

        WaitUntil(() => opened is { IsBusy: false, OpenRepositoryPath: not null });
        opened!.Should().NotBeSameAs(window);
        opened.OpenRepositoryPath.Should().StartWith(other.Path);
        window.OpenRepositoryPath.Should().StartWith(_repo.Path, "the plugin's window stays on its repository");
    }

    [AvaloniaTest]
    public void A_plugin_can_open_the_clone_dialog_on_a_url()
    {
        const string url = "https://example.com/owner/project.git";
        MainWindow window = NewWindow();
        window.Show();
        MenuItem item = WaitForPluginItem(window);
        Open(window, _repo.Path);
        _plugin.OnExecute = args => args.GitUICommands.StartCloneDialog(args.OwnerForm, url);

        UiClicks.Raise(item, MenuItem.ClickEvent);

        WaitUntil(() => window.OwnedWindows.OfType<CloneWindow>().Any());
        CloneWindow clone = window.OwnedWindows.OfType<CloneWindow>().Single();
        WaitUntil(() => clone.FindControl<ComboBox>("FromBox")!.Text == url);
        clone.Close();
    }

    [AvaloniaTest]
    public void A_change_notice_from_a_background_thread_reaches_the_plugins_on_the_UI_thread()
    {
        MainWindow window = NewWindow();
        window.Show();
        WaitForPluginItem(window);
        Open(window, _repo.Path);

        Thread notifier = new(() => _plugin.Commands!.RepoChangedNotifier.Notify());
        notifier.Start();
        notifier.Join();

        WaitUntil(() => _plugin.Calls.Contains("repository changed on UI thread"));
    }

    [AvaloniaTest]
    public void Upstreams_plugins_load_with_upstreams_host_from_the_plugins_folder()
    {
        // The plugins built for the new shell are copied into Plugins next to the app, and so next to these tests.
        string[] names = ["GitExtensions.Plugins.BackgroundFetch", "GitExtensions.Plugins.AutoCompileSubmodules"];
        Assembly[] assemblies =
        [
            .. names.Select(name =>
                Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "Plugins", name, name + ".dll")))
        ];

        // With assemblies, Initialise looks up a resource while upstream's handler is subscribed and not yet guarded. Off
        // Windows, under any culture that asks for a satellite (en-NL does), that overflows the stack (seam S8). The app
        // never passes assemblies, so it is only this test that has to avoid the satellite request.
        ResolveEventHandler upstreamResolve = PluginAssemblyResolve.UpstreamHandler();
        CultureInfo uiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        try
        {
            ManagedExtensibility.Initialise(assemblies);
        }
        finally
        {
            CultureInfo.CurrentUICulture = uiCulture;
        }

        PluginAssemblyResolve.Replace(upstreamResolve);

        IReadOnlyList<IGitPlugin> plugins = PluginLoader.Load(ManagedExtensibility.GetExports<IGitPlugin>());

        // Each constructs: what they use of the shared core (e.g. ResourceManager's TranslationString) ships with the app.
        plugins.Should().NotContain(plugin => plugin is FailedPlugin);
        plugins.Should().Contain(plugin => plugin.Name == "Auto compile submodules");
        IGitPlugin fetch = plugins.Should().ContainSingle(plugin => plugin.Name == "Periodic background fetch").Subject;
        fetch.Should().BeAssignableTo<IGitPluginForRepository>();
        fetch.GetType().Assembly.GetManifestResourceNames().Should().Contain("GitExtensions.Xplat.PluginIcon.png");
        new PluginSettingsEditor(fetch, new InMemorySettingsSource()).Rows.Select(row => row.Kind).Should().Equal(
            PluginSettingKind.Text,
            PluginSettingKind.Number,
            PluginSettingKind.Bool,
            PluginSettingKind.Bool,
            PluginSettingKind.Bool,
            PluginSettingKind.Note);
    }

    [AvaloniaTest]
    public void A_script_with_a_plugin_command_runs_the_plugin()
    {
        TestAppBuilder.Scripts.Save(
        [
            new ScriptDefinition
            {
                Name = "Record", Command = "{plugin:RECORDER}", OnEvent = ScriptEvent.ShowInUserMenuBar, Enabled = true,
            },
        ]);
        MainWindow window = NewWindow();
        window.Show();
        WaitForPluginItem(window);
        Open(window, _repo.Path);
        Panel scripts = Find<Panel>(window, "UserScriptsPanel");

        UiClicks.Raise(scripts.Children.OfType<Button>().Single(), Button.ClickEvent);

        WaitUntil(() => _plugin.ExecutedIn.Count == 1);
        _plugin.ExecutedIn.Should().Equal(_repo.Path);
    }

    [AvaloniaTest]
    public async Task An_upstream_message_box_waits_for_the_answer_on_the_UI_thread_and_from_a_background_thread()
    {
        Window owner = new();
        owner.Show();
        List<string> seen = [];

        // A safety net: a box still open after the timeout is closed, so a failure cannot hang the test run.
        DispatcherTimer.RunOnce(() =>
        {
            seen.Add("timeout");
            foreach (MessageBoxWindow open in owner.OwnedWindows.OfType<MessageBoxWindow>().ToList())
            {
                open.Close();
            }
        }, _timeout);
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                MessageBoxWindow box = owner.OwnedWindows.OfType<MessageBoxWindow>().Single();
                seen.Add(box.Title!);
                box.GetLogicalDescendants().OfType<Button>().Single(button => button.Name == "NoButton")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            catch (Exception ex)
            {
                seen.Add(ex.Message);
            }
        });

        System.Windows.Forms.DialogResult onUiThread = MessageBoxHost.Show(new WindowOwner(owner), "Build it?", "Build",
            System.Windows.Forms.MessageBoxButtons.YesNoCancel, System.Windows.Forms.MessageBoxIcon.Question,
            System.Windows.Forms.MessageBoxDefaultButton.Button1);

        seen.Should().Equal("Build");
        onUiThread.Should().Be(System.Windows.Forms.DialogResult.No);

        // From a background thread the box opens on the UI thread; the timer closes it from inside the box's frame.
        DispatcherTimer closer = new() { Interval = TimeSpan.FromMilliseconds(50) };
        closer.Tick += (_, _) =>
        {
            foreach (MessageBoxWindow open in owner.OwnedWindows.OfType<MessageBoxWindow>().ToList())
            {
                seen.Add(open.Title!);
                open.Close();
            }
        };
        closer.Start();
        owner.Activate();
        Task<System.Windows.Forms.DialogResult> fromBackground = Task.Run(() => MessageBoxHost.Show(
            new WindowOwner(owner), "Failed", "", System.Windows.Forms.MessageBoxButtons.OK,
            System.Windows.Forms.MessageBoxIcon.Error, System.Windows.Forms.MessageBoxDefaultButton.Button1));
        WaitUntil(() => fromBackground.IsCompleted);
        closer.Stop();

        // As WinForms: closing a box that has only OK answers OK.
        seen.Should().Equal("Build", "Git Extensions");
        (await fromBackground).Should().Be(System.Windows.Forms.DialogResult.OK);
    }

    private static MainWindow NewWindow() =>
        new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));

    private static MenuItem WaitForPluginItem(MainWindow window)
    {
        MenuItem menu = Find<MenuItem>(window, "PluginsMenu");
        WaitUntil(() => menu.Items.OfType<MenuItem>().Any(item => item.Tag is RecordingPlugin));
        return menu.Items.OfType<MenuItem>().Single(item => item.Tag is RecordingPlugin);
    }

    private static void Open(MainWindow window, string path)
    {
        window.OpenRepository(path);
        WaitUntil(() => !window.IsBusy);
    }

    private static void Click(Window window, string name)
    {
        Control control = Find<Control>(window, name);
        RoutedEvent click = control is MenuItem ? MenuItem.ClickEvent : Button.ClickEvent;
        UiClicks.Raise(control, click);
    }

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

    /// <summary>
    ///  Records what the host does with a plugin, in the order it happens.
    /// </summary>
    private sealed class RecordingPlugin : GitPluginBase, IGitPluginForRepository
    {
        public const string PluginName = "Recorder";

        public static readonly Guid PluginId = new("0B7F5E7E-6A55-4B0B-9D2C-3C2B9E1A7F10");

        private readonly StringSetting _arguments = new("Arguments", "fetch --all");
        private readonly BoolSetting _enabled = new("Enabled", false);

        public RecordingPlugin()
            : base(hasSettings: true)
        {
            Id = PluginId;
            Name = PluginName;
            Description = PluginName;
        }

        public List<string> Calls { get; } = [];

        public List<string> ExecutedIn { get; } = [];

        public bool CancelCommit { get; set; }

        public Func<GitUIEventArgs, bool>? OnExecute { get; set; }

        public IGitUICommands? Commands { get; private set; }

        public override IEnumerable<ISetting> GetSettings() => [_arguments, _enabled];

        public override void Register(IGitUICommands gitUiCommands)
        {
            Commands = gitUiCommands;
            Calls.Add($"register {Folder(gitUiCommands.Module)}");
            gitUiCommands.PreCommit += OnPreCommit;
            gitUiCommands.PostCommit += OnPostCommit;
            gitUiCommands.PostSettings += OnPostSettings;
            gitUiCommands.PostRepositoryChanged += OnRepositoryChanged;
        }

        public override void Unregister(IGitUICommands gitUiCommands)
        {
            Calls.Add($"unregister {Folder(gitUiCommands.Module)}");
            gitUiCommands.PreCommit -= OnPreCommit;
            gitUiCommands.PostCommit -= OnPostCommit;
            gitUiCommands.PostSettings -= OnPostSettings;
            gitUiCommands.PostRepositoryChanged -= OnRepositoryChanged;
        }

        public override bool Execute(GitUIEventArgs args)
        {
            ExecutedIn.Add(Folder(args.GitModule));
            return OnExecute?.Invoke(args) ?? false;
        }

        // The module's folder as the tests name it: no trailing separator, empty for the dashboard.
        private static string Folder(IGitModule module)
            => module.WorkingDir.Length == 0 ? "" : Path.TrimEndingDirectorySeparator(module.WorkingDir);

        private void OnPreCommit(object? sender, GitUIEventArgs e)
        {
            Calls.Add("pre commit");
            e.Cancel = CancelCommit;
        }

        private void OnPostCommit(object? sender, GitUIPostActionEventArgs e) =>
            Calls.Add($"post commit {e.ActionDone}");

        private void OnPostSettings(object? sender, GitUIPostActionEventArgs e) =>
            Calls.Add($"post settings {e.ActionDone}");

        private void OnRepositoryChanged(object? sender, GitUIEventArgs e)
            => Calls.Add(Dispatcher.UIThread.CheckAccess() ? "repository changed on UI thread" : "repository changed");
    }

    private static async Task<string?> ClipboardTextAsync(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        Task<string?> text = TopLevel.GetTopLevel(window)!.Clipboard!.TryGetTextAsync();
        WaitUntil(() => text.IsCompleted);
        return await text;
    }
}
