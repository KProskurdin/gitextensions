using Avalonia;
using Avalonia.Platform;
using Avalonia.Styling;
using GitExtensions.Xplat.Core.Settings;
using GitExtUtils.GitUI.Theming;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Applies the theme preference to the running app: loads the upstream theme's colors (<see cref="IAppThemeService"/>),
///  hands them to <see cref="ThemeBrushes"/>, and sets Avalonia's light or dark variant to match the theme. With
///  "follow the operating system" the colors are loaded again whenever the system switches between light and dark.
/// </summary>
public static class ThemeApplier
{
    private static bool _followsSystem;
    private static bool _listening;

    /// <summary>
    ///  Raised after new theme colors are in <see cref="ThemeBrushes"/>, so views that cached brushes rebuild them.
    /// </summary>
    public static event EventHandler? Changed;

    /// <summary>
    ///  The message when the chosen theme could not be read and upstream's default theme is used instead.
    /// </summary>
    public static string? LastError { get; private set; }

    public static void Apply(IAppPreferences preferences)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        _followsSystem = preferences.Theme == ThemeId.WindowsAppColorModeId;
        if (!_listening && app.PlatformSettings is { } platform)
        {
            _listening = true;
            platform.ColorValuesChanged += (_, _) =>
            {
                if (_followsSystem)
                {
                    Apply(AppServices.Preferences);
                }
            };
        }

#pragma warning disable SYSLIB5002 // WinForms switches this on in dark mode; without WinForms the app does it itself.
        // A theme's own defaults are the light system colors: the ones of a dark theme in use would make it dark too.
        System.Drawing.SystemColors.UseAlternativeColorSet = false;
        AppThemeColors colors =
            AppServices.Themes.Load(preferences.Theme, preferences.ThemeVariations, SystemIsDark(app));
        LastError = colors.Error;

        // Upstream's color helpers fall back to the system colors for what the theme leaves out, such as the window text.
        System.Drawing.SystemColors.UseAlternativeColorSet = colors.IsDark;
#pragma warning restore SYSLIB5002
        ThemeBrushes.Use(colors);
        GitUI.Theming.AppColorExtension.ThemeColors = colors.Get;
        GitUI.Theming.AppColorExtension.IsDark = colors.IsDark;

        // Upstream's color helpers read the theme from here: DimColor blends with its editor background, GetTextColor starts
        // from its text color. Without this they use the light default theme, whatever the theme is.
        if (colors.Theme is { } theme)
        {
            ColorHelper.ThemeSettings = new ThemeSettings(theme, colors.InvariantTheme, [.. preferences.ThemeVariations],
                useSystemVisualStyle: false);
        }

        app.RequestedThemeVariant = colors.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;

        // Upstream's panel, editor, line number and selection colors: windows and panels, the diff and file views, their
        // line numbers, and the selected lines of a diff.
        SetBrush(app, PanelBackgroundKey, colors.Get(AppColor.PanelBackground));
        SetBrush(app, EditorBackgroundKey, colors.Get(AppColor.EditorBackground));
        SetBrush(app, LineNumberBackgroundKey, colors.Get(AppColor.LineNumberBackground));
        SetBrush(app, SelectionKey, colors.Get(AppColor.Selection));

        // Upstream's OtherColors.PanelBorderColor and BackgroundColor, read again for the current theme: the line around the
        // panels of the browse and commit windows, and what shows between the commit window's.
        SetBrush(app, PanelBorderKey, System.Drawing.Color.FromArgb(224, 224, 224).AdaptBackColor());
        SetBrush(app, PanelGapKey, System.Drawing.Color.FromArgb(251, 251, 251).AdaptBackColor());

        // Upstream's system color overrides, where the theme sets them, on the Fluent resources that play their part: the
        // window text, the highlight (Fluent's accent, which selections and focus use) and the disabled text.
        Override(app, TextKey, colors.Get(System.Drawing.KnownColor.WindowText), brush: true);

