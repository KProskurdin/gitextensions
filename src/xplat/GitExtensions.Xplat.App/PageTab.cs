using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace GitExtensions.Xplat.App;

/// <summary>
///  A tab that assistive technology can choose. Avalonia passes macOS's "press" (VoiceOver's click) on to a control that can
///  be invoked, expanded or toggled, and reports success for the others without doing anything; its own tab can only be
///  selected.
/// </summary>
public class PageTab : TabItem
{
    protected override Type StyleKeyOverride => typeof(TabItem);

    protected override AutomationPeer OnCreateAutomationPeer() => new PageTabAutomationPeer(this);

    private sealed class PageTabAutomationPeer(PageTab owner)
        : ListItemAutomationPeer(owner), IInvokeProvider
    {
        public void Invoke()
        {
            EnsureEnabled();
            Select();
        }

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.TabItem;
    }
}
