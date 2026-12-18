using Avalonia.Controls;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's <c>GotoUserManualControl</c>: the manual's picture and "Help", which open a section of the user manual.
/// </summary>
public sealed class HelpLink : HyperlinkButton
{
    private const string HelpImage = "GotoManual";
    private const string HelpText = "Help";

    public HelpLink()
    {
        Padding = new Avalonia.Thickness(3, 0);
        Content = ToolStripContent.Build(HelpImage, HelpText);
    }

    protected override Type StyleKeyOverride => typeof(HyperlinkButton);
}