        // WinForms' disabled labels, buttons and check boxes are paler in light mode than GrayText, which its boxes have.
        System.Drawing.Color disabledText = colors.IsDark
            ? colors.Get(System.Drawing.KnownColor.GrayText)
            : System.Drawing.Color.FromArgb(0xA0, 0xA0, 0xA0);
        Override(app, DisabledTextKey, disabledText, brush: true);
        System.Drawing.Color disabledMark = colors.IsDark
            ? System.Drawing.Color.Empty
            : System.Drawing.Color.FromArgb(0xC3, 0xC3, 0xC3);
        foreach (string key in _disabledMarkKeys)
        {
            Override(app, key, disabledMark, brush: true);
        }

        Override(app, AccentKey, colors.Get(System.Drawing.KnownColor.Highlight), brush: false);

        // Upstream's revision grid rows (RevisionDataGridView): the system highlight for the selected row, the
        // InactiveSelectionHighlight while the grid has no focus, AuthoredHighlight for the author's commits, every other
        // row a shade darker than the panel, and the commit body in the gray text color.
        System.Drawing.Color panel = colors.Get(AppColor.PanelBackground) is { IsEmpty: false } themedPanel
            ? themedPanel
            : colors.IsDark
                ? System.Drawing.Color.FromArgb(0x20, 0x20, 0x20)
                : SystemColor(colors, System.Drawing.KnownColor.Control);
        SetBrush(app, GridSelectionKey, SystemColor(colors, System.Drawing.KnownColor.Highlight));

        // Upstream's lists take ControlText in dark mode, as WinForms' boxes do, whose HighlightText is black there.
        SetBrush(app, GridSelectionTextKey, SystemColor(colors, colors.IsDark
            ? System.Drawing.KnownColor.ControlText
            : System.Drawing.KnownColor.HighlightText));
        SetBrush(app, GridInactiveSelectionKey, colors.Get(AppColor.InactiveSelectionHighlight));
        SetBrush(app, AuthoredHighlightKey, colors.Get(AppColor.AuthoredHighlight));
        SetBrush(app, AlternateRowKey, panel.MakeDarkerBy(colors.IsDark ? -0.018 : 0.025));
        SetBrush(app, GridBodyKey, SystemColor(colors, System.Drawing.KnownColor.GrayText));

        // Upstream's MultilineIndicator: the window text color at an alpha of 32 behind three dots at 128.
        System.Drawing.Color windowText = SystemColor(colors, System.Drawing.KnownColor.WindowText);
        SetBrush(app, GridMultilineIndicatorKey, System.Drawing.Color.FromArgb(32, windowText));
        SetBrush(app, GridMultilineIndicatorDotKey, System.Drawing.Color.FromArgb(128, windowText));

        // Upstream's RevisionDataGridView colors for "Draw non relatives text gray", fixed per light and dark mode.
        SetBrush(app, GridNonRelativeTextKey, colors.IsDark
            ? System.Drawing.Color.FromArgb(192, 192, 192)
            : SystemColor(colors, System.Drawing.KnownColor.GrayText));
        SetBrush(app, GridNonRelativeSelectedTextKey, colors.IsDark
            ? System.Drawing.Color.FromArgb(235, 235, 215)
            : System.Drawing.Color.FromArgb(188, 188, 188));
        SetBrush(app, GridNonRelativeBodyKey, colors.IsDark
            ? System.Drawing.Color.FromArgb(130, 130, 130)
            : System.Drawing.Color.FromArgb(152, 152, 152));
        SetBrush(app, GridNonRelativeSelectedBodyKey, colors.IsDark
            ? System.Drawing.Color.FromArgb(170, 170, 150)
            : System.Drawing.Color.FromArgb(161, 161, 161));

        // Upstream's commit info (CommitInfo): on the window color, the message on a panel 4% darker.
        System.Drawing.Color window = SystemColor(colors, System.Drawing.KnownColor.Window);
        SetBrush(app, CommitInfoBackgroundKey, window);
        SetBrush(app, CommitMessageBackgroundKey, window.MakeDarkerBy(0.04));

        // Upstream's GitExtensionsDialog: the button strip a shade lighter than ControlLight, under a line a shade darker.
        System.Drawing.Color controlLight = SystemColor(colors, System.Drawing.KnownColor.ControlLight);
        SetBrush(app, DialogFooterKey, controlLight.MakeDarkerBy(-0.04));
        SetBrush(app, DialogFooterLineKey, controlLight.MakeDarkerBy(0.04));

