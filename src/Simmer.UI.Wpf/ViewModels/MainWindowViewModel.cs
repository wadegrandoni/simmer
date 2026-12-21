using System;
using System.Runtime.Versioning;
using System.Windows;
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

    /// <summary>
    /// Asks whether a running simulation should be stopped so the user can leave the Simulation view.
    /// Replaceable so the decision can be made without a dialog.
    /// </summary>
    public Func<bool> ConfirmStopRunningSimulation { get; set; } = () =>
        MessageBox.Show(
            "A simulation is running. Leaving the Simulation view stops it.\n\nStop the simulation?",
            "Simmer", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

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

    /// <summary>
    /// A running simulation keeps sending keystrokes to Split Second and moving focus, so it must not keep
    /// going behind another view (where the setup could also be changed and a second run started).
    /// </summary>
    private bool CanLeaveSimulation()
    {
        if (!SimulationViewModel.IsRunning) return true;
        if (!ConfirmStopRunningSimulation()) return false;
        SimulationViewModel.StopSimulationCommand.Execute(null);
        return true;
    }

    [RelayCommand]
    private void NavigateToSetup()
    {
        if (CurrentView == SetupViewModel) return;
        if (!CanLeaveSimulation()) return;

        SetupViewModel.CheckSplitSecondTimerSettings();
        CurrentView = SetupViewModel;
        CurrentViewName = "Setup";
    }

    [RelayCommand]
    private void NavigateToSimulation()
    {
        if (CurrentView == SimulationViewModel) return;

        if (!SimulationViewModel.IsRunning)
        {
            // Save setup configuration before navigating
            SetupViewModel.SaveConfiguration();

            // Persist settings including voice selections
            App.SaveSettings(_sharedState);

            // Load configuration in simulation view
            SimulationViewModel.LoadConfiguration();
        }

        CurrentView = SimulationViewModel;
        CurrentViewName = "Simulation";
    }

    [RelayCommand]
    private void NavigateToResults()
    {
        if (CurrentView == ResultsViewModel) return;
        if (!CanLeaveSimulation()) return;

        // Load results data
        ResultsViewModel.LoadSimulationData();

        CurrentView = ResultsViewModel;
        CurrentViewName = "Results";
    }
}
