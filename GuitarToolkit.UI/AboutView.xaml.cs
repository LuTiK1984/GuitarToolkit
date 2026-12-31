using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

public partial class AboutView : UserControl
{
    private const string GitHubUrl = "https://github.com/SaLiePi/Guitar-Toolkit";
    private const string LicenseUrl = "https://github.com/SaLiePi/Guitar-Toolkit/blob/master/LICENSE";

    internal IAudioPlayback? Audio { get; set; }

    private void Diagnostics_Click(object sender, RoutedEventArgs e)
    {
        Diagnostics.Visibility = Diagnostics.IsVisible ? Visibility.Collapsed : Visibility.Visible;
        if (Diagnostics.IsVisible) RefreshSnapshot();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshSnapshot();

    private void RefreshSnapshot()
    {
        if (Audio is not { } audio) return;
        var source = audio.IsPlugin ? "VST3 · частота хоста" : "Desktop · частота движка";
        var status = audio.IsPlugin ? $"Ошибок обработки с запуска плагина · {audio.ProcessingErrors}"
            : audio.OutputAvailable ? "Аудиовыход подключён" : "Аудиовыход недоступен";
        Snapshot.Text = $"{source} {audio.SampleRate} Гц  ·  .NET {Environment.Version}\n{status}\n" +
            $"Последнее предупреждение или ошибка · {AppLogger.LastIssue ?? "нет"}";
    }

    public AboutView()
    {
        InitializeComponent();

        string version = typeof(AboutView).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion ?? "dev";

        VersionText.Text = $"Версия {version.Split('+')[0]}";
        IsVisibleChanged += (_, _) => { if (IsVisible && Diagnostics.IsVisible) RefreshSnapshot(); };
        LogsButton.ToolTip = AppLogger.LogDirectory;
    }

    private void GitHub_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Open(GitHubUrl);
        }
        catch (Exception ex)
        {
            AppLogger.Warning("Failed to open GitHub page.", ex);
            MessageBox.Show(
                GitHubUrl,
                "Guitar-Toolkit GitHub",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void Logs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppLogger.LogDirectory);
            Open(AppLogger.LogDirectory);
        }
        catch (Exception ex)
        {
            AppLogger.Warning("Failed to open log directory.", ex);
            MessageBox.Show(
                AppLogger.LogDirectory,
                "Guitar-Toolkit logs",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void License_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string licensePath = Path.Combine(AppContext.BaseDirectory, "LICENSE");
            Open(File.Exists(licensePath) ? licensePath : LicenseUrl);
        }
        catch (Exception ex)
        {
            AppLogger.Warning("Failed to open license.", ex);
            MessageBox.Show(
                "Guitar-Toolkit is released under the MIT License. The LICENSE file is included with every release package.",
                "Guitar-Toolkit license",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private static void Open(string target)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = target,
            UseShellExecute = true
        });
    }
}
