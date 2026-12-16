using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Simmer.Core.Evaluation;
using Simmer.Core.NatFIS;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;
using Simmer.UI.Wpf.Views;

namespace Simmer.UI.Wpf.ViewModels;

[SupportedOSPlatform("windows")]
public partial class ResultsViewModel : ViewModelBase
{
    private readonly NatFISParser _natFISParser;
    private readonly ScoringEngine _scoringEngine;
    private readonly SimulationState _sharedState;

    [ObservableProperty]
    private string _loadedFilePath = string.Empty;

    [ObservableProperty]
    private bool _hasResults;

    [ObservableProperty]
    private bool _hasSimulationLog;

    [ObservableProperty]
    private int _totalBibs;

    [ObservableProperty]
    private int _correctBibs;

    [ObservableProperty]
    private int _missingFinishes;

    [ObservableProperty]
    private int _spuriousTimes;

    [ObservableProperty]
    private int _outOfOrderFinishes;

    [ObservableProperty]
    private int _dnfCount;

    [ObservableProperty]
    private int _dnsCount;

    [ObservableProperty]
    private int _correctDnsCount;

    [ObservableProperty]
    private int _incorrectDnsCount;

    [ObservableProperty]
    private int _dsqCount;

    [ObservableProperty]
    private int _correctDsqCount;

    [ObservableProperty]
    private int _incorrectDsqCount;

    [ObservableProperty]
    private double _score;

    [ObservableProperty]
    private string _grade = "";

    [ObservableProperty]
    private string _statusMessage = "Load a completed race file to evaluate results.";

    [ObservableProperty]
    private string _detailedResults = string.Empty;

    [ObservableProperty]
    private ObservableCollection<DiscrepancyItem> _discrepancies = new();

    public string ScoreDisplay => HasResults ? $"{Score:F1}%" : "N/A";
    public string GradeDisplay => HasResults ? Grade : "N/A";

    /// <summary>
    /// Feedback section for Starter role history.
    /// </summary>
    public RoleFeedbackViewModel StarterFeedback { get; } = new(RoleType.Starter, "Starter", showPttIndicator: false);

    /// <summary>
    /// Feedback section for Jury role history.
    /// </summary>
    public RoleFeedbackViewModel JuryFeedback { get; } = new(RoleType.Jury, "Jury Radio", showPttIndicator: false);

    /// <summary>
    /// Feedback section for Finish Controller role history.
    /// </summary>
    public RoleFeedbackViewModel FinishControllerFeedback { get; } = new(RoleType.FinishController, "Finish Controller", showPttIndicator: false);

    /// <summary>
    /// Whether role feedback sections should be shown (any role has entries).
    /// </summary>
    public bool ShowRoleFeedback => _sharedState.StarterHistory.Entries.Count > 0 ||
                                    _sharedState.JuryHistory.Entries.Count > 0 ||
                                    _sharedState.FinishControllerHistory.Entries.Count > 0;

    /// <summary>
    /// Whether there are any DSQ'd racers to review.
    /// </summary>
    public bool HasDsqRacers => _sharedState.DsqRacers.Count > 0;

    public ResultsViewModel(
        NatFISParser natFISParser,
        ScoringEngine scoringEngine,
        SimulationState sharedState)
    {
        _natFISParser = natFISParser;
        _scoringEngine = scoringEngine;
        _sharedState = sharedState;
    }

