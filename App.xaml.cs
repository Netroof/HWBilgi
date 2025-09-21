using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using HardwareInfoApp.Services;
using HardwareInfoApp.Repositories;
using HardwareInfoApp.ViewModels;

namespace HardwareInfoApp;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Set up global exception handling
        SetupExceptionHandling();

        try
        {
            // Configure services
            var services = new ServiceCollection();
            ConfigureServices(services);
            _serviceProvider = services.BuildServiceProvider();

            // Create and show main window
            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            HandleStartupException(ex);
        }
    }

    private void SetupExceptionHandling()
    {
        // Handle unhandled exceptions in UI thread
        DispatcherUnhandledException += (sender, e) =>
        {
            HandleUnhandledException(e.Exception);
            e.Handled = true;
        };

        // Handle unhandled exceptions in background threads
        AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
        {
            if (e.ExceptionObject is Exception ex)
            {
                HandleUnhandledException(ex);
            }
        };

        // Handle task exceptions
        TaskScheduler.UnobservedTaskException += (sender, e) =>
        {
            HandleUnhandledException(e.Exception);
            e.SetObserved();
        };
    }

    private void HandleStartupException(Exception ex)
    {
        var message = $"Uygulama başlatılırken hata oluştu:\n\n{ex.Message}";
        MessageBox.Show(message, "Başlatma Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }

    private void HandleUnhandledException(Exception ex)
    {
        var message = $"Beklenmeyen bir hata oluştu:\n\n{ex.Message}\n\nUygulama kapatılacak.";
        MessageBox.Show(message, "Kritik Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        
        // Log the exception (in a real app, you'd use a logging framework)
        LogException(ex);
        
        Shutdown(1);
    }

    private void LogException(Exception ex)
    {
        try
        {
            var logPath = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HardwareInfoApp",
                "Logs");

            Directory.CreateDirectory(logPath);

            var logFile = System.IO.Path.Combine(logPath, $"error_{DateTime.Now:yyyyMMdd}.log");
            var logEntry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] UNHANDLED EXCEPTION: {ex}\n\n";

            File.AppendAllText(logFile, logEntry);
        }
        catch
        {
            // If logging fails, just write to debug output
            System.Diagnostics.Debug.WriteLine($"Unhandled Exception: {ex}");
        }
    }

    public static void LogError(string message, Exception? exception = null)
    {
        if (Current is App app)
        {
            try
            {
                var logPath = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "HardwareInfoApp",
                    "Logs");

                Directory.CreateDirectory(logPath);

                var logFile = System.IO.Path.Combine(logPath, $"app_{DateTime.Now:yyyyMMdd}.log");
                var logEntry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] ERROR: {message}";
                
                if (exception != null)
                {
                    logEntry += $"\nException: {exception}";
                }
                
                logEntry += "\n\n";

                File.AppendAllText(logFile, logEntry);
            }
            catch
            {
                System.Diagnostics.Debug.WriteLine($"Error: {message}");
                if (exception != null)
                {
                    System.Diagnostics.Debug.WriteLine($"Exception: {exception}");
                }
            }
        }
    }

    private void ConfigureServices(IServiceCollection services)
    {
        // Register repositories with appropriate lifetimes
        services.AddSingleton<IHardwareInfoRepository, WmiHardwareInfoRepository>();

        // Register services with appropriate lifetimes
        services.AddSingleton<IHardwareInfoService, HardwareInfoService>();

        // Register ViewModels - Transient for fresh instances
        services.AddTransient<MainViewModel>();

        // Register Views - Transient for fresh instances
        services.AddTransient<MainWindow>();

        // Register additional services if needed
        services.AddSingleton<WmiConnectionManager>();
        services.AddTransient<WmiQueryHelper>();
        services.AddTransient<WmiRetryPolicy>();
    }

    public static T GetService<T>() where T : class
    {
        if (Current is App app && app._serviceProvider != null)
        {
            return app._serviceProvider.GetRequiredService<T>();
        }
        throw new InvalidOperationException("Service provider is not available");
    }

    public static T? GetOptionalService<T>() where T : class
    {
        if (Current is App app && app._serviceProvider != null)
        {
            return app._serviceProvider.GetService<T>();
        }
        return null;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }
}

