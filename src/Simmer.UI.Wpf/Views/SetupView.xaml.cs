using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Controls;
using Simmer.UI.Wpf.ViewModels;

namespace Simmer.UI.Wpf.Views;

[SupportedOSPlatform("windows")]
public partial class SetupView : UserControl
{
    public SetupView()
    {
        InitializeComponent();
        Unloaded += OnUnloaded;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        (DataContext as SetupViewModel)?.StopLevelMonitoring();
    }
}
