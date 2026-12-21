using System;
using System.IO;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Simmer.Core.Audio;
using Simmer.Core.Data;
using Simmer.Core.Data.Repositories;
using Simmer.Core.Evaluation;
using Simmer.Core.NatFIS;
using Simmer.Core.Parrot.Configuration;
using Simmer.Core.Parrot.Services;
using Simmer.Core.Speech;
using Simmer.Core.Threading;
using Simmer.Core.Timing;
using Simmer.UI.Wpf.Services;
using Simmer.UI.Wpf.Threading;
using Simmer.UI.Wpf.ViewModels;
using Simmer.UI.Wpf.Views;

namespace Simmer.UI.Wpf;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    // Never change: lets a second launch find the first. Same id as the installer's AppId.
    private const string SingleInstanceMutexName = @"Local\Simmer-8C1B6E0C-6D0E-4B0A-9C55-2F1E9A7D4B31";
    private static System.Threading.Mutex? _singleInstanceMutex;

    [SupportedOSPlatform("windows")]
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Two copies would each send pulses and fight over keyboard focus.
        if (!SingleInstance.TryAcquire(SingleInstanceMutexName, out _singleInstanceMutex))
        {
            Shutdown();
            return;
        }

        // Register global exception handlers
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        var services = new ServiceCollection();
        ConfigureServices(services);
        Services = services.BuildServiceProvider();

        // Ensure database is created
        using (var scope = Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<SimmerDbContext>();
            dbContext.Database.EnsureCreated();
        }

        // Load persisted settings
        var simulationState = Services.GetRequiredService<SimulationState>();
        LoadSettings(simulationState);

        var mainWindow = new MainWindow
        {
            DataContext = Services.GetRequiredService<MainWindowViewModel>()
        };

        // Ensure PTT hook is cleaned up on exit
        this.Exit += OnExit;

        mainWindow.Show();
    }

    [SupportedOSPlatform("windows")]
    private void OnExit(object sender, ExitEventArgs e)
    {
        // Backstop: if anything still holds the process open after cleanup (audio or speech threads), end it.
        // A process left running after its window closed kept its keyboard hook and could still send keys.
        var exitCode = e.ApplicationExitCode;
        new System.Threading.Thread(() =>
        {
            System.Threading.Thread.Sleep(TimeSpan.FromSeconds(5));
            Environment.Exit(exitCode);
        }) { IsBackground = true, Name = "Exit watchdog" }.Start();

        CleanUpServices(Services);

        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
    }

    /// <summary>
    /// Stops a running simulation and releases the keyboard hook, audio devices and speech models.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private static void CleanUpServices(IServiceProvider? services)
    {
        if (services == null) return;

        try
        {
            var simulation = services.GetService<SimulationViewModel>();
            if (simulation?.IsRunning == true) simulation.StopSimulationCommand.Execute(null);
        }
        catch
        {
            // Ignore cleanup errors during shutdown
        }

        try
        {
            // The hook first: it affects every key typed on the machine.
            services.GetService<IPttStateProvider>()?.Dispose();
        }
        catch
        {
            // Ignore cleanup errors during shutdown
        }

        // Disposing the container disposes every singleton. Some wait for their worker threads, so give up
        // after a few seconds rather than hang on the way out.
        var dispose = Task.Run(() =>
        {
            try { (services as IDisposable)?.Dispose(); }
            catch { /* Ignore cleanup errors during shutdown */ }
        });
        dispose.Wait(TimeSpan.FromSeconds(3));
    }

    /// <summary>
    /// Safely invokes an action on the UI dispatcher.
    /// Returns immediately if the application is shutting down or dispatcher is unavailable.
    /// </summary>
    public static void SafeInvoke(Action action)
    {
        var app = Current;
        if (app == null) return;

        var dispatcher = app.Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted) return;

        if (dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(action);
    }

    private void OnDispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        LogException("DispatcherUnhandledException", e.Exception);
        e.Handled = true; // Prevent crash
    }

    private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            LogException("AppDomainUnhandledException", ex);
        }
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogException("UnobservedTaskException", e.Exception);
        e.SetObserved(); // Prevent crash
    }

    private static void LogException(string source, Exception ex)
    {
        try
        {
            var logger = Services?.GetService<ILogger>();
            logger?.Error(ex, "Unhandled exception from {Source}", source);
        }
        catch
        {
            // Ignore logging errors during exception handling
        }
    }

    [SupportedOSPlatform("windows")]
    private static void ConfigureServices(IServiceCollection services)
    {
        // Logging - write to both Debug output and file
        var logPath = GetLogPath();
        var logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Debug()
            .WriteTo.File(
                logPath,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
        services.AddSingleton<ILogger>(logger);

        // Database
        var dbPath = GetDatabasePath();
        services.AddDbContext<SimmerDbContext>(options =>
            options.UseSqlite($"Data Source={dbPath}"));
        services.AddSingleton<ISessionRepository, SessionRepository>();

        // Core services
        services.AddSingleton(new KokoroSynthesizer(Path.Combine(AppContext.BaseDirectory, "Models", "kokoro-en-v0_19")));
        services.AddSingleton<IRaceSpeechService, RaceSpeechService>();
        services.AddSingleton<KeystrokeTimingProvider>();
        services.AddSingleton<ITimingProvider>(sp => new PttAwareTimingProvider(
            sp.GetRequiredService<KeystrokeTimingProvider>(),
            sp.GetRequiredService<IPttStateProvider>()));
        services.AddSingleton<NatFISParser>();
        services.AddSingleton<NatFISGenerator>();
        services.AddSingleton<ScoringEngine>();
        services.AddSingleton<ResultsAnalyzer>();

        // Parrot configuration
        services.AddSingleton<ParrotConfiguration>();

        // Audio services
        services.AddSingleton<IAudioCaptureService, AudioCaptureService>();
        services.AddSingleton<IEchoCancelService, EchoCancelService>();
        services.AddSingleton<IRingBufferService, RingBufferService>();

        // Parrot services
        services.AddSingleton<ITranscriptionService, ParakeetTranscriptionService>();
        services.AddSingleton<IParrotScoringService, ParrotScoringService>();
        services.AddSingleton<IParrotWindowManager, ParrotWindowManager>();
        services.AddSingleton<TranscriptionBackgroundWorker>();
        services.AddSingleton<IPttStateProvider, PttKeyboardHook>();
        services.AddSingleton<IEventDispatcher, WpfDispatcherAdapter>();
        services.AddSingleton<IParrotOrchestrator, ParrotOrchestrator>();

        // Shared state
        services.AddSingleton<SimulationState>();

        // Print services
        services.AddSingleton<IRacePrintService, RacePrintService>();

        // ViewModels (singleton to maintain state across navigation)
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<SetupViewModel>();
        services.AddSingleton<SimulationViewModel>();
        services.AddSingleton<ResultsViewModel>();
    }

    private static string GetDatabasePath()
    {
        var simmerPath = GetAppDataPath();
        return Path.Combine(simmerPath, "simmer.db");
    }

    private static string GetLogPath()
    {
        var simmerPath = GetAppDataPath();
        var logsPath = Path.Combine(simmerPath, "Logs");
        Directory.CreateDirectory(logsPath);
        return Path.Combine(logsPath, "simmer-.log");
    }

    private static string GetAppDataPath()
    {
        var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var simmerPath = Path.Combine(appDataPath, "Simmer");
        Directory.CreateDirectory(simmerPath);
        return simmerPath;
    }

    private static string GetSettingsPath()
    {
        var simmerPath = GetAppDataPath();
        return Path.Combine(simmerPath, "settings.json");
    }

    public static void LoadSettings(SimulationState state)
    {
        try
        {
            var settingsPath = GetSettingsPath();
            if (File.Exists(settingsPath))
            {
                var json = File.ReadAllText(settingsPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json);
                if (settings != null)
                {
                    state.SplitSecondDirectory = settings.SplitSecondDirectory;
                    state.StarterVoiceName = settings.StarterVoiceName;
                    state.FinishControllerVoiceName = settings.FinishControllerVoiceName;
                    state.JuryVoiceName = settings.JuryVoiceName;
                    state.JuryRadioPttKey = settings.JuryRadioPttKey;
                }
            }
            else
            {
                // First start: use the folder where the installer puts the sample race.
                var practiceFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Simmer");
                if (Directory.Exists(practiceFolder)) state.SplitSecondDirectory = practiceFolder;
            }
        }
        catch
        {
            // Ignore settings load errors
        }
    }

    public static void SaveSettings(SimulationState state)
    {
        try
        {
            var settings = new AppSettings
            {
                SplitSecondDirectory = state.SplitSecondDirectory,
                StarterVoiceName = state.StarterVoiceName,
                FinishControllerVoiceName = state.FinishControllerVoiceName,
                JuryVoiceName = state.JuryVoiceName,
                JuryRadioPttKey = state.JuryRadioPttKey
            };
            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(GetSettingsPath(), json);
        }
        catch
        {
            // Ignore settings save errors
        }
    }
}

public class AppSettings
{
    public string? SplitSecondDirectory { get; set; }
    public string? StarterVoiceName { get; set; }
    public string? FinishControllerVoiceName { get; set; }
    public string? JuryVoiceName { get; set; }
    public string? JuryRadioPttKey { get; set; }
}