        // The blue of a Windows task dialog's heading (its main instruction), readable on the panel.
        SetBrush(app, DialogHeadingKey, System.Drawing.Color.FromArgb(0, 51, 153).AdaptForeColor(panel));

        // The gray behind a command's output in upstream's process dialog.
        SetBrush(app, ProcessOutputKey, System.Drawing.Color.FromArgb(208, 208, 208).AdaptBackColor());

        // Upstream's buttons (WinForms' themed Button): nearly white with a thin gray border, a pale highlight fill with a
        // border in the highlight color under the pointer, and the Control color with gray text when disabled. Fluent's
        // own are filled gray; its resources are replaced, so every Button, DropDownButton and the like follows.
        System.Drawing.Color control = SystemColor(colors, System.Drawing.KnownColor.Control);
        System.Drawing.Color highlight = SystemColor(colors, System.Drawing.KnownColor.Highlight);
        System.Drawing.Color buttonFace = colors.IsDark ? control.MakeDarkerBy(-0.06) : window.MakeDarkerBy(0.008);
        System.Drawing.Color buttonBorder = colors.IsDark ? control.MakeDarkerBy(-0.2) : controlLight.MakeDarkerBy(0.08);
        System.Drawing.Color grayText = SystemColor(colors, System.Drawing.KnownColor.GrayText);
        SetBrush(app, "ButtonBackground", buttonFace);
        SetBrush(app, "ButtonBorderBrush", buttonBorder);
        SetBrush(app, "ButtonBackgroundPointerOver", Blend(highlight, buttonFace, 0.12));
        SetBrush(app, "ButtonBorderBrushPointerOver", highlight);
        SetBrush(app, "ButtonBackgroundPressed", Blend(highlight, buttonFace, 0.25));
        SetBrush(app, "ButtonBorderBrushPressed", highlight);
        SetBrush(app, "ButtonBackgroundDisabled", colors.IsDark ? control : window.MakeDarkerBy(0.024));
        SetBrush(app, "ButtonBorderBrushDisabled", colors.IsDark ? controlLight : window.MakeDarkerBy(0.086));
        SetBrush(app, "ButtonForegroundDisabled", disabledText.IsEmpty ? grayText : disabledText);
        SetBrush(app, DefaultButtonBorderKey, highlight);

        // Forms, and the lists, trees, tab pages and boxes on them, which Fluent makes half transparent.
        SetBrush(app, ControlBackgroundKey, control);
        SetBrush(app, WindowBackgroundKey, window);
        SetBrush(app, WorkspaceBackgroundKey, SystemColor(colors, System.Drawing.KnownColor.ControlDark));
        SetBrush(app, PatchListBackgroundKey, controlLight);
        foreach (string state in (string[])["", "PointerOver", "Focused", "Pressed"])
        {
            SetBrush(app, $"TextControlBackground{state}", window);
            SetBrush(app, $"ComboBoxBackground{state}", window);
            SetBrush(app, $"CalendarDatePickerBackground{state}", window);
        }

        // Upstream's disabled text boxes, combo boxes and date boxes: the Control color with the text in gray, still
        // readable. Fluent's are a dark gray block, and so are the arrows of a disabled number box.
        foreach (string prefix in (string[])["TextControl", "ComboBox", "CalendarDatePicker"])
        {
            SetBrush(app, $"{prefix}BackgroundDisabled", control);
            SetBrush(app, $"{prefix}BorderBrushDisabled", controlLight);
            SetBrush(app, $"{prefix}ForegroundDisabled", grayText);
        }

        // A date box that is off keeps its white face and frame.
        if (!colors.IsDark)
        {
            SetBrush(app, "CalendarDatePickerBackgroundDisabled", window);
        }

        SetBrush(app, "CalendarDatePickerTextForegroundDisabled", grayText);
        SetBrush(app, "CalendarDatePickerCalendarGlyphForegroundDisabled", grayText);
        SetBrush(app, "RepeatButtonBackgroundDisabled", System.Drawing.Color.Transparent);

