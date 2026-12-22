using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using GitExtensions.Xplat.Core.Plugins;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The editor of a plugin setting row on the plugins settings page, by the row's kind, as upstream's
///  SettingControlBindingsProvider chooses them; the row (in GitExtensions.Xplat.Core) holds the value. A row makes only its
///  own editor, so a page lists one control per setting.
/// </summary>
public sealed class PluginSettingRowTemplate : IDataTemplate
{
    private const double CheckRowHeight = 20;
    private const double LinkRowHeight = 18.66;

    public Control? Build(object? param) => param is PluginSettingRow row ? CreateSettingControl(row) : null;

    public bool Match(object? data) => data is PluginSettingRow;

    // One editor per upstream setting type, as upstream's SettingControlBindingsProvider chooses them.
    private static Control CreateSettingControl(PluginSettingRow row)
    {
        switch (row.Kind)
        {
            case PluginSettingKind.Bool:
                CheckBox check = new()
                {
                    IsThreeState = true, IsChecked = row.Checked, MinHeight = CheckRowHeight, Height = CheckRowHeight,
                    HorizontalAlignment = HorizontalAlignment.Left,
                };
                check.IsCheckedChanged += (_, _) => row.Checked = check.IsChecked;
                return Labeled(row.Caption, check);
            case PluginSettingKind.Choice:
                ComboBox choice = new()
                {
                    ItemsSource = row.Choices, SelectedItem = row.Text, HorizontalAlignment = HorizontalAlignment.Stretch,
                };
                choice.SelectionChanged += (_, _) => row.Text = choice.SelectedItem as string;
                return Labeled(row.Caption, choice);
            case PluginSettingKind.Number when row.IsWholeNumber:
                // Upstream's limits (NumberSettingNumericUpDownBinding.CreateControl).
                NumericUpDown number = new()
                {
                    Minimum = 0,
                    Maximum = int.MaxValue,
                    FormatString = "0",
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    PlaceholderText = row.Placeholder,
                    Value = int.TryParse(row.Text, out int stored) ? stored : null,
                };
                number.ValueChanged += (_, _) => row.Text = number.Value is { } value ? ((int)value).ToString() : "";
                return Labeled(row.Caption, number);
            case PluginSettingKind.Text or PluginSettingKind.Password or PluginSettingKind.Number:
                TextBox text = new() { Text = row.Text, PlaceholderText = row.Placeholder };
                if (row.Kind == PluginSettingKind.Password)
                {
                    text.PasswordChar = '●';
                }

                // Not TextChanged: it is raised later, so OK pressed right after typing would save the old text.
                text.PropertyChanged += (_, e) =>
                {
                    if (e.Property != TextBox.TextProperty)
                    {
                        return;
                    }

                    row.Text = text.Text;

                    // Upstream colors a number box red while its text is not a number.
                    text.Classes.Set("errorText", !row.IsValid);
                };
                return Labeled(row.Caption, text);
            case PluginSettingKind.Credentials:
                // Upstream's CredentialsControl: a user name and a password.
                if (!row.IsEditable)
                {
                    return Labeled(row.Caption, new TextBlock
                    {
                        Text = row.NotEditableReason ?? "Not available at this settings source.",
                        Opacity = 0.7,
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                        VerticalAlignment = VerticalAlignment.Center,
                    });
                }

                TextBox user = new() { Text = row.Text, PlaceholderText = "User name" };
                TextBox password = new() { Text = row.Password, PasswordChar = '●', PlaceholderText = "Password" };
                user.PropertyChanged += (_, e) =>
                {
                    if (e.Property == TextBox.TextProperty)
                    {
                        row.Text = user.Text;
                    }
                };
                password.PropertyChanged += (_, e) =>
                {
                    if (e.Property == TextBox.TextProperty)
                    {
                        row.Password = password.Text;
                    }
                };
                return Labeled(row.Caption, new StackPanel { Spacing = 4, Children = { user, password } });
            case PluginSettingKind.Link:
                return Labeled("", new HyperlinkButton
                {
                    Content = row.Text, Command = row.ClickCommand, HorizontalAlignment = HorizontalAlignment.Left,
                    Padding = new Avalonia.Thickness(2.66, 0), MinHeight = LinkRowHeight,
                });
            case PluginSettingKind.Note:
                return Labeled("", new TextBlock
                {
                    Text = row.Text, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new Avalonia.Thickness(1.33, 2, 0, 2),
                });
            default:
                return Labeled(row.Caption,
                    new TextBlock
                    {
                        Text = "This setting cannot be edited in this version yet.",
                        Opacity = 0.7,
                        VerticalAlignment = VerticalAlignment.Center,
                    });
        }
    }

    // Upstream's SettingsLayout: a caption column as wide as the longest caption, and the editors over the rest.
    private static Control Labeled(string caption, Control editor)
    {
        Grid grid = new()
        {
            ColumnDefinitions =
            [
                new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = "PluginSettingCaption" },
                new ColumnDefinition(GridLength.Star),
            ],
        };
        TextBlock label = new()
        {
            Text = caption,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Avalonia.Thickness(0, 0, 6, 0),
        };
        if (editor is not (CheckBox or TextBlock or HyperlinkButton))
        {
            editor.Margin = new Avalonia.Thickness(0, 2, 0, 2);
        }

        if (caption.Length > 0)
        {
            AutomationProperties.SetName(editor, caption);
        }

        Grid.SetColumn(editor, 1);
        grid.Children.Add(label);
        grid.Children.Add(editor);
        return grid;
    }
}
