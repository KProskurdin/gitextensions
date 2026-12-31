using Avalonia.Controls;
using GitExtensions.XK.Core.Operations;
using GitExtensions.XK.Ui;

namespace GitExtensions.XK.App;

/// <summary>
///  Upstream's <c>FormCommandlineHelp</c>, bound to <see cref="CommandLineHelpViewModel"/>.
/// </summary>
public partial class CommandLineHelpWindow : Window
{
    public CommandLineHelpWindow()
    {
        DataContext = new CommandLineHelpViewModel();
        InitializeComponent();
        UpstreamTranslation.Apply(this, CommandLineHelpViewModel.Category);
    }
}