        // Upstream's menus (WinForms' ProfessionalColorTable, whose mixes of the system colors these are): the strip under
        // the pictures shades from left to right and is part of the background here.
        System.Drawing.Color controlDark = SystemColor(colors, System.Drawing.KnownColor.ControlDark);
        System.Drawing.Color controlText = SystemColor(colors, System.Drawing.KnownColor.ControlText);
        SetMenuBackground(app, Blend(control, window, 0.2), Blend(control, window, 0.93), Blend(control, window, 0.15));
        SetBrush(app, "MenuFlyoutPresenterBorderBrush", Blend(controlText, controlDark, 0.2));
        SetBrush(app, MenuSeparatorKey, Blend(controlDark, window, 0.7));
        SetBrush(app, MenuCheckedBackgroundKey, Blend(highlight, window, 0.3));
        SetBrush(app, MenuCheckedBorderKey, highlight);

        // WinForms' tick is a dark gray picture, which it lightens in dark mode.
        SetBrush(app, MenuTickKey, colors.IsDark ? controlText : System.Drawing.Color.FromArgb(0x35, 0x35, 0x35));

        // The raised edge WinForms' system renderer draws around a toolbar's drop-down, two pixels wide.
        SetBrush(app, DropDownSeparatorKey, controlDark);
        app.Resources[DropDownEdgeShadowKey] = new Avalonia.Media.BoxShadows(
            Edge(EdgeWidth, SystemColor(colors, System.Drawing.KnownColor.ControlLight)),
            [
                Edge(-EdgeWidth, SystemColor(colors, System.Drawing.KnownColor.ControlDarkDark)),
                Edge(EdgeWidth * 2, SystemColor(colors, System.Drawing.KnownColor.ControlLightLight)),
                Edge(-EdgeWidth * 2, controlDark),
            ]);
        SetBrush(app, "MenuFlyoutItemForeground", controlText);
        SetBrush(app, "MenuFlyoutItemForegroundDisabled", grayText);

        // The system's edit and combo boxes: a pale frame with a darker bottom line, in the accent color with the focus. In
        // dark mode the frame is as gray as the buttons'.
        System.Drawing.Color frame = colors.IsDark ? buttonBorder : System.Drawing.Color.FromArgb(0xEC, 0xEC, 0xEC);
        System.Drawing.Color bottomLine = colors.IsDark ? buttonBorder : System.Drawing.Color.FromArgb(0x83, 0x83, 0x83);
        System.Drawing.Color focusLine = System.Drawing.Color.FromArgb(0x00, 0x67, 0xC0);
        foreach (string prefix in (string[])["TextControl", "ComboBox"])
        {
            SetFrame(app, $"{prefix}BorderBrush", frame, bottomLine);
            SetFrame(app, $"{prefix}BorderBrushPointerOver", frame, bottomLine);
        }

        // A number box has a whole frame, as before the visual styles.
        SetBrush(app, NumberBoxFrameKey, colors.IsDark ? buttonBorder : System.Drawing.Color.FromArgb(0xAB, 0xAD, 0xB3));

        // A combo box has a whole frame, darker when its text can be typed.
        SetBrush(app, ComboBoxFrameKey, colors.IsDark ? buttonBorder : System.Drawing.Color.FromArgb(0xD2, 0xD2, 0xD2));
        SetBrush(app, EditableComboBoxFrameKey, colors.IsDark ? buttonBorder : System.Drawing.Color.FromArgb(0x8D, 0x8D, 0x8D));
        SetFrame(app, "TextControlBorderBrushFocused", frame, focusLine);
        app.Resources[TextBoxFocusShadowKey] = new Avalonia.Media.BoxShadows(new Avalonia.Media.BoxShadow
        {
            IsInset = true, OffsetY = -FocusLineHeight,
            Color = Avalonia.Media.Color.FromRgb(focusLine.R, focusLine.G, focusLine.B),
        });
        SetBrush(app, TreeLineKey, Blend(controlText, window, 0.5));

