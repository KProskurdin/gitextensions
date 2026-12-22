using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using GitExtensions.Xplat.Core.Presentation;
using DialogResult = System.Windows.Forms.DialogResult;
using MessageBoxButtons = System.Windows.Forms.MessageBoxButtons;
using MessageBoxDefaultButton = System.Windows.Forms.MessageBoxDefaultButton;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;
using TaskDialogButton = System.Windows.Forms.TaskDialogButton;
using TaskDialogPage = System.Windows.Forms.TaskDialogPage;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The new shell's WinForms message box, bound to <see cref="MessageBoxViewModel"/>, for the message boxes upstream code
///  shows (the shared core and plugins): the text, the caption as title, and WinForms' buttons. <see cref="Result"/> is
///  the button pressed.
/// </summary>
public partial class MessageBoxWindow : Window
{
    // Windows' long, thin arrow beside a command link.
    private static readonly StreamGeometry _commandLinkArrow = StreamGeometry.Parse("M0,6 H15 M9.5,0.5 L15,6 L9.5,11.5");

    // 12 points, as Windows' task dialog.
    private const double CommandLinkFontSize = 16;
    private const double TaskDialogMaxWidth = 541;

    /// <summary>
    ///  The design-time constructor (<see cref="DesignTime"/>): the window's XAML only.
    /// </summary>
    [Obsolete(DesignTime.ConstructorOnly)]
#pragma warning disable CS8618 // The fields the window's data fills stay unset: no code of the window runs.
    public MessageBoxWindow() => InitializeComponent();
#pragma warning restore CS8618

    public MessageBoxWindow(string text, string caption, MessageBoxButtons buttons,
        MessageBoxIcon icon = MessageBoxIcon.None,
        MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
    {
        ViewModel = new MessageBoxViewModel(new WindowDialogHost(this), text, caption, buttons, icon, defaultButton);
        DataContext = ViewModel;
        InitializeComponent();
        AddButtons();
        SetUpFrame();
    }

    /// <summary>
    ///  A WinForms task dialog shown as a message box: the heading above the text, the command links in rows of their own,
    ///  the page's other buttons and its verification check box. <see cref="ChosenButton"/> is the button pressed; closing
    ///  the box is WinForms' Cancel. The verification choice is written back to the page.
    /// </summary>
    public MessageBoxWindow(TaskDialogPage page)
    {
        ViewModel = new MessageBoxViewModel(new WindowDialogHost(this), page);
        DataContext = ViewModel;
        InitializeComponent();
        AddButtons();
        SetUpFrame();
        Closed += (_, _) => ViewModel.OnClosed();
    }

    public MessageBoxViewModel ViewModel { get; }

    /// <summary>
    ///  The button pressed, or the result of closing the box.
    /// </summary>
    public DialogResult Result => ViewModel.Result;

    /// <summary>
    ///  The task dialog button pressed.
    /// </summary>
    public TaskDialogButton ChosenButton => ViewModel.ChosenButton;

    private void SetUpFrame()
    {
        NativeDialogFrame.HideIcon(this);
        if (!ViewModel.CanClose)
        {
            NativeDialogFrame.DisableClose(this);
        }
    }

    // View concern: the buttons are made from the choices, named as WinForms' results, and press the choice's command.
    private void AddButtons()
    {
        foreach (MessageBoxChoice choice in ViewModel.Choices)
        {
            // The view model turned WinForms' '&' of the access keys into Avalonia's '_'.
            AccessText label = new() { Text = choice.Text };
            Button button = new()
            {
                Content = choice.IsCommandLink
                    ? CommandLinkContent(label, choice.Description, choice.TaskButton?.Enabled != false)
                    : label,
                MinWidth = 75,
                IsEnabled = choice.TaskButton?.Enabled != false,
                IsDefault = choice.IsDefault,
                IsCancel = choice.IsCancel,
                HorizontalAlignment = choice.IsCommandLink ? HorizontalAlignment.Stretch : HorizontalAlignment.Right,
                HorizontalContentAlignment =
                    choice.IsCommandLink ? HorizontalAlignment.Left : HorizontalAlignment.Center,
            };
            if (choice.Name.Length > 0)
            {
                button.Name = choice.Name;
            }

            if (choice.IsCommandLink)
            {
                button.Classes.Add("tool");
                button.Padding = new Thickness(8, 6);
                button.FocusAdorner = new FuncTemplate<Control>(() => new Rectangle
                {
                    // Windows' dotted focus frame, just inside the link's border.
                    Margin = new Thickness(2),
                    Stroke = new SolidColorBrush(Colors.Gray),
                    StrokeThickness = 1,
                    StrokeDashArray = [1, 1],
                });
                if (choice.IsDefault)
                {
                    // A flat link does not show that Enter presses it, so it opens with the focus frame, as in Windows.
                    Opened += (_, _) => button.Focus(NavigationMethod.Tab);
                }
            }

            button.Click += (_, _) => ViewModel.ChooseCommand.Execute(choice);
            (choice.IsCommandLink ? CommandLinksPanel : ButtonsPanel).Children.Add(button);
        }

        CommandLinksPanel.IsVisible = CommandLinksPanel.Children.Count > 0;
        if (CommandLinksPanel.IsVisible)
        {
            // Windows wraps a task dialog's text earlier than a message box's.
            Contents.MaxWidth = TaskDialogMaxWidth;
        }
    }

    // Windows draws command links flat, large and in the link color, with an arrow and a frame only under the pointer, and
    // the description under the text in the normal font.
    private static DockPanel CommandLinkContent(AccessText label, string? description, bool isEnabled)
    {
        Avalonia.Controls.Shapes.Path arrow = new()
        {
            Data = _commandLinkArrow, StrokeThickness = 1.3, Width = 16, Height = 12, Margin = new Thickness(0, 5, 8, 0),
            VerticalAlignment = VerticalAlignment.Top,
        };
        arrow.Bind(Shape.StrokeProperty, arrow.GetResourceObservable(
            isEnabled ? ThemeApplier.TextLinkKey : "SystemControlDisabledBaseMediumLowBrush"));
        label.FontSize = CommandLinkFontSize;
        label.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        if (isEnabled)
        {
            label.Bind(TextBlock.ForegroundProperty, label.GetResourceObservable(ThemeApplier.TextLinkKey));
        }

        StackPanel texts = new() { Spacing = 2, Children = { label } };
        if (!string.IsNullOrEmpty(description))
        {
            texts.Children.Add(new TextBlock { Text = description, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        }

        return new DockPanel { Children = { arrow, texts } };
    }
}
