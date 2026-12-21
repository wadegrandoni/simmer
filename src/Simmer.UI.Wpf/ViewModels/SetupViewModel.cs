using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Simmer.Core.Audio;
using Simmer.Core.Data.Repositories;
using Simmer.Core.NatFIS;
using Simmer.Core.Simulation;
using Simmer.Core.Speech;
using Simmer.Core.Timing;
using Simmer.UI.Wpf.Services;

namespace Simmer.UI.Wpf.ViewModels;

[SupportedOSPlatform("windows")]
public partial class SetupViewModel : ViewModelBase
{
    private const string SelectedMicrophoneSettingKey = "SelectedMicrophoneDeviceId";

    private readonly NatFISGenerator _natFISGenerator;
    private readonly ITimingProvider _timingProvider;
    private readonly IRaceSpeechService _speechService;
    private readonly SimulationState _sharedState;
    private readonly IAudioCaptureService _audioCapture;
    private readonly ISessionRepository _sessionRepository;
    private readonly IRacePrintService _printService;
    private DispatcherTimer? _levelUpdateTimer;
    private bool _startedCaptureForMonitoring;

    [ObservableProperty]
    private string _raceName = "Practice Race";

    [ObservableProperty]
    private string _raceLocation = "Training Hill";

    [ObservableProperty]
    private int _competitorCount = 20;

    [ObservableProperty]
    private bool _randomOrder = false;

    [ObservableProperty]
    private string _selectedRaceType = "Slalom";

    [ObservableProperty]
    private string _selectedGender = "Men";

    [ObservableProperty]
    private double _simulationSpeed = 1.0;

    [ObservableProperty]
    private string _statusMessage = "Configure your race simulation settings.";

    [ObservableProperty]
    private string _generatedFilePath = string.Empty;

    [ObservableProperty]
    private bool _isConnectionTested;

    [ObservableProperty]
    private bool _splitSecondAvailable;

    /// <summary>
    /// Set when Split Second has a timer selected, in which case it ignores F11/F12. Empty when all is well.
    /// </summary>
    [ObservableProperty]
    private string _splitSecondTimerWarning = string.Empty;

    [ObservableProperty]
    private string? _selectedStarterVoice;

    [ObservableProperty]
    private string? _selectedFinishVoice;

    [ObservableProperty]
    private string? _selectedJuryVoice;

    [ObservableProperty]
    private string _splitSecondDirectory = string.Empty;

    [ObservableProperty]
    private string _splitSecondFilePath = string.Empty;

    [ObservableProperty]
    private string _autoDetectedFileName = string.Empty;

    [ObservableProperty]
    private bool _hasSplitSecondFile;

    [ObservableProperty]
    private bool _hasSplitSecondDirectory;

    [ObservableProperty]
    private string _fileDetectionWarning = string.Empty;

    [ObservableProperty]
    private int _startIntervalSeconds = 30;

    [ObservableProperty]
    private int _startIntervalMinSeconds = 20;

    [ObservableProperty]
    private int _startIntervalMaxSeconds = 60;

    [ObservableProperty]
    private double _startIntervalVariabilitySeconds = 10.0;

    [ObservableProperty]
    private double _variabilityMinSeconds = 0;

    [ObservableProperty]
    private double _variabilityMaxSeconds = 15;

    [ObservableProperty]
    private bool _useFullInterval = true;

    [ObservableProperty]
    private bool _skipForerunners = false;

    [ObservableProperty]
    private string _selectedJuryPttKey = "Ctrl";

    [ObservableProperty]
    private int _dnfPercentage = 15;

    [ObservableProperty]
    private int _dnsPercentage = 10;

    [ObservableProperty]
    private bool _resendDnsLater = true;

    [ObservableProperty]
    private int _juryDsqPercentage = 10;

    [ObservableProperty]
    private int _falseStartFinishCount = 2;

    [ObservableProperty]
    private int _reRunCount = 0;

