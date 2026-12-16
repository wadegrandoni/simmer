using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simmer.Core.Parrot.Types;

namespace Simmer.UI.Wpf.ViewModels;

/// <summary>
/// ViewModel for a role-specific feedback section.
/// Displays communication history with Said/Heard entries and statistics.
/// </summary>
public partial class RoleFeedbackViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _roleName = "Role";

    [ObservableProperty]
    private RoleType _roleType;

    [ObservableProperty]
    private bool _showPttIndicator;

    [ObservableProperty]
    private bool _isPttHeld;

    [ObservableProperty]
    private string _pttKeyTooltip = "Hold Ctrl key to transmit";

    [ObservableProperty]
    private int _totalCount;

    [ObservableProperty]
    private int _passCount;

    [ObservableProperty]
    private int _failCount;

    [ObservableProperty]
    private double _passRate;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private bool _hasError;

    /// <summary>
    /// Whether to show the "Request Hand Time" button.
    /// Only shown for Starter and Finish Controller roles, not Jury.
    /// </summary>
    [ObservableProperty]
    private bool _showHandTimeButton;

    /// <summary>
    /// Whether the hand time button should be enabled.
    /// Disabled when no racer has started/finished yet.
    /// </summary>
    [ObservableProperty]
    private bool _canRequestHandTime;

    /// <summary>
    /// Command to request a hand time announcement.
    /// Set externally by SimulationViewModel.
    /// </summary>
    public ICommand? RequestHandTimeCommand { get; set; }

    /// <summary>
    /// History of all communications for this role.
    /// </summary>
    public ObservableCollection<RoleCallEntry> Entries { get; } = new();

    /// <summary>
    /// The most recent entry.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLatestEntry))]
    private RoleCallEntry? _latestEntry;

    public bool HasLatestEntry => LatestEntry != null;

    /// <summary>
    /// Design-time constructor.
    /// </summary>
    public RoleFeedbackViewModel()
    {
    }

    /// <summary>
    /// Runtime constructor.
    /// </summary>
    public RoleFeedbackViewModel(RoleType roleType, string roleName, bool showPttIndicator = false)
    {
        RoleType = roleType;
        RoleName = roleName;
        ShowPttIndicator = showPttIndicator;
    }

    /// <summary>
    /// Adds a "Said" entry for when the system announces something.
    /// </summary>
    public void AddSaidEntry(string text, string? bib = null, string? description = null)
    {
        var entry = new RoleCallEntry
        {
            Timestamp = DateTime.Now,
            MessageType = MessageType.Said,
            Text = text,
            Bib = bib,
            Description = description
        };

        App.SafeInvoke(() =>
        {
            Entries.Insert(0, entry);  // Insert at top (newest first)
            LatestEntry = entry;
        });
    }

    /// <summary>
    /// Adds a "Heard" entry for what the operator said back.
    /// </summary>
    public void AddHeardEntry(string text, bool passed, string? reason = null, string? bib = null, string? description = null)
    {
        var entry = new RoleCallEntry
        {
            Timestamp = DateTime.Now,
            MessageType = MessageType.Heard,
            Text = text,
            Passed = passed,
            Reason = reason,
            Bib = bib,
            Description = description
        };

        App.SafeInvoke(() =>
        {
            Entries.Insert(0, entry);  // Insert at top (newest first)
            LatestEntry = entry;
            UpdateStatistics();
        });
    }

    /// <summary>
    /// Adds a "Skipped" entry for overlapping communications.
    /// </summary>
    public void AddSkippedEntry(string? bib = null)
    {
        var entry = new RoleCallEntry
        {
            Timestamp = DateTime.Now,
            MessageType = MessageType.Skipped,
            Text = "Overlapping comms",
            Bib = bib
        };

        App.SafeInvoke(() =>
        {
            Entries.Insert(0, entry);  // Insert at top (newest first)
            LatestEntry = entry;
        });
    }

    /// <summary>
    /// Sets the PTT held state.
    /// </summary>
    public void SetPttHeld(bool isHeld)
    {
        App.SafeInvoke(() =>
        {
            IsPttHeld = isHeld;
        });
    }

    /// <summary>
    /// Sets an error message.
    /// </summary>
    public void SetError(string message)
    {
        App.SafeInvoke(() =>
        {
            ErrorMessage = message;
            HasError = true;
        });
    }

    [RelayCommand]
    private void DismissError()
    {
        ErrorMessage = null;
        HasError = false;
    }

    [RelayCommand]
    private void ClearHistory()
    {
        Entries.Clear();
        LatestEntry = null;
        UpdateStatistics();
    }

    /// <summary>
    /// Loads history from a RoleCallHistory object.
    /// Entries are reversed so newest appears at top.
    /// </summary>
    public void LoadHistory(RoleCallHistory history)
    {
        App.SafeInvoke(() =>
        {
            Entries.Clear();
            // Add in reverse order so newest is at top
            foreach (var entry in history.Entries.Reverse())
            {
                Entries.Add(entry);
            }
            LatestEntry = Entries.FirstOrDefault();
            UpdateStatistics();
        });
    }

    private void UpdateStatistics()
    {
        // Only count Heard entries for statistics
        TotalCount = Entries.Count(e => e.MessageType == MessageType.Heard && e.Passed.HasValue);
        PassCount = Entries.Count(e => e.MessageType == MessageType.Heard && e.Passed == true);
        FailCount = Entries.Count(e => e.MessageType == MessageType.Heard && e.Passed == false);
        PassRate = TotalCount > 0 ? (double)PassCount / TotalCount * 100 : 0;
    }
}
