using System.Runtime.Versioning;
using System.Windows;

namespace Simmer.UI.Wpf.Views;

[SupportedOSPlatform("windows")]
public partial class RefereeReportWindow : Window
{
    public RefereeReportWindow()
    {
        InitializeComponent();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