    [ObservableProperty]
    private int _averageRunTimeSeconds = 45;

    [ObservableProperty]
    private ObservableCollection<AudioDeviceInfo> _availableMicrophones = [];

    [ObservableProperty]
    private AudioDeviceInfo? _selectedMicrophone;

    [ObservableProperty]
    private float _microphoneLevel;

    [ObservableProperty]
    private bool _isMicrophoneTesting;

    public string[] RaceTypes { get; } = ["Slalom", "Giant Slalom", "Super-G", "Downhill"];
    public string[] Genders { get; } = ["Men", "Women"];
    public string[] JuryPttKeyOptions { get; } = ["Ctrl", "Alt", "Win"];
    public ObservableCollection<string> AvailableVoices { get; } = new();

    public SetupViewModel(
        NatFISGenerator natFISGenerator,
        ITimingProvider timingProvider,
        IRaceSpeechService speechService,
        SimulationState sharedState,
        IAudioCaptureService audioCapture,
        ISessionRepository sessionRepository,
        IRacePrintService printService)
    {
        _natFISGenerator = natFISGenerator;
        _timingProvider = timingProvider;
        _speechService = speechService;
        _sharedState = sharedState;
        _audioCapture = audioCapture;
        _sessionRepository = sessionRepository;
        _printService = printService;

        LoadAvailableVoices();
        LoadPersistedDirectory();
        CheckSplitSecondTimerSettings();
        _ = LoadMicrophonesAsync();
    }

    /// <summary>
    /// Warns when Split Second is set up with a timer: it then runs in demo mode and ignores the pulses.
    /// </summary>
    /// <returns>True if Split Second should accept F11/F12.</returns>
    public bool CheckSplitSecondTimerSettings()
    {
        var warning = Simmer.Core.Interop.SplitSecondSettings.CurrentWarning();
        SplitSecondTimerWarning = warning ?? string.Empty;
        return warning == null;
    }

    private void LoadPersistedDirectory()
    {
        // Load persisted directory from shared state (will be loaded from settings file on app start)
        if (!string.IsNullOrEmpty(_sharedState.SplitSecondDirectory))
        {
            SplitSecondDirectory = _sharedState.SplitSecondDirectory;
            HasSplitSecondDirectory = true;
            RefreshAutoDetectedFile();
        }

        // Load persisted PTT key setting (default to Ctrl if not set)
        if (!string.IsNullOrEmpty(_sharedState.JuryRadioPttKey) &&
            JuryPttKeyOptions.Contains(_sharedState.JuryRadioPttKey))
        {
            SelectedJuryPttKey = _sharedState.JuryRadioPttKey;
        }
    }