    public void LoadSimulationData()
    {
        HasSimulationLog = _sharedState.SimulationLog != null && _sharedState.IsSimulationComplete;

        // Load role call histories from shared state
        StarterFeedback.LoadHistory(_sharedState.StarterHistory);
        JuryFeedback.LoadHistory(_sharedState.JuryHistory);
        FinishControllerFeedback.LoadHistory(_sharedState.FinishControllerHistory);
        OnPropertyChanged(nameof(ShowRoleFeedback));
        OnPropertyChanged(nameof(HasDsqRacers));

        // Check if we already have results from real-time scoring
        if (_sharedState.FinalEvaluationResult != null)
        {
            LoadFromEvaluationResult(_sharedState.FinalEvaluationResult);
            return;
        }

        // Auto-detect most recent file from directory if available
        if (HasSimulationLog && string.IsNullOrEmpty(LoadedFilePath))
        {
            TryAutoDetectResultsFile();
        }

        if (HasSimulationLog)
        {
            if (!string.IsNullOrEmpty(LoadedFilePath))
            {
                // Automatically evaluate when we have both simulation data and a file
                EvaluateResults();
            }
            else
            {
                var finishCount = _sharedState.SimulationLog!.GetExpectedFinishCount();
                StatusMessage = $"Simulation complete. {finishCount} finishes recorded. Load a NatFIS file to compare results.";
            }
        }
        else
        {
            StatusMessage = "No simulation data available. Run a simulation first, then load results.";
        }
    }

    private void TryAutoDetectResultsFile()
    {
        if (string.IsNullOrEmpty(_sharedState.SplitSecondDirectory))
            return;

        var mostRecentFile = FindMostRecentNatFISFile(_sharedState.SplitSecondDirectory);
        if (mostRecentFile != null)
        {
            LoadedFilePath = mostRecentFile;
        }
    }