        // WinForms' LinkLabel is plain blue; in dark mode the app's own is easier to read.
        System.Drawing.Color link = colors.IsDark ? System.Drawing.Color.Empty : System.Drawing.Color.Blue;
        Override(app, LinkKey, link, brush: true);
        SetBrush(app, InfoLinkKey, colors.IsDark
            ? SystemColor(colors, System.Drawing.KnownColor.ControlText)
            : System.Drawing.Color.FromArgb(0x00, 0x66, 0xCC));
        SetBrush(app, TextLinkKey, colors.IsDark
            ? System.Drawing.Color.FromArgb(0x4C, 0xA0, 0xE0)
            : System.Drawing.Color.FromArgb(0x00, 0x66, 0xCC));
        Override(app, "HyperlinkButtonForeground", link, brush: true);
        Override(app, "HyperlinkButtonForegroundPointerOver", link, brush: true);
        SetBrush(app, GroupBoxBorderKey, System.Drawing.Color.FromArgb(0xDC, 0xDC, 0xDC));

        // WinForms' tab headers: near the window's color, the chosen one nearer.
        SetBrush(app, TabHeaderKey, Blend(control, window, 0.8));
        SetBrush(app, TabHeaderSelectedKey, Blend(control, window, 0.4));
        SetBrush(app, TabBorderKey, colors.IsDark ? System.Drawing.Color.Black : Blend(controlText, control, 0.045));

        // The selected node of Explorer's trees, which upstream's are.
        System.Drawing.Color selectedNode = Blend(highlight, window, 0.2);
        SetBrush(app, "TreeViewItemBackgroundHot", Blend(highlight, window, 0.1));
        foreach (string state in (string[])["Selected", "SelectedPointerOver", "SelectedPressed"])
        {
            SetBrush(app, $"TreeViewItemBackground{state}", selectedNode);
            SetBrush(app, $"TreeViewItemBorderBrush{state}", Blend(highlight, window, 0.6));
            SetBrush(app, $"TreeViewItemForeground{state}", windowText);
        }

        // Upstream BlameControl's _commitHighlightColor, behind the lines of the commit under the mouse.
        SetBrush(app, BlameCommitHighlightKey, colors.IsDark
            ? (colors.Get(AppColor.EditorBackground) is { IsEmpty: false } editor ? editor : panel).MakeDarkerBy(-0.06)
            : controlLight);

        // Upstream's info labels (FormClone's location line): on the Info color, in the control text color, or in red made
        // readable on it for a problem (ColorHelper.AdaptForeColor).
        System.Drawing.Color info = SystemColor(colors, System.Drawing.KnownColor.Info);
        SetBrush(app, InfoBackgroundKey, info);
        SetBrush(app, InfoTextKey, SystemColor(colors, System.Drawing.KnownColor.ControlText));
        SetBrush(app, InfoErrorTextKey, System.Drawing.Color.Red.AdaptForeColor(info));

        // A problem shown on a window or panel (the "errorText" class): the red the windows used, readable on the panel.
        SetBrush(app, ErrorTextKey, System.Drawing.Color.Firebrick.AdaptForeColor(panel));

        // Upstream TextboxHotkey's keys that are in use already.
        SetBrush(app, KeyInUseTextKey, System.Drawing.Color.Red.AdaptForeColor(window));

        // Upstream's left panel search matches: on the Info color in the InfoText color.
        SetBrush(app, InfoSystemTextKey, SystemColor(colors, System.Drawing.KnownColor.InfoText));

        // Upstream's FormEditor warning panel (OtherColors.PanelMessageWarningColor, read again for the current theme), in
        // the control text color made readable on it (SetForeColorForBackColor).
        System.Drawing.Color warning = System.Drawing.Color.FromArgb(230, 99, 99).AdaptBackColor();
        SetBrush(app, WarningPanelKey, warning);
        SetBrush(app, WarningPanelTextKey,
            SystemColor(colors, System.Drawing.KnownColor.ControlText).AdaptForeColor(warning));

