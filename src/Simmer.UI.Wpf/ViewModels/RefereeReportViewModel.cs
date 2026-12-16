using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Runtime.Versioning;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simmer.Core.Evaluation;
using Simmer.Core.NatFIS;
using Simmer.Core.Scenarios.FinishPlans;

namespace Simmer.UI.Wpf.ViewModels;

[SupportedOSPlatform("windows")]
public partial class RefereeReportViewModel : ObservableObject
{
    private readonly NatFISParser _natFISParser;
    private readonly StatusVerifier _statusVerifier = new();
    private readonly string _natFilePath;

    [ObservableProperty]
    private ObservableCollection<DsqEntryViewModel> _dsqEntries = new();

    [ObservableProperty]
    private bool _hasAppliedDsqs;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private string _statusColorName = "Gray";

    public bool CanVerify => HasAppliedDsqs && !string.IsNullOrEmpty(_natFilePath);

    public RefereeReportViewModel(
        IReadOnlyList<DsqInfo> dsqRacers,
        NatFISParser natFISParser,
        string natFilePath)
    {
        _natFISParser = natFISParser;
        _natFilePath = natFilePath;

        foreach (var dsq in dsqRacers)
        {
            DsqEntries.Add(new DsqEntryViewModel
            {
                Bib = dsq.Bib.Value,
                GateNumber = dsq.GateNumber,
                Reason = dsq.Reason,
                VerificationStatus = "Pending"
            });
        }
    }

    partial void OnHasAppliedDsqsChanged(bool value)
    {
        OnPropertyChanged(nameof(CanVerify));
    }

    [RelayCommand]
    private void VerifyNatFile()
    {
        if (string.IsNullOrEmpty(_natFilePath))
        {
            StatusMessage = "No NAT file loaded. Please load the NatFIS file from Split Second first.";
            StatusColorName = "Red";
            return;
        }

        try
        {
            var race = _natFISParser.Parse(_natFilePath);
            var allErrors = new List<string>();
            var passedCount = 0;

            foreach (var entry in DsqEntries)
            {
                var errors = _statusVerifier.VerifyDsqStatus(entry.Bib, entry.GateNumber, race);
                if (errors.Count == 0)
                {
                    entry.VerificationStatus = "Verified";
                    passedCount++;
                }
                else
                {
                    entry.VerificationStatus = "Failed";
                    allErrors.AddRange(errors);
                }
            }

            if (allErrors.Count == 0)
            {
                StatusMessage = $"All {passedCount} DSQ(s) verified successfully in the NAT file.";
                StatusColorName = "Green";
            }
            else
            {
                StatusMessage = $"{passedCount}/{DsqEntries.Count} verified. Errors:\n" +
                                string.Join("\n", allErrors);
                StatusColorName = "Red";
            }
        }
        catch (System.Exception ex)
        {
            StatusMessage = $"Error reading NAT file: {ex.Message}";
            StatusColorName = "Red";
        }
    }
}

public partial class DsqEntryViewModel : ObservableObject
{
    [ObservableProperty]
    private string _bib = "";

    [ObservableProperty]
    private int _gateNumber;

    [ObservableProperty]
    private string _reason = "";

    [ObservableProperty]
    private string _verificationStatus = "Pending";
}
