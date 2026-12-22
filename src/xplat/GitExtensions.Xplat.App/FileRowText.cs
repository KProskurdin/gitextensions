using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;

namespace GitExtensions.Xplat.App;

/// <summary>
///  A file's text in a list, with the part upstream's <c>FileStatusList</c> draws in gray (a renamed file's old name).
/// </summary>
public class FileRowText : TextBlock
{
    public static readonly StyledProperty<string?> FullTextProperty =
        AvaloniaProperty.Register<FileRowText, string?>(nameof(FullText));

    public static readonly StyledProperty<string?> GrayPartProperty =
        AvaloniaProperty.Register<FileRowText, string?>(nameof(GrayPart));

    public string? FullText
    {
        get => GetValue(FullTextProperty);
        set => SetValue(FullTextProperty, value);
    }

    /// <summary>
    ///  The part of <see cref="FullText"/> to gray; null for none.
    /// </summary>
    public string? GrayPart
    {
        get => GetValue(GrayPartProperty);
        set => SetValue(GrayPartProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != FullTextProperty && change.Property != GrayPartProperty)
        {
            return;
        }

        string text = FullText ?? "";
        int start = string.IsNullOrEmpty(GrayPart) ? -1 : text.LastIndexOf(GrayPart, StringComparison.Ordinal);
        Inlines?.Clear();
        if (start < 0)
        {
            Text = text;
            return;
        }

        int end = start + GrayPart!.Length;
        Run gray = new(text[start..end]);
        gray[!TextElement.ForegroundProperty] = this.GetResourceObservable(ThemeApplier.DisabledTextKey).ToBinding();
        Inlines = [new Run(text[..start]), gray, new Run(text[end..])];
    }
}
