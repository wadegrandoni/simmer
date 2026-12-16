using System.Runtime.Versioning;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Simmer.UI.Wpf.ViewModels;

[SupportedOSPlatform("windows")]
public partial class MainWindowViewModel : ViewModelBase
{
    private readonly SimulationState _sharedState;

    [ObservableProperty]
    private ViewModelBase _currentView;

    [ObservableProperty]
    private string _currentViewName = "Setup";

    public SetupViewModel SetupViewModel { get; }
    public SimulationViewModel SimulationViewModel { get; }
    public ResultsViewModel ResultsViewModel { get; }

    public MainWindowViewModel(
        SetupViewModel setupViewModel,
        SimulationViewModel simulationViewModel,
        ResultsViewModel resultsViewModel,
        SimulationState sharedState)
    {
        SetupViewModel = setupViewModel;
        SimulationViewModel = simulationViewModel;
        ResultsViewModel = resultsViewModel;
        _sharedState = sharedState;

        // Start with Setup view
        _currentView = SetupViewModel;
    }

    [RelayCommand]
    private void NavigateToSetup()
    {
        CurrentView = SetupViewModel;
        CurrentViewName = "Setup";
    }

    [RelayCommand]
    private void NavigateToSimulation()
    {
        // Save setup configuration before navigating
        SetupViewModel.SaveConfiguration();

        // Persist settings including voice selections
        App.SaveSettings(_sharedState);

        // Load configuration in simulation view
        SimulationViewModel.LoadConfiguration();

        CurrentView = SimulationViewModel;
        CurrentViewName = "Simulation";
    }

    [RelayCommand]
    private void NavigateToResults()
    {
        // Load results data
        ResultsViewModel.LoadSimulationData();

        CurrentView = ResultsViewModel;
        CurrentViewName = "Results";
    }
}