    private async Task LoadMicrophonesAsync()
    {
        // Get saved device ID
        string? savedDeviceId = null;
        try
        {
            var setting = await _sessionRepository.GetSettingAsync(SelectedMicrophoneSettingKey);
            savedDeviceId = setting?.Value;
        }
        catch
        {
            // Ignore load errors
        }

        var devices = _audioCapture.GetAvailableDevices();

        // Update UI on dispatcher thread
        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            AvailableMicrophones.Clear();
            AudioDeviceInfo? deviceToSelect = null;

            foreach (var device in devices)
            {
                AvailableMicrophones.Add(device);

                // Prefer saved device, fall back to default
                if (savedDeviceId != null && device.DeviceId == savedDeviceId)
                {
                    deviceToSelect = device;
                }
                else if (deviceToSelect == null && device.IsDefault)
                {
                    deviceToSelect = device;
                }
            }

            if (deviceToSelect != null)
            {
                SelectedMicrophone = deviceToSelect;
            }
        });
    }

    partial void OnSelectedMicrophoneChanged(AudioDeviceInfo? value)
    {
        if (value != null)
        {
            _audioCapture.SelectDevice(value.DeviceId);
            _ = SaveSelectedMicrophoneAsync(value.DeviceId);
        }
    }

    private async Task SaveSelectedMicrophoneAsync(string deviceId)
    {
        try
        {
            await _sessionRepository.SetSettingAsync(SelectedMicrophoneSettingKey, deviceId);
        }
        catch
        {
            // Ignore save errors - not critical
        }
    }

    [RelayCommand]
    private void RefreshMicrophones()
    {
        _ = LoadMicrophonesAsync();
    }

    [RelayCommand]
    private void TestMicrophone()
    {
        if (IsMicrophoneTesting)
        {
            StopLevelMonitoring();
            IsMicrophoneTesting = false;
        }
        else
        {
            StartLevelMonitoring();
            IsMicrophoneTesting = true;
        }
    }

    private void StartLevelMonitoring()
    {
        if (_levelUpdateTimer != null) return;

        _startedCaptureForMonitoring = !_audioCapture.IsCapturing;
        if (_startedCaptureForMonitoring)
            _audioCapture.StartCapture();

        _levelUpdateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _levelUpdateTimer.Tick += (s, e) => MicrophoneLevel = _audioCapture.CurrentLevel;
        _levelUpdateTimer.Start();
    }

    public void StopLevelMonitoring()
    {
        _levelUpdateTimer?.Stop();
        _levelUpdateTimer = null;
        MicrophoneLevel = 0;

        if (_startedCaptureForMonitoring)
        {
            _audioCapture.StopCapture();
            _startedCaptureForMonitoring = false;
        }

        IsMicrophoneTesting = false;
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

    [RelayCommand]
    private void RefreshAutoDetectedFile()
    {
        if (string.IsNullOrEmpty(SplitSecondDirectory) || !Directory.Exists(SplitSecondDirectory))
        {
            AutoDetectedFileName = string.Empty;
            SplitSecondFilePath = string.Empty;
            HasSplitSecondFile = false;
            FileDetectionWarning = HasSplitSecondDirectory ? "Directory not found." : string.Empty;
            return;
        }

        var mostRecentFile = FindMostRecentNatFISFile(SplitSecondDirectory);
        if (mostRecentFile != null)
        {
            if (SelectRaceFile(mostRecentFile))
            {
                StatusMessage = $"Auto-detected: {AutoDetectedFileName}";
            }
        }
        else
        {
            AutoDetectedFileName = string.Empty;
            SplitSecondFilePath = string.Empty;
            HasSplitSecondFile = false;
            FileDetectionWarning = "No .NatFIS files found in directory.";
        }
    }

    /// <summary>
    /// Makes a file the race to simulate and score. If it cannot be read, no file is left selected, so that
    /// a previously loaded race is never simulated under this file's name.
    /// </summary>
    private bool SelectRaceFile(string filePath)
    {
        try
        {
            _sharedState.CurrentRace = new NatFISParser().Parse(filePath);
            SplitSecondFilePath = filePath;
            AutoDetectedFileName = Path.GetFileName(filePath);
            HasSplitSecondFile = true;
            FileDetectionWarning = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            _sharedState.CurrentRace = null;
            SplitSecondFilePath = string.Empty;
            AutoDetectedFileName = string.Empty;
            HasSplitSecondFile = false;
            FileDetectionWarning = $"Could not read {Path.GetFileName(filePath)}: {ex.Message}";
            StatusMessage = $"Error parsing file: {ex.Message}";
            return false;
        }
    }

    private void LoadAvailableVoices()
    {
        AvailableVoices.Clear();
        foreach (var voice in _speechService.GetAvailableVoices())
        {
            AvailableVoices.Add(voice);
        }

        // Restore persisted selections if available, otherwise use defaults
        if (AvailableVoices.Count > 0)
        {

            SelectedStarterVoice = _sharedState.StarterVoiceName is { } persistedStarterDisplay && AvailableVoices.Contains(persistedStarterDisplay)
                ? persistedStarterDisplay
                : AvailableVoices[0];

            SelectedFinishVoice = _sharedState.FinishControllerVoiceName is { } persistedFinishDisplay && AvailableVoices.Contains(persistedFinishDisplay)
                ? persistedFinishDisplay
                : AvailableVoices.Count > 1 ? AvailableVoices[1] : AvailableVoices[0];

            SelectedJuryVoice = _sharedState.JuryVoiceName is { } persistedJuryDisplay && AvailableVoices.Contains(persistedJuryDisplay)
                ? persistedJuryDisplay
                : AvailableVoices.Count > 2 ? AvailableVoices[2] : AvailableVoices[0];
        }
    }

    partial void OnSelectedRaceTypeChanged(string value)
    {
        var raceTypeCode = GetRaceTypeCode(value);
        var defaults = RaceConfiguration.GetStartIntervalDefaults(raceTypeCode);

        StartIntervalSeconds = defaults.DefaultSeconds;
        StartIntervalMinSeconds = defaults.MinSeconds;
        StartIntervalMaxSeconds = defaults.MaxSeconds;
    }

    partial void OnSelectedJuryPttKeyChanged(string value)
    {
        _sharedState.JuryRadioPttKey = value;
        App.SaveSettings(_sharedState);
    }

    public void SaveConfiguration()
    {
        _sharedState.Configuration = CreateConfiguration();
        _sharedState.IsSimulationComplete = false;
        _sharedState.SimulationLog = null;
        _sharedState.StarterVoiceName = SelectedStarterVoice;
        _sharedState.FinishControllerVoiceName = SelectedFinishVoice;
        _sharedState.JuryVoiceName = SelectedJuryVoice;
        _sharedState.SplitSecondFilePath = HasSplitSecondFile ? SplitSecondFilePath : null;
        _sharedState.FinalEvaluationResult = null;

        // Ensure we have a race with forerunners
        if (_sharedState.CurrentRace == null)
        {
            var raceTypeCode = GetRaceTypeCode(SelectedRaceType);
            _sharedState.CurrentRace = _natFISGenerator.GenerateRace(
                RaceName, raceTypeCode, SelectedGender, CompetitorCount, true, RandomOrder);
        }
    }

    public RaceConfiguration CreateConfiguration()
    {
        var raceTypeCode = GetRaceTypeCode(SelectedRaceType);
        var defaults = RaceConfiguration.GetStartIntervalDefaults(raceTypeCode);

        return new RaceConfiguration
        {
            RaceName = RaceName,
            RaceType = raceTypeCode,
            Gender = SelectedGender,
            CompetitorCount = CompetitorCount,
            SimulationSpeed = SimulationSpeed,
            AverageRunTimeSeconds = AverageRunTimeSeconds,
            InterStartIntervalSeconds = StartIntervalSeconds,
            StartIntervalVariabilitySeconds = StartIntervalVariabilitySeconds,
            UseExplicitGoCommand = defaults.UseGoCommand,
            ShowCountdownTimer = defaults.ShowCountdown,
            UseFullInterval = UseFullInterval,
            SkipForerunners = SkipForerunners,
            DnfPercentage = DnfPercentage,
            DnsPercentage = DnsPercentage,
            ResendDnsLater = ResendDnsLater,
            JuryDsqPercentage = JuryDsqPercentage,
            FalseStartFinishCount = FalseStartFinishCount,
            ReRunCount = ReRunCount
        };
    }

    private static string GetRaceTypeCode(string raceType) => raceType switch
    {
        "Slalom" => "SL",
        "Giant Slalom" => "GS",
        "Super-G" => "SG",
        "Downhill" => "DH",
        _ => "SL"
    };

    [RelayCommand]
    private async Task GenerateNatFISFileAsync()
    {
        StatusMessage = "Generating NatFIS file...";

        try
        {
            var raceTypeCode = GetRaceTypeCode(SelectedRaceType);
            var race = _natFISGenerator.GenerateRace(RaceName, raceTypeCode, SelectedGender, CompetitorCount, true, RandomOrder);
            _sharedState.CurrentRace = race;

            // Show save file dialog
            var dialog = new SaveFileDialog
            {
                Title = "Save NatFIS File",
                FileName = NatFISGenerator.GenerateSuggestedFileName(RaceName, raceTypeCode, SelectedGender),
                Filter = "NatFIS Files (*.NatFIS)|*.NatFIS",
                DefaultExt = ".NatFIS"
            };

            if (dialog.ShowDialog() == true)
            {
                var filePath = dialog.FileName;
                _natFISGenerator.SaveToFile(race, filePath);
                GeneratedFilePath = filePath;
                StatusMessage = $"NatFIS file saved: {Path.GetFileName(filePath)}";

                // Wait a moment for file system to settle, then use this file. Auto-detection could pick
                // another one, because Split Second re-creates the race it has open each time it saves.
                await Task.Delay(500);
                SelectRaceFile(filePath);
            }
            else
            {
                StatusMessage = "File save cancelled.";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error generating file: {ex.Message}";
        }
    }

    [RelayCommand]
    private void TestConnection()
    {
        StatusMessage = "Testing Split Second connection...";

        try
        {
            SplitSecondAvailable = _timingProvider.IsTargetWindowAvailable();
            var practiceMode = CheckSplitSecondTimerSettings();

            if (SplitSecondAvailable)
            {
                var windowTitle = _timingProvider.GetTargetWindowTitle();
                StatusMessage = practiceMode
                    ? $"Split Second found: {windowTitle}"
                    : $"Split Second found: {windowTitle}. WARNING: {SplitSecondTimerWarning}";
                IsConnectionTested = true;
            }
            else
            {
                StatusMessage = "Split Second not found. Please start Split Second and try again.";
                IsConnectionTested = false;
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error testing connection: {ex.Message}";
            IsConnectionTested = false;
            SplitSecondAvailable = false;
        }
    }

    /// <summary>A sent pulse only proves the key was pressed; Split Second ignores it with a timer selected.</summary>
    private string PulseSentMessage(string sent) =>
        CheckSplitSecondTimerSettings() ? sent : $"{sent} WARNING: {SplitSecondTimerWarning}";

    [RelayCommand]
    private async Task SendTestStartAsync()
    {
        try
        {
            var success = await _timingProvider.SendStartPulseAsync();
            StatusMessage = success
                ? PulseSentMessage("Test start pulse (F11) sent to Split Second.")
                : "Failed to send start pulse - could not focus Split Second window.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error sending start pulse: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task SendTestFinishAsync()
    {
        try
        {
            var success = await _timingProvider.SendFinishPulseAsync();
            StatusMessage = success
                ? PulseSentMessage("Test finish pulse (F12) sent to Split Second.")
                : "Failed to send finish pulse - could not focus Split Second window.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error sending finish pulse: {ex.Message}";
        }
    }

    [RelayCommand]
    private void TestStarterVoice()
    {
        try
        {
            if (!string.IsNullOrEmpty(SelectedStarterVoice))
            {
                _speechService.SetStarterVoice(SelectedStarterVoice);
            }
            _speechService.SpeakStarterCall(new Bib(1), new Bib(2));
            StatusMessage = $"Starter voice test: \"{SelectedStarterVoice ?? "default"}\"";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error testing starter voice: {ex.Message}";
        }
    }

    [RelayCommand]
    private void TestFinishVoice()
    {
        try
        {
            if (!string.IsNullOrEmpty(SelectedFinishVoice))
            {
                _speechService.SetFinishControllerVoice(SelectedFinishVoice);
            }
            _speechService.SpeakFinishSight(new Bib(1));
            StatusMessage = $"Finish controller voice test: \"{SelectedFinishVoice ?? "default"}\"";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error testing finish voice: {ex.Message}";
        }
    }

    [RelayCommand]
    private void TestJuryVoice()
    {
        try
        {
            if (!string.IsNullOrEmpty(SelectedJuryVoice))
            {
                _speechService.SetJuryVoice(SelectedJuryVoice);
            }
            var profile = Simmer.Core.Speech.VoiceProfile.Jury;
            if (!string.IsNullOrEmpty(SelectedJuryVoice))
            {
                profile = profile with { VoiceName = SelectedJuryVoice };
            }
            _speechService.Speak("Bib 1 abandoned course", profile);
            StatusMessage = $"Jury voice test: \"{SelectedJuryVoice ?? "default"}\"";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error testing jury voice: {ex.Message}";
        }
    }

    [RelayCommand]
    private void BrowseSplitSecondDirectory()
    {
        try
        {
            // Use WinForms FolderBrowserDialog for folder selection
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Select Split Second Race Folder",
                ShowNewFolderButton = false,
                UseDescriptionForTitle = true
            };

            if (!string.IsNullOrEmpty(SplitSecondDirectory) && Directory.Exists(SplitSecondDirectory))
            {
                dialog.SelectedPath = SplitSecondDirectory;
            }

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                SplitSecondDirectory = dialog.SelectedPath;
                HasSplitSecondDirectory = true;
                _sharedState.SplitSecondDirectory = SplitSecondDirectory;

                // Persist the directory setting
                App.SaveSettings(_sharedState);

                RefreshAutoDetectedFile();
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error selecting folder: {ex.Message}";
        }
    }

    [RelayCommand]
    private void BrowseSplitSecondFile()
    {
        try
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select Split Second Race File",
                Filter = "NatFIS Files (*.NatFIS)|*.NatFIS",
                Multiselect = false
            };

            if (!string.IsNullOrEmpty(SplitSecondDirectory) && Directory.Exists(SplitSecondDirectory))
            {
                dialog.InitialDirectory = SplitSecondDirectory;
            }

            if (dialog.ShowDialog() == true)
            {
                if (SelectRaceFile(dialog.FileName))
                {
                    StatusMessage = $"Monitoring file: {AutoDetectedFileName}";
                }
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error selecting file: {ex.Message}";
        }
    }

    [RelayCommand]
    private void ClearSplitSecondDirectory()
    {
        SplitSecondDirectory = string.Empty;
        SplitSecondFilePath = string.Empty;
        AutoDetectedFileName = string.Empty;
        HasSplitSecondDirectory = false;
        HasSplitSecondFile = false;
        FileDetectionWarning = string.Empty;
        _sharedState.SplitSecondDirectory = null;

        // Persist the cleared setting
        App.SaveSettings(_sharedState);

        StatusMessage = "Real-time scoring disabled.";
    }

    [RelayCommand]
    private void PrintTimingWorksheet()
    {
        try
        {
            var date = DateTime.Today.ToString("yyyy-MM-dd");
            var eventName = RaceName;
            var gender = SelectedGender;
            var run = "Run 1";
            var system = "A";

            _printService.PrintTimingWorksheet(date, eventName, gender, run, system);
            StatusMessage = "Timing worksheet sent to printer.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error printing worksheet: {ex.Message}";
        }
    }

    [RelayCommand]
    private void PrintStartList()
    {
        try
        {
            if (_sharedState.CurrentRace == null)
            {
                StatusMessage = "No race data available. Generate a NatFIS file or load one first.";
                return;
            }

            var race = _sharedState.CurrentRace;
            var clubName = race.Header?.Organization ?? "";
            var raceInfo = $"{race.Header?.RaceName ?? RaceName} - {SelectedGender} - {DateTime.Today:yyyy-MM-dd}";

            _printService.PrintStartList(race, clubName, raceInfo);
            StatusMessage = "Start list sent to printer.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error printing start list: {ex.Message}";
        }
    }

    [RelayCommand]
    private void PrintCheatSheet()
    {
        try
        {
            _printService.PrintCheatSheet();
            StatusMessage = "Cheat sheet generated.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error printing cheat sheet: {ex.Message}";
        }
    }
}
