using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;

namespace GitExtensions.Xplat.App;

/// <summary>
///  What a screen reader says for a button or box. Windows reads a WinForms button by its text and a box by the label
///  before it in the tab order; Avalonia knows a button's text only when it is the whole content, and no label. Each
///  control without a name of its own gets one when it is shown: a button its text or tool tip, a box the text beside it, a
///  menu item the text in its header.
/// </summary>
internal static class ControlNames
{
    // A box with a button beside it is in a panel of its own next to the label.
    private const int PanelsToSearch = 2;

    private static bool _registered;

    public static void Register()
    {
        // The headless tests start the app again for each test; one handler is enough.
        if (_registered)
        {
            return;
        }

        _registered = true;
        Control.LoadedEvent.AddClassHandler<Button>((button, _) => NameButton(button), RoutingStrategies.Direct);
        Control.LoadedEvent.AddClassHandler<MenuItem>((item, _) => NameMenuItem(item), RoutingStrategies.Direct);
        Control.LoadedEvent.AddClassHandler<TabItem>((item, _) => NameTab(item), RoutingStrategies.Direct);
        Control.LoadedEvent.AddClassHandler<TextBox>((box, _) => NameBox(box), RoutingStrategies.Direct);
        Control.LoadedEvent.AddClassHandler<AutoCompleteBox>((box, _) => NameBox(box), RoutingStrategies.Direct);
        Control.LoadedEvent.AddClassHandler<ComboBox>((box, _) => NameBox(box), RoutingStrategies.Direct);
        Control.LoadedEvent.AddClassHandler<NumericUpDown>((box, _) => NameBox(box), RoutingStrategies.Direct);
    }

    private static void NameButton(Button button)
    {
        if (!NeedsName(button) || button.Content is string)
        {
            return;
        }

        TextBlock? text = button.Content as TextBlock
                          ?? (button.Content as Panel)?.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault();
        if (text is not null)
        {
            BindName(button, text, TextBlock.TextProperty);
        }
        else if (ToolTip.GetTip(button) is string)
        {
            BindName(button, button, ToolTip.TipProperty);
        }
        else if (button.Content is Control)
        {
            // Better nothing than the class name of its picture.
            button.SetValue(AutomationProperties.NameProperty, "", BindingPriority.Template);
        }
    }

    // A tab is read by its header's text; Avalonia reads its page's class name.
    private static void NameTab(TabItem item)
    {
        if (!NeedsName(item))
        {
            return;
        }

        if (item.Header is string header)
        {
            item.SetValue(AutomationProperties.NameProperty, header, BindingPriority.Template);
        }
        else if ((item.Header as TextBlock
                  ?? (item.Header as Panel)?.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault()) is { } text)
        {
            BindName(item, text, TextBlock.TextProperty);
        }
    }

    // A text header names its item by itself; one that is a text block or a panel (MenuEntries) does not.
    private static void NameMenuItem(MenuItem item)
    {
        if (NeedsName(item)
            && (item.Header as TextBlock ?? (item.Header as Panel)?.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault())
                is { } text)
        {
            BindName(item, text, TextBlock.TextProperty);
        }
    }

    private static void NameBox(Control box)
    {
        if (!NeedsName(box))
        {
            return;
        }

        Control item = box;
        for (int i = 0; i < PanelsToSearch && item.Parent is Panel panel; i++)
        {
            switch (LabelBefore(panel, item))
            {
                case TextBlock text:
                    BindName(box, text, TextBlock.TextProperty);
                    return;
                case Label label:
                    BindName(box, label, ContentControl.ContentProperty);
                    return;
            }

            item = panel;
        }

        // Without a label, its prompt or tool tip says what to type.
        AvaloniaProperty? prompt = box switch
        {
            TextBox { PlaceholderText.Length: > 0 } => TextBox.PlaceholderTextProperty,
            ComboBox { PlaceholderText.Length: > 0 } => ComboBox.PlaceholderTextProperty,
            _ => ToolTip.GetTip(box) is string ? ToolTip.TipProperty : null,
        };
        if (prompt is not null)
        {
            BindName(box, box, prompt);
        }
    }

    // A part of another control's template is named by that control.
    private static bool NeedsName(Control control)
        => control.TemplatedParent is null
           && !control.IsSet(AutomationProperties.NameProperty)
           && !control.IsSet(AutomationProperties.LabeledByProperty);

    // The text left of the item in its grid row, the nearest first; in another panel the text just before it.
    private static Control? LabelBefore(Panel panel, Control item)
    {
        if (panel is Grid)
        {
            int row = Grid.GetRow(item);
            int column = Grid.GetColumn(item);
            return panel.Children
                .Where(child => child is TextBlock or Label && Grid.GetRow(child) == row && Grid.GetColumn(child) < column)
                .MaxBy(Grid.GetColumn);
        }

        int index = panel.Children.IndexOf(item);
        return index > 0 && panel.Children[index - 1] is (TextBlock or Label) and { } before ? before : null;
    }

    private static void BindName(Control control, Control source, AvaloniaProperty property)
        => control.Bind(AutomationProperties.NameProperty,
            source.GetObservable(property, text => ToolStripContent.WithoutAccessKey(text as string)));
}