    private static string? FindMostRecentNatFISFile(string directory)
    {
        if (!Directory.Exists(directory))
            return null;

        return Directory.GetFiles(directory, "*.NatFIS")
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.CreationTime)
            .FirstOrDefault()?.FullName;
    }

    private void LoadFromEvaluationResult(EvaluationResult result)
    {
        TotalBibs = result.TotalExpectedBibs;
        CorrectBibs = result.CorrectBibs;
        MissingFinishes = result.MissingFinishes;
        SpuriousTimes = result.SpuriousTimes;
        OutOfOrderFinishes = result.OutOfOrderFinishes;
        Score = result.Score;
        Grade = result.Grade;
        HasResults = true;

        // Calculate DNF count from simulation log
        if (_sharedState.SimulationLog != null)
        {
            var expectedStatuses = _sharedState.SimulationLog.GetExpectedStatuses();
            DnfCount = expectedStatuses.Count(kvp => kvp.Value == ExpectedRaceStatus.Dnf);
        }

        // Load DNS results
        DnsCount = result.ExpectedDnsCount;
        CorrectDnsCount = result.CorrectDnsCount;
        IncorrectDnsCount = result.DnsRecordedAsFinish.Count + result.DnsMissingRecord.Count;

        // Build discrepancy list
        Discrepancies.Clear();
        foreach (var disc in result.Discrepancies)
        {
            Discrepancies.Add(new DiscrepancyItem
            {
                Bib = disc.Bib,
                Issue = disc.Issue,
                Details = FormatDiscrepancyDetails(disc)
            });
        }

        DetailedResults = result.GetSummary();
        LoadedFilePath = _sharedState.SplitSecondFilePath ?? "Real-time scoring";
        StatusMessage = result.IsPerfect
            ? "Perfect score! All bibs recorded correctly."
            : $"Final score: {Score:F1}% ({Grade})";

        OnPropertyChanged(nameof(ScoreDisplay));
        OnPropertyChanged(nameof(GradeDisplay));
    }

    [RelayCommand]
    private void LoadResultsFile()
    {
        try
        {
            var dialog = new OpenFileDialog
            {
                Title = "Open NatFIS Results File",
                Filter = "NatFIS Files (*.NatFIS)|*.NatFIS",
                Multiselect = false
            };

            if (!string.IsNullOrEmpty(_sharedState.SplitSecondDirectory) && Directory.Exists(_sharedState.SplitSecondDirectory))
            {
                dialog.InitialDirectory = _sharedState.SplitSecondDirectory;
            }

            if (dialog.ShowDialog() == true)
            {
                LoadedFilePath = dialog.FileName;
                StatusMessage = $"Loaded: {Path.GetFileName(LoadedFilePath)}";

                // Automatically evaluate if we have simulation data
                if (HasSimulationLog)
                {
                    EvaluateResults();
                }
                else
                {
                    StatusMessage = "File loaded. Run a simulation to compare results.";
                }
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error loading file: {ex.Message}";
        }
    }

    [RelayCommand]
    private void EvaluateResults()
    {
        if (string.IsNullOrEmpty(LoadedFilePath))
        {
            StatusMessage = "Please load a results file first.";
            return;
        }

        if (!HasSimulationLog || _sharedState.SimulationLog == null)
        {
            StatusMessage = "No simulation data to compare against. Run a simulation first.";
            return;
        }

        try
        {
            StatusMessage = "Evaluating results...";

            // Parse the actual results from the NatFIS file
            var actualRace = _natFISParser.Parse(LoadedFilePath);

            // Get expected statuses from simulation (includes DNFs)
            var expectedStatuses = _sharedState.SimulationLog.GetExpectedStatuses();
            var expectedDnfBibs = expectedStatuses
                .Where(kvp => kvp.Value == ExpectedRaceStatus.Dnf)
                .Select(kvp => kvp.Key)
                .ToHashSet();

            // Count expected DNFs from simulation
            DnfCount = expectedDnfBibs.Count;

            // Check which expected DNFs were incorrectly recorded as finishes
            var dnfRecordedAsFinish = new List<string>();
            foreach (var dnfBib in expectedDnfBibs)
            {
                var competitor = actualRace.Competitors.FirstOrDefault(c => c.Bib == dnfBib);
                if (competitor?.Time1 != null && competitor.Time1.IsFinished)
                {
                    dnfRecordedAsFinish.Add(dnfBib);
                }
            }

            // Get expected DNS racers
            var expectedDnsBibs = expectedStatuses
                .Where(kvp => kvp.Value == ExpectedRaceStatus.Dns)
                .Select(kvp => kvp.Key)
                .ToHashSet();

            DnsCount = expectedDnsBibs.Count;

            // Check DNS verification
            var dnsRecordedAsFinish = new List<string>();
            var dnsMissingRecord = new List<string>();
            var correctDns = 0;

            foreach (var dnsBib in expectedDnsBibs)
            {
                var competitor = actualRace.Competitors.FirstOrDefault(c => c.Bib == dnsBib);
                if (competitor?.Time1 != null)
                {
                    if (competitor.Time1.IsDNS)
                    {
                        correctDns++;
                    }
                    else if (competitor.Time1.IsFinished)
                    {
                        dnsRecordedAsFinish.Add(dnsBib);
                    }
                    else
                    {
                        // Recorded as DNF or other status - still wrong for DNS
                        dnsMissingRecord.Add(dnsBib);
                    }
                }
                else
                {
                    dnsMissingRecord.Add(dnsBib);
                }
            }

            CorrectDnsCount = correctDns;
            IncorrectDnsCount = dnsRecordedAsFinish.Count + dnsMissingRecord.Count;

            // Get expected DSQ racers
            var expectedDsqBibs = expectedStatuses
                .Where(kvp => kvp.Value == ExpectedRaceStatus.Dsq)
                .Select(kvp => kvp.Key)
                .ToHashSet();

            DsqCount = expectedDsqBibs.Count;

            // Check DSQ verification
            var dsqRecordedAsFinish = new List<string>();
            var dsqRecordedAsDnf = new List<string>();
            var dsqMissingRecord = new List<string>();
            var correctDsq = 0;

            foreach (var dsqBib in expectedDsqBibs)
            {
                var competitor = actualRace.Competitors.FirstOrDefault(c => c.Bib == dsqBib);
                if (competitor?.Time1 != null)
                {
                    if (competitor.Time1.IsDSQ)
                    {
                        correctDsq++;
                    }
                    else if (competitor.Time1.IsFinished)
                    {
                        dsqRecordedAsFinish.Add(dsqBib);
                    }
                    else if (competitor.Time1.IsDNF)
                    {
                        dsqRecordedAsDnf.Add(dsqBib);
                    }
                    else
                    {
                        dsqMissingRecord.Add(dsqBib);
                    }
                }
                else
                {
                    dsqMissingRecord.Add(dsqBib);
                }
            }

            CorrectDsqCount = correctDsq;
            IncorrectDsqCount = dsqRecordedAsFinish.Count + dsqRecordedAsDnf.Count + dsqMissingRecord.Count;

            // Get expected ReRun racers and verify they finished
            var expectedReRunBibs = expectedStatuses
                .Where(kvp => kvp.Value == ExpectedRaceStatus.ReRun)
                .Select(kvp => kvp.Key)
                .ToHashSet();

            var reRunStillDnf = new List<string>();
            var reRunMissingRecord = new List<string>();
            var correctReRun = 0;

            foreach (var reRunBib in expectedReRunBibs)
            {
                var competitor = actualRace.Competitors.FirstOrDefault(c => c.Bib == reRunBib);
                if (competitor?.Time1 != null)
                {
                    if (competitor.Time1.IsFinished)
                    {
                        correctReRun++;
                    }
                    else if (competitor.Time1.IsDNF)
                    {
                        // Re-run racer still marked as DNF - provisional re-run wasn't recorded
                        reRunStillDnf.Add(reRunBib);
                    }
                    else
                    {
                        reRunMissingRecord.Add(reRunBib);
                    }
                }
                else
                {
                    reRunMissingRecord.Add(reRunBib);
                }
            }

            var actualFinishes = actualRace.Competitors
                .Where(c => c.Time1 != null && c.Time1.IsFinished)
                .OrderBy(c => c.Time1!.MicroFinish)
                .Select(c => c.Bib)
                .ToList();

            // Get expected finish order from simulation, excluding DSQ'd racers
            // DSQ'd racers have times but don't count in the finish order
            var expectedFinishes = _sharedState.SimulationLog.GetExpectedFinishOrder()
                .Where(bib => !expectedDsqBibs.Contains(bib))
                .ToList();

            // Score the results
            var result = _scoringEngine.ScoreSimulation(expectedFinishes, actualFinishes);

            // Update UI
            TotalBibs = result.TotalExpectedBibs;
            CorrectBibs = result.CorrectBibs;
            MissingFinishes = result.MissingFinishes;
            SpuriousTimes = result.SpuriousTimes;
            OutOfOrderFinishes = result.OutOfOrderFinishes;
            Score = result.Score;
            Grade = result.Grade;
            HasResults = true;

            // Build discrepancy list
            Discrepancies.Clear();

            // Add DNF errors first (these are serious mistakes)
            foreach (var dnfBib in dnfRecordedAsFinish)
            {
                Discrepancies.Add(new DiscrepancyItem
                {
                    Bib = dnfBib,
                    Issue = "DNF recorded as finish",
                    Details = "Should be marked as DNF"
                });
            }

            // Add DNS errors
            foreach (var dnsBib in dnsRecordedAsFinish)
            {
                Discrepancies.Add(new DiscrepancyItem
                {
                    Bib = dnsBib,
                    Issue = "DNS recorded as finish",
                    Details = "Should be marked as DNS"
                });
            }

            foreach (var dnsBib in dnsMissingRecord)
            {
                Discrepancies.Add(new DiscrepancyItem
                {
                    Bib = dnsBib,
                    Issue = "DNS missing record",
                    Details = "Should be marked as DNS"
                });
            }

            // Add DSQ errors
            foreach (var dsqBib in dsqRecordedAsFinish)
            {
                Discrepancies.Add(new DiscrepancyItem
                {
                    Bib = dsqBib,
                    Issue = "DSQ not marked",
                    Details = "Should be marked as DSQ (has time but disqualified)"
                });
            }

            foreach (var dsqBib in dsqRecordedAsDnf)
            {
                Discrepancies.Add(new DiscrepancyItem
                {
                    Bib = dsqBib,
                    Issue = "DSQ marked as DNF",
                    Details = "Should be DSQ (finished but disqualified), not DNF"
                });
            }

            foreach (var dsqBib in dsqMissingRecord)
            {
                Discrepancies.Add(new DiscrepancyItem
                {
                    Bib = dsqBib,
                    Issue = "DSQ missing record",
                    Details = "Should be marked as DSQ"
                });
            }

            // Add Re-Run errors
            foreach (var reRunBib in reRunStillDnf)
            {
                Discrepancies.Add(new DiscrepancyItem
                {
                    Bib = reRunBib,
                    Issue = "Re-run still DNF",
                    Details = "Should have finished after provisional re-run"
                });
            }

            foreach (var reRunBib in reRunMissingRecord)
            {
                Discrepancies.Add(new DiscrepancyItem
                {
                    Bib = reRunBib,
                    Issue = "Re-run missing record",
                    Details = "Should have finished after provisional re-run"
                });
            }

            foreach (var disc in result.Discrepancies)
            {
                Discrepancies.Add(new DiscrepancyItem
                {
                    Bib = disc.Bib,
                    Issue = disc.Issue,
                    Details = FormatDiscrepancyDetails(disc)
                });
            }

            DetailedResults = result.GetSummary();

            var hasDnfErrors = dnfRecordedAsFinish.Count > 0;
            var hasDnsErrors = dnsRecordedAsFinish.Count > 0 || dnsMissingRecord.Count > 0;
            var hasDsqErrors = IncorrectDsqCount > 0;
            var hasReRunErrors = reRunStillDnf.Count > 0 || reRunMissingRecord.Count > 0;
            var isPerfect = result.IsPerfect && !hasDnfErrors && !hasDnsErrors && !hasDsqErrors && !hasReRunErrors;

            if (isPerfect)
            {
                StatusMessage = "Perfect score! All bibs recorded correctly.";
            }
            else if (hasDnfErrors || hasDnsErrors || hasDsqErrors || hasReRunErrors)
            {
                var errorParts = new List<string>();
                if (hasDnfErrors) errorParts.Add($"{dnfRecordedAsFinish.Count} DNF error(s)");
                if (hasDnsErrors) errorParts.Add($"{IncorrectDnsCount} DNS error(s)");
                if (hasDsqErrors) errorParts.Add($"{IncorrectDsqCount} DSQ error(s)");
                if (hasReRunErrors) errorParts.Add($"{reRunStillDnf.Count + reRunMissingRecord.Count} Re-Run error(s)");
                StatusMessage = $"Evaluation complete. {string.Join(", ", errorParts)}.";
            }
            else
            {
                StatusMessage = $"Evaluation complete. Score: {Score:F1}% ({Grade})";
            }

            OnPropertyChanged(nameof(ScoreDisplay));
            OnPropertyChanged(nameof(GradeDisplay));
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error evaluating results: {ex.Message}";
            HasResults = false;
        }
    }

    private static string FormatDiscrepancyDetails(BibDiscrepancy disc)
    {
        if (disc.ExpectedPosition.HasValue && disc.ActualPosition.HasValue)
        {
            return $"Expected #{disc.ExpectedPosition}, Actual #{disc.ActualPosition}";
        }
        if (disc.ExpectedPosition.HasValue)
        {
            return $"Expected #{disc.ExpectedPosition}";
        }
        if (disc.ActualPosition.HasValue)
        {
            return $"Actual #{disc.ActualPosition}";
        }
        return "";
    }

    [RelayCommand]
    private void ExportReport()
    {
        if (!HasResults)
        {
            StatusMessage = "No results to export.";
            return;
        }

        // For MVP, just show a message. Full export can be added later.
        StatusMessage = "Report export will be available in a future version.";
    }

    /// <summary>
    /// Shows the Referee Report dialog for reviewing and verifying DSQ'd racers.
    /// </summary>
    [RelayCommand]
    private void ShowRefereeReport()
    {
        if (!HasDsqRacers)
        {
            StatusMessage = "No DSQ'd racers to review.";
            return;
        }

        var viewModel = new RefereeReportViewModel(
            _sharedState.DsqRacers.ToList(),
            _natFISParser,
            LoadedFilePath);

        var window = new RefereeReportWindow
        {
            DataContext = viewModel,
            Owner = Application.Current.MainWindow
        };

        window.ShowDialog();
    }
}

public class DiscrepancyItem
{
    public string Bib { get; set; } = "";
    public string Issue { get; set; } = "";
    public string Details { get; set; } = "";
}
