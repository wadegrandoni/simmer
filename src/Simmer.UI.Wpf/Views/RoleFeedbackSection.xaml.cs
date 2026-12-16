using System.Diagnostics;
using System.Runtime.Versioning;
using System.Windows.Controls;
using System.Windows.Navigation;

namespace Simmer.UI.Wpf.Views;

[SupportedOSPlatform("windows")]
public partial class RoleFeedbackSection : UserControl
{
    public RoleFeedbackSection()
    {
        InitializeComponent();
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }
}
