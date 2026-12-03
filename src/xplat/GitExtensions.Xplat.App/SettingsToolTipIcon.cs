using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The picture of upstream's <c>SettingsCheckBox</c> beside a settings page's option: an information sign (or a warning
///  sign) that shows the option's tooltip, only while it has one, and opens the option's section of the user manual when
///  clicked (<c>ManualSectionAnchorName</c>). The tooltip is the one of <see cref="For"/>, also when the page sets it in
///  code.
/// </summary>
public sealed class SettingsToolTipIcon : Image
{
    /// <summary>
    ///  Defines the <see cref="For"/> property.
    /// </summary>
    public static readonly StyledProperty<Control?> ForProperty =
        AvaloniaProperty.Register<SettingsToolTipIcon, Control?>(nameof(For));

    /// <summary>
    ///  Defines the <see cref="IsWarning"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsWarningProperty =
        AvaloniaProperty.Register<SettingsToolTipIcon, bool>(nameof(IsWarning));

    /// <summary>
    ///  Defines the <see cref="ManualAnchor"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> ManualAnchorProperty =
        AvaloniaProperty.Register<SettingsToolTipIcon, string?>(nameof(ManualAnchor));

    // Upstream's ManualSectionSubfolder of the settings pages.
    private const string ManualSubfolder = "settings";
    private const double IconSize = 16;

    public SettingsToolTipIcon()
    {
        Width = IconSize;
        Height = IconSize;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        IsVisible = false;
        ShowPicture();
        Tapped += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(ManualAnchor))
            {
                DialogHelp.Open(GitUI.UserManual.UserManual.UrlFor(ManualSubfolder, ManualAnchor));
            }
        };
    }

    /// <summary>
    ///  Gets or sets the option whose tooltip this shows.
    /// </summary>
    public Control? For
    {
        get => GetValue(ForProperty);
        set => SetValue(ForProperty, value);
    }

    /// <summary>
    ///  Gets or sets a value indicating whether this is upstream's warning sign instead of the information sign.
    /// </summary>
    public bool IsWarning
    {
        get => GetValue(IsWarningProperty);
        set => SetValue(IsWarningProperty, value);
    }

    /// <summary>
    ///  Gets or sets the option's anchor in the user manual's settings section; none leaves the sign without a click.
    /// </summary>
    public string? ManualAnchor
    {
        get => GetValue(ManualAnchorProperty);
        set => SetValue(ManualAnchorProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(Image);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ForProperty)
        {
            if (change.OldValue is Control old)
            {
                old.PropertyChanged -= OnForPropertyChanged;
            }

            if (change.NewValue is Control control)
            {
                control.PropertyChanged += OnForPropertyChanged;
            }

            ShowTip();
        }
        else if (change.Property == IsWarningProperty)
        {
            ShowPicture();
        }
        else if (change.Property == ManualAnchorProperty)
        {
            Cursor = string.IsNullOrWhiteSpace(ManualAnchor) ? null : new Cursor(StandardCursorType.Hand);
        }
    }

    private void OnForPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ToolTip.TipProperty)
        {
            ShowTip();
        }
    }

    private void ShowPicture()
        => Source = UpstreamImageExtension.Picture(IsWarning ? "Warning" : "information", adapt: false);

    private void ShowTip()
    {
        object? tip = For is { } control ? ToolTip.GetTip(control) : null;
        ToolTip.SetTip(this, tip);
        IsVisible = tip is string text ? text.Length > 0 : tip is not null;
    }
}
