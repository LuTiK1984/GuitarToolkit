using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AlphaTab.Synth;
using GuitarToolkit.Core.Services;
using GuitarToolkit.Plugin;
using GuitarToolkit.UI;

// Run explicitly on a Windows desktop with audio available. No user score or profile.
internal static class TabResizeProbe
{
    public static int Run()
    {
        int result = 1;
        var thread = new Thread(() =>
        {
            try { result = Check(); }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally { Application.Current?.Shutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result;
    }

    private static int Check()
    {
        _ = new Application();
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var plugin = new GuitarToolkitPlugin { Host = new ProbeHost() };
        plugin.Initialize();
        var settings = UserSettings.Load(System.IO.Path.Combine(AppContext.BaseDirectory, "probe-profile", "tabs"));
        settings.TabVolumePercent = settings.TabCountIn = 0;
        settings.LastTabFilePath = "";
        settings.TabSpeedPercent = 100;
        var host = new ToolkitHostView(plugin.Tuner, plugin.Metronome, plugin, settings: settings);
        var window = new Window
        {
            Content = host, Width = 1050, Height = 720, ShowInTaskbar = false, ShowActivated = false,
            WindowStyle = WindowStyle.None, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -16000, Top = -16000
        };
        window.Show();
        var tabs = (TabControl)host.FindName("ToolkitTabs");
        tabs.SelectedItem = host.FindName("TabPlayerTabItem");
        Pump(200);
        var view = (TabPlayerView)tabs.SelectedContent;
        var sheet = (AlphaTab.Wpf.AlphaTab)view.FindName("AlphaTab");
        Click(view, "Попробовать на примере");
        for (int i = 0; i < 200 && sheet.Api?.IsReadyForPlayback != true; i++) Pump(50);
        Pump(600);
        var api = sheet.Api;
        Click(view, "Пуск / пауза");
        Pump(600);
        if (api?.PlayerState != PlayerState.Playing) throw new InvalidOperationException("Playback did not start.");
        int seeks = 0, rewinds = 0, renders = 0, stops = 0;
        double previous = api.TickPosition;
        api.PlayerPositionChanged.On(e =>
        {
            if (e.IsSeek) seeks++;
            if (e.CurrentTick + 1 < previous) rewinds++;
            previous = e.CurrentTick;
        });
        api.RenderStarted.On(_ => renders++);
        api.PlayerStateChanged.On(e => { if (e.State != PlayerState.Playing) stops++; });
        double start = api.TimePosition;
        var elapsed = Stopwatch.StartNew();
        for (int i = 0; i < 8; i++)
        {
            window.Width = 1100 + i % 4 * 80;
            window.Height = 720 + i * 5;
            Pump(340);
        }
        Pump(400);
        double music = api.TimePosition - start;
        elapsed.Stop();
        Console.WriteLine($"wall_ms={elapsed.ElapsedMilliseconds} music_ms={music:F0} seeks={seeks} rewinds={rewinds} renders={renders} stops={stops}");
        bool ok = seeks + rewinds + renders + stops == 0 && Math.Abs(elapsed.ElapsedMilliseconds - music) < 150;
        Click(view, "Стоп");
        Click(view, "Медленнее");
        Click(view, "Границы и закладка");
        Pump(100);
        DependencyObject Popup() => PresentationSource.CurrentSources.OfType<PresentationSource>()
            .Select(p => p.RootVisual).First(p => p != null && p is not Window)!;
        Click(Popup(), "Зациклить");
        Pump(100);
        Click(view, "Микшер");
        Pump(100);
        Click(Popup(), "В джем без моей партии");
        Pump(1300);
        var jam = (JamView)tabs.SelectedContent;
        Click(jam, "Такты 1–1");
        Pump(80);
        Click(Popup(), "Закрыть");
        Click(jam, "Темп");
        Pump(80);
        static bool HasTempo(DependencyObject node)
        {
            if (node is TextBox { Text: "91" }) return true;
            return Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(node))
                .Any(i => HasTempo(VisualTreeHelper.GetChild(node, i)));
        }
        if (!HasTempo(Popup())) throw new InvalidOperationException("Expected 96 BPM at 95% = 91 BPM");
        Console.WriteLine("Tab selection and speed transferred to Jam");
        window.Close();
        return ok ? 0 : 1;
    }

    internal static void Pump(int milliseconds)
    {
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < milliseconds)
        {
            Thread.Sleep(10);
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }

    internal static void Click(DependencyObject root, string name)
    {
        static IEnumerable<Button> Buttons(DependencyObject element)
        {
            if (element is Button button) yield return button;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
                foreach (var child in Buttons(VisualTreeHelper.GetChild(element, i))) yield return child;
        }
        var target = Buttons(root).FirstOrDefault(b => AutomationProperties.GetName(b) == name)
            ?? throw new InvalidOperationException($"Missing {name}. Available: " +
                string.Join(", ", Buttons(root).Select(AutomationProperties.GetName)));
        target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
