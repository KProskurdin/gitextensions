using Avalonia.Controls;
using GitExtensions.XK.Core.Diagnostics;
using GitExtensions.XK.Ui;

namespace GitExtensions.XK.App;

/// <summary>
///  Upstream's <c>ExceptionDetailView</c>, bound to <see cref="ExceptionDetailViewModel"/>: the property of the bug report's
///  exception that was double-clicked, and its whole value.
/// </summary>
public partial class ExceptionDetailWindow : Window
{
    /// <summary>
    ///  The design-time constructor (<see cref="DesignTime"/>): the window's XAML only.
    /// </summary>
    [Obsolete(DesignTime.ConstructorOnly)]
    public ExceptionDetailWindow() => InitializeComponent();

    public ExceptionDetailWindow(string property, string information)
    {
        DataContext = new ExceptionDetailViewModel(property, information);
        InitializeComponent();
        UpstreamTranslation.Apply(this, ExceptionDetailViewModel.Category);
    }
}
