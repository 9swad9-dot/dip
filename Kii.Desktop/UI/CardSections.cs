using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace Kii.UI;

// Section selection lives in a separate, fixed ComboBox. Expose the selected
// content directly so screen readers and keyboard users can reach the form.
public sealed class CardSections:TabControl
{
    protected override AutomationPeer OnCreateAutomationPeer()=>new SectionsPeer(this);
    sealed class SectionsPeer(CardSections owner):FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore()=>"CardSection";
        protected override AutomationControlType GetAutomationControlTypeCore()=>AutomationControlType.Pane;
        protected override List<AutomationPeer> GetChildrenCore()
        {
            var peers=new List<AutomationPeer>();
            void Add(DependencyObject node){if(node is UIElement e&&UIElementAutomationPeer.CreatePeerForElement(e) is {} peer){peers.Add(peer);return;}for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)Add(VisualTreeHelper.GetChild(node,i));}
            if(owner.SelectedContent is DependencyObject content)Add(content);return peers;
        }
    }
}
