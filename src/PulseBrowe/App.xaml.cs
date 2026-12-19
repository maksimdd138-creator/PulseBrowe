using System;
using System.IO;
using System.Windows;

namespace PulseBrowe;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            SaveError(e.Exception);
            MessageBox.Show(e.Exception.ToString(), "Pulse Browe — ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => SaveError(e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject?.ToString()));
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            SaveError(ex);
            MessageBox.Show(ex.ToString(), "Pulse Browe — ошибка запуска", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private static void SaveError(Exception ex)
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PulseBrowe");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "startup-error.txt"), $"{DateTime.Now:O}\n{ex}\n\n");
        }
        catch { }
    }
}