        ApplyDashboard(app, colors);
        Changed?.Invoke(null, EventArgs.Empty);
    }

    public const string PanelBackgroundKey = "PanelBackgroundBrush";
    public const string PanelBorderKey = "PanelBorderBrush";
    public const string PanelGapKey = "PanelGapBrush";
    public const string ControlBackgroundKey = "ControlBackgroundBrush";
    public const string WindowBackgroundKey = "WindowBackgroundBrush";
    public const string EditorBackgroundKey = "EditorBackgroundBrush";
    public const string LineNumberBackgroundKey = "LineNumberBackgroundBrush";
    public const string SelectionKey = "SelectionBackgroundBrush";
    public const string TextKey = "SystemControlForegroundBaseHighBrush";
    public const string DisabledTextKey = "SystemControlDisabledBaseMediumLowBrush";
    public const string AccentKey = "SystemAccentColor";
    public const string GridSelectionKey = "GridSelectionBrush";
    public const string GridSelectionTextKey = "GridSelectionTextBrush";
    public const string GridInactiveSelectionKey = "GridInactiveSelectionBrush";
    public const string AuthoredHighlightKey = "AuthoredHighlightBrush";
    public const string AlternateRowKey = "AlternateRowBrush";
    public const string GridBodyKey = "GridBodyBrush";
    public const string GridMultilineIndicatorKey = "GridMultilineIndicatorBrush";
    public const string GridMultilineIndicatorDotKey = "GridMultilineIndicatorDotBrush";
    public const string GridNonRelativeTextKey = "GridNonRelativeTextBrush";
    public const string GridNonRelativeSelectedTextKey = "GridNonRelativeSelectedTextBrush";
    public const string GridNonRelativeBodyKey = "GridNonRelativeBodyBrush";
    public const string GridNonRelativeSelectedBodyKey = "GridNonRelativeSelectedBodyBrush";
    public const string CommitInfoBackgroundKey = "CommitInfoBackgroundBrush";
    public const string CommitMessageBackgroundKey = "CommitMessageBackgroundBrush";
    public const string BlameCommitHighlightKey = "BlameCommitHighlightBrush";
    public const string DialogFooterKey = "DialogFooterBrush";
    public const string DialogFooterLineKey = "DialogFooterLineBrush";
    public const string DialogHeadingKey = "DialogHeadingBrush";
    public const string ProcessOutputKey = "ProcessOutputBrush";
    public const string InfoBackgroundKey = "InfoBackgroundBrush";
    public const string InfoTextKey = "InfoTextBrush";
    public const string InfoErrorTextKey = "InfoErrorTextBrush";
    public const string InfoSystemTextKey = "InfoSystemTextBrush";
    public const string ErrorTextKey = "ErrorTextBrush";
    public const string KeyInUseTextKey = "KeyInUseTextBrush";
    public const string WarningPanelKey = "WarningPanelBrush";
    public const string WarningPanelTextKey = "WarningPanelTextBrush";
    public const string DefaultButtonBorderKey = "DefaultButtonBorderBrush";
    public const string MenuSeparatorKey = "MenuSeparatorBrush";
    public const string MenuCheckedBackgroundKey = "MenuCheckedBackgroundBrush";
    public const string MenuCheckedBorderKey = "MenuCheckedBorderBrush";
    public const string MenuTickKey = "MenuTickBrush";
    public const string NumberBoxFrameKey = "NumberBoxFrameBrush";
    public const string DropDownSeparatorKey = "DropDownSeparatorBrush";
    public const string DropDownEdgeShadowKey = "DropDownEdgeShadow";
    public const string GroupBoxBorderKey = "GroupBoxBorderBrush";
    public const string TreeLineKey = "TreeLineBrush";
    public const string LinkKey = "SystemControlHyperlinkTextBrush";

    // The links in texts (WinForms' RichTextBox, whose are not blue in dark mode) and in Windows' task dialogs.
    public const string InfoLinkKey = "InfoLinkBrush";
    public const string TextLinkKey = "TextLinkBrush";
    public const string TabHeaderKey = "TabHeaderBrush";

    // The part of a table without rows (WinForms' DataGridView.BackgroundColor), and upstream's of its patch list.
    public const string WorkspaceBackgroundKey = "WorkspaceBackgroundBrush";
    public const string PatchListBackgroundKey = "PatchListBackgroundBrush";
    public const string TabHeaderSelectedKey = "TabHeaderSelectedBrush";
    public const string TabBorderKey = "TabBorderBrush";
    public const string TextBoxFocusShadowKey = "TextBoxFocusShadow";
    public const string ComboBoxFrameKey = "ComboBoxFrameBrush";
    public const string EditableComboBoxFrameKey = "EditableComboBoxFrameBrush";

    // Fluent's lines and fills of disabled check boxes and radio buttons.
    private static readonly string[] _disabledMarkKeys =
    [
        "CheckBoxCheckBackgroundStrokeUncheckedDisabled", "CheckBoxCheckBackgroundStrokeCheckedDisabled",
        "CheckBoxCheckBackgroundFillCheckedDisabled", "RadioButtonOuterEllipseStrokeDisabled",
        "RadioButtonOuterEllipseCheckedStrokeDisabled", "RadioButtonOuterEllipseCheckedFillDisabled",
    ];

    // The strip under a menu's pictures, from the menu's edge.
    private const double MenuImageStripWidth = 22;

    // One pixel at 150 %.
    private const double EdgeWidth = 0.67;

    private const double FocusLineHeight = 1;

    // Where the bottom line of a box starts, of its height; the sides darken there too.
    private const double BottomLineStart = 0.95;

    private static void SetMenuBackground(Application app, System.Drawing.Color stripStart, System.Drawing.Color stripEnd,
        System.Drawing.Color background)
        => app.Resources["MenuFlyoutPresenterBackground"] = new Avalonia.Media.LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(MenuImageStripWidth, 0, RelativeUnit.Absolute),
            GradientStops = { Stop(stripStart, 0), Stop(stripEnd, 1), Stop(background, 1) },
        }.ToImmutable();

    private static void SetFrame(Application app, string key, System.Drawing.Color frame, System.Drawing.Color bottomLine)
        => app.Resources[key] = new Avalonia.Media.LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { Stop(frame, 0), Stop(frame, BottomLineStart), Stop(bottomLine, BottomLineStart) },
        }.ToImmutable();

    // A line at the left and the top, or, with a negative width, at the right and the bottom.
    private static Avalonia.Media.BoxShadow Edge(double width, System.Drawing.Color color)
        => new()
        {
            IsInset = true, OffsetX = width, OffsetY = width,
            Color = Avalonia.Media.Color.FromArgb(color.A, color.R, color.G, color.B),
        };

    private static Avalonia.Media.GradientStop Stop(System.Drawing.Color color, double offset)
        => new(Avalonia.Media.Color.FromArgb(color.A, color.R, color.G, color.B), offset);

    // A system color as the theme sets it, else the system's (on Windows the user's, elsewhere Windows' defaults).
    private static System.Drawing.Color SystemColor(AppThemeColors colors, System.Drawing.KnownColor name)
        => colors.GetNonEmpty(name);

    // The app's values of the keys a theme overrides now (Avalonia keeps the platform's accent there), put back when a theme
    // without the override is applied. A key no theme overrides is left as it is.
    private static readonly Dictionary<string, object?> _systemValues = [];

    private static void Override(Application app, string key, System.Drawing.Color color, bool brush)
    {
        if (!color.IsEmpty)
        {
            if (!_systemValues.ContainsKey(key))
            {
                _systemValues[key] = app.Resources.TryGetValue(key, out object? value) ? value : null;
            }

            Avalonia.Media.Color themed = Avalonia.Media.Color.FromArgb(color.A, color.R, color.G, color.B);
            app.Resources[key] = brush ? new Avalonia.Media.SolidColorBrush(themed).ToImmutable() : themed;
        }
        else if (_systemValues.Remove(key, out object? system))
        {
            if (system is null)
            {
                app.Resources.Remove(key);
            }
            else
            {
                app.Resources[key] = system;
            }
        }
    }

    // Upstream's DashboardTheme: its palette in light mode; in dark mode the system colors, which a dark theme sets (Fluent's
    // dark grays where it does not).
    private static void ApplyDashboard(Application app, AppThemeColors colors)
    {
        System.Drawing.Color start, contribute, header, logo, primary, branch, accent, heading, search;
        if (colors.IsDark)
        {
            System.Drawing.Color control = Dark(System.Drawing.KnownColor.Control, 0x2B);
            start = control;
            search = control;
            contribute = Dark(System.Drawing.KnownColor.ControlLight, 0x33);
            header = Dark(System.Drawing.KnownColor.ControlDark, 0x40);
            logo = Dark(System.Drawing.KnownColor.ControlDarkDark, 0x18);
            primary = colors.Get(System.Drawing.KnownColor.WindowText) is { IsEmpty: false } text
                ? text
                : System.Drawing.Color.FromArgb(0xF0, 0xF0, 0xF0);
            branch = System.Drawing.Color.LightSkyBlue;
            accent = System.Drawing.Color.Goldenrod.AdaptBackColor();
            heading = colors.Get(System.Drawing.KnownColor.GrayText) is { IsEmpty: false } gray
                ? gray
                : System.Drawing.Color.FromArgb(0xA0, 0xA0, 0xA0);
        }
        else
        {
            // Palette URL: http://paletton.com/#uid=13I0u0k7UUa3cZA5wXlaiQ5cFL3
            search = System.Drawing.Color.FromArgb(248, 248, 255);
            start = System.Drawing.Color.FromArgb(219, 235, 248);
            contribute = System.Drawing.Color.FromArgb(230, 241, 250);
            header = System.Drawing.Color.FromArgb(172, 208, 239);
            logo = System.Drawing.Color.FromArgb(19, 122, 212);
            primary = System.Drawing.Color.FromArgb(30, 30, 30);
            branch = System.Drawing.Color.FromArgb(100, 127, 210);
            accent = System.Drawing.Color.DarkGoldenrod;
            heading = System.Drawing.Color.DimGray;
        }

        SetBrush(app, "DashboardStartBrush", start);
        SetBrush(app, "DashboardContributeBrush", contribute);
        SetBrush(app, "DashboardHeaderBrush", header);
        SetBrush(app, "DashboardLogoBrush", logo);
        SetBrush(app, "DashboardPrimaryTextBrush", primary);
        SetBrush(app, "DashboardBranchBrush", branch);
        SetBrush(app, "DashboardAccentBrush", accent);
        SetBrush(app, "DashboardHeadingBrush", heading);
        SetBrush(app, "DashboardSearchBrush", search);

        // A list view's group header in the colors of Windows' own theme, which is light only.
        SetBrush(app, "DashboardGroupBrush", colors.IsDark ? primary : System.Drawing.Color.FromArgb(0x1E, 0x32, 0x87));
        SetBrush(app, "DashboardGroupLinkBrush", colors.IsDark ? branch : System.Drawing.Color.FromArgb(0x44, 0x65, 0xA2));
        SetBrush(app, "DashboardGroupArrowBrush", colors.IsDark ? primary : System.Drawing.Color.FromArgb(0x00, 0x33, 0x99));
        SetBrush(app, "DashboardGroupLineBrush", colors.IsDark ? heading : System.Drawing.Color.FromArgb(0xB2, 0xC1, 0xE0));

        return;

        System.Drawing.Color Dark(System.Drawing.KnownColor name, int gray)
            => colors.Get(name) is { IsEmpty: false } themed ? themed : System.Drawing.Color.FromArgb(gray, gray, gray);
    }

    // A slot the theme leaves empty keeps Fluent's color for the variant.
    private static void SetBrush(Application app, string key, System.Drawing.Color color)
    {
        if (color.IsEmpty)
        {
            app.Resources.Remove(key);
            return;
        }

        app.Resources[key] = new Avalonia.Media.SolidColorBrush(
            Avalonia.Media.Color.FromArgb(color.A, color.R, color.G, color.B)).ToImmutable();
    }

    // The color a part of the way from the background to the foreground, as a translucent fill looks on it.
    private static System.Drawing.Color Blend(System.Drawing.Color foreground, System.Drawing.Color background, double amount)
        => System.Drawing.Color.FromArgb(
            (int)Math.Round(background.R + ((foreground.R - background.R) * amount)),
            (int)Math.Round(background.G + ((foreground.G - background.G) * amount)),
            (int)Math.Round(background.B + ((foreground.B - background.B) * amount)));

    private static bool SystemIsDark(Application app)
        => app.PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Dark;
}
