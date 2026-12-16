using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using LibVLCSharp.Shared;

namespace ChiyuriPlayer.PC;

public partial class App : Application
{
    private static string? _startupLogPath;

    protected override void OnStartup(StartupEventArgs e)
    {
        try
        {
            var logDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ChiyuriPlayer", "Logs");
            Directory.CreateDirectory(logDirectory);
            _startupLogPath = Path.Combine(logDirectory, "startup.log");

            Trace.Listeners.Add(new TextWriterTraceListener(_startupLogPath));
            Trace.AutoFlush = true;
            Trace.WriteLine($"[{DateTimeOffset.Now:O}] ChiyuriPlayer startup");
            Trace.WriteLine($"BaseDirectory: {AppContext.BaseDirectory}");
            Trace.WriteLine($"ProcessArchitecture: {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");

            DispatcherUnhandledException += (_, args) =>
            {
                WriteFatal("WPF dispatcher exception", args.Exception);
                args.Handled = true;
                MessageBox.Show(
                    $"Не удалось запустить ChiyuriPlayer. Диагностика сохранена в:\n{_startupLogPath}\n\n{args.Exception.Message}",
                    "ChiyuriPlayer - ошибка запуска", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(-1);
            };

            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
                WriteFatal("AppDomain unhandled exception", args.ExceptionObject as Exception);

            TaskScheduler.UnobservedTaskException += (_, args) =>
            {
                WriteFatal("Unobserved task exception", args.Exception);
                args.SetObserved();
            };

            Trace.WriteLine("Initializing LibVLCSharp native runtime...");
            Core.Initialize();
            Trace.WriteLine("LibVLCSharp native runtime initialized.");
        }
        catch (Exception ex)
        {
            WriteFatal("Fatal startup initialization error", ex);
            MessageBox.Show(
                $"Не удалось инициализировать мультимедийный движок. Диагностика сохранена в:\n{_startupLogPath}\n\n{ex}",
                "ChiyuriPlayer - ошибка запуска", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
            return;
        }

        base.OnStartup(e);
    }

    private static void WriteFatal(string source, Exception? exception)
    {
        try
        {
            Trace.WriteLine($"FATAL_STARTUP: {source}");
            Trace.WriteLine(exception?.ToString() ?? "No exception details available.");
            Trace.Flush();
        }
        catch { }
    }
}
