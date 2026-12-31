using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AudioPlugSharp;
using GuitarToolkit.Core.Services;
using GuitarToolkit.Plugin;
using GuitarToolkit.UI;
using static TabResizeProbe;

internal static class JamProbe
{
    internal static int Run()
    {
        int result = 1;
        var thread = new Thread(() =>
        {
            try { Check(); result = 0; }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally { Application.Current?.Shutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result;
    }

    private static void Check()
    {
        _ = new Application();
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var host = new ProbeHost { SampleRate = 48000, CurrentAudioBufferSize = 512 };
        var plugin = new GuitarToolkitPlugin { Host = host };
        plugin.Initialize();
        foreach (var port in plugin.InputPorts.Concat(plugin.OutputPorts))
        {
            port.ForceBackingBuffer = true;
            port.SetMaxSize(512, EAudioBitsPerSample.Bits64);
            port.SetCurrentBufferSize(512);
        }
        var settings = UserSettings.Load(System.IO.Path.Combine(AppContext.BaseDirectory, "probe-profile", "jam"));
        settings.JamOptions = new() { Count = 0 };
        var root = new ToolkitHostView(plugin.Tuner, plugin.Metronome, plugin, settings: settings);
        var window = new Window
        {
            Content = root, Width = 1050, Height = 720, ShowInTaskbar = false, ShowActivated = false,
            WindowStyle = WindowStyle.None, Left = -16000, Top = -16000
        };
        window.Show();
        var tabs = (TabControl)root.FindName("ToolkitTabs");
        tabs.SelectedItem = root.FindName("JamPage");
        Pump(180);
        var view = (JamView)tabs.SelectedContent;
        void Capture(string name)
        {
            Pump(90);
            var shot = new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
            shot.Render(root);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(shot));
            using var file = System.IO.File.Create(System.IO.Path.Combine(AppContext.BaseDirectory,"probe-profile",name+".png"));
            png.Save(file);
        }
        Capture("jam");
        Click(view,"Такт 8");
        window.Width = 1366;
        window.Height = 800;
        Capture("cadence");
        foreach (var mode in new[] {"Лента","Круг","Секции","Пульс"})
        {
            Click(view,mode);
            Capture(mode);
        }
        Click(view,"В начало");
        Click(view,"Играть");
        double energy = 0;
        var input = (DoubleAudioIOPort)plugin.InputPorts[0];
        var output = (DoubleAudioIOPort)plugin.OutputPorts[0];
        for (int j=0; j<300; j++)
        {
            input.GetAudioBuffer(0).Clear();
            plugin.Process();
            foreach (var x in output.GetAudioBuffer(0)) energy += x*x;
            if (j==170) { window.Width = 1150; Pump(60); }
        }
        Pump(120);
        var bar = ((TextBlock)view.FindName("BarName")).Text;
        Console.WriteLine($"jam energy={energy:F2}, {bar}");
        if (!(energy>1) || !bar.StartsWith("Такт 2 ") || plugin.ProcessingErrors!=0)
            throw new InvalidOperationException("Jam transport failed.");

        void MenuClick(string name)
        {
            Pump(75);
            var popup = PresentationSource.CurrentSources.OfType<PresentationSource>()
                .Select(p => p.RootVisual).First(p => p != null && p is not Window);
            Click(popup, name);
        }

        double Render(int blocks)
        {
            double peak = 0;
            for (int i = 0; i < blocks; i++)
            {
                input.GetAudioBuffer(0).Clear();
                plugin.Process();
                foreach (double x in output.GetAudioBuffer(0)) peak = Math.Max(peak, Math.Abs(x));
            }
            Pump(80);
            return peak;
        }

        Click(view, "В начало");
        Click(view, "Такт 8");
        Click(view, "G♯ → A   Разбор");
        MenuClick("G♯ → A");
        var neck = (DependencyObject)view.FindName("Neck");
        string Trace() => AutomationProperties.GetHelpText(neck);
        Click(view, "Играть");
        // 4/4 at 92 BPM, 48 kHz, 512 samples per block.
        for (int pass = 0; pass < 3; pass++)
        {
            if (Trace() != "G♯ → A") throw new InvalidOperationException("Move lost on E7");
            Render(246);
            if (!Trace().StartsWith("Цель")) throw new InvalidOperationException("Missing Am7 destination");
            Render(68);
            if (Trace() != "") throw new InvalidOperationException("Target still visible past beat one");
            Render(1643);
        }
        Console.WriteLine("E7 -> Am7: three loops, arrival on beat one");
        Click(view, "В начало");
        Click(view, "Секции");
        Click(view, "Куплет");
        Click(view, "Тренер");
        MenuClick("Четыре такта с группой, четыре соло");
        MenuClick("Готово");
        Click(view, "Играть");
        if (Render(985) < .01 || Render(4) != 0) throw new InvalidOperationException("Missing solo");
        Click(view, "Пауза");
        Click(view, "Играть");
        if (Render(960) != 0 || Render(20) < .01) throw new InvalidOperationException("Solo changed on pause");
        Click(view, "В начало");
        Click(view, "Играть");
        if (Render(8) < .01 || plugin.ProcessingErrors != 0) throw new InvalidOperationException("Restart failed");
        Console.WriteLine("Four bars solo: silent across pause, band returns on time");
        tabs.SelectedIndex = 0;
        Pump(80);
        plugin.Process();
        foreach (var x in output.GetAudioBuffer(0))
            if (x != 0) throw new InvalidOperationException("Sound after leaving Jam.");
        window.Close();
    }
}
