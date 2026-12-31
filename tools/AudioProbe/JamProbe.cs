using System.Windows;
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
        tabs.SelectedIndex = 0;
        Pump(80);
        plugin.Process();
        foreach (var x in output.GetAudioBuffer(0))
            if (x != 0) throw new InvalidOperationException("Sound after leaving Jam.");
        window.Close();
    }
}
