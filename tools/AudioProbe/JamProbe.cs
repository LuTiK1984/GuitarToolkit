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
        var settings = UserSettings.Load(System.IO.Path.Combine(AppContext.BaseDirectory, "probe-profile", "jam", Guid.NewGuid().ToString("N")));
        settings.JamOptions = new() { Count = 0 };
        settings.PracticeDropD = false;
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

        FrameworkElement Popup()
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                Pump(50);
                var popup = PresentationSource.CurrentSources.OfType<PresentationSource>()
                    .Select(p => p.RootVisual).OfType<FrameworkElement>()
                    .FirstOrDefault(v => v is not Window && v.IsVisible && v.ActualWidth > 0);
                if (popup != null) return popup;
            }
            throw new InvalidOperationException("The WPF popup did not open.");
        }
        void CaptureMenu(string name)
        {
            var popup = Popup();
            var shot = new RenderTargetBitmap((int)popup.ActualWidth, (int)popup.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            shot.Render(popup);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(shot));
            using var file = System.IO.File.Create(System.IO.Path.Combine(AppContext.BaseDirectory, "probe-profile", name + ".png"));
            png.Save(file);
        }
        void MenuClick(string name)
        {
            Click(Popup(), name);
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
        Click(view, "В начало");
        Click(view, "Такты 1–4");
        MenuClick("Весь джем");
        Click(view, "Такт 8");
        Click(view, "G♯ → A   Разбор");
        MenuClick("Повторять переход");
        Click(view, "Играть");
        Render(247);
        if (!((TextBlock)view.FindName("BarName")).Text.StartsWith("Такт 1 ")) throw new InvalidOperationException("Expected 1");
        Render(245);
        if (!((TextBlock)view.FindName("BarName")).Text.StartsWith("Такт 8 ")) throw new InvalidOperationException("Expected 8");
        Click(view, "В начало");
        Click(view, "Такты 8 → 1");
        MenuClick("Весь джем");
        window.Width = 1066;
        window.Height = 780;
        Pump(120);
        Click(view, "Структура джема");
        CaptureMenu("jam-entry");
        MenuClick("Конструктор");
        MenuClick("Разделить");
        MenuClick("Нота E");
        MenuClick("7 и 6");
        MenuClick("Доминантовый");
        MenuClick("Послушать");
        if (Render(16) < .001) throw new InvalidOperationException("No chord preview");
        CaptureMenu("jam-builder");
        MenuClick("Готово");
        MenuClick("Применить");
        Click(view, "Пульс");
        Click(view, "Играть");
        Render(130);
        Capture("jam-midbar");
        if (!AutomationProperties.GetHelpText((DependencyObject)view.FindName("Stage")).StartsWith("E7 "))
            throw new InvalidOperationException("Missed chord change");
        Click(view, "Пауза");
        Pump(120);
        Click(view, "Структура джема");
        MenuClick("Конструктор");
        MenuClick("Доли 3–4");
        MenuClick("Основные");
        MenuClick("Уменьшённый");
        MenuClick("В Am");
        MenuClick("iv   ·   Dm");
        MenuClick("Бас  ·  D");
        MenuClick("Нота F");
        CaptureMenu("jam-diatonic");
        MenuClick("Отменить правки части");
        MenuClick("Отмена");
        Click(view, "Отменить");
        Console.WriteLine("Builder split, edit, apply, cancel and undo passed");
        tabs.SelectedItem = root.FindName("ScalesPage");
        Pump(120);
        var scales = (HarmonyView)tabs.SelectedContent;
        Click(scales, "Разбор");
        CaptureMenu("scale-guide");
        MenuClick("Перейти на Drop D");
        if (!settings.PracticeDropD) throw new InvalidOperationException("Drop D");
        Capture("scale-drop");
        Click(scales, "Разбор · Drop D");
        MenuClick("Миксолидийский    ·    B → B♭");
        static IEnumerable<FrameworkElement> Controls(DependencyObject current)
        {
            if (current is FrameworkElement element) yield return element;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(current); i++)
                foreach (var item in Controls(VisualTreeHelper.GetChild(current, i))) yield return item;
        }
        TextBox Entry() => Controls(Popup()).OfType<TextBox>().First(t => AutomationProperties.GetName(t) == "Аккорды части 1");
        void Open(int tab)
        {
            tabs.SelectedIndex = tab;
            Pump(150);
            Click(root, "Ввод аккордов");
        }
        window.Width = 1050;
        Open(5);
        Entry().Text = "Am BadChord";
        if (Controls(Popup()).OfType<Button>().First(b => AutomationProperties.GetName(b) == "Применить").IsEnabled)
            throw new InvalidOperationException("Accepted invalid input");
        Entry().Text = "| Am/C | Dm E7 | % | Am7 |";
        MenuClick("Справочник");
        CaptureMenu("progression-reference");
        MenuClick("Применить");
        Capture("progression");
        Open(7);
        string previous = Entry().Text;
        if (previous.Contains("Am/C")) throw new InvalidOperationException("Implicit transfer");
        MenuClick("Отмена");
        Open(5);
        MenuClick("Копию в…");
        MenuClick("Копировать в «Мелодии»");
        Pump(120);
        if (tabs.SelectedIndex != 7) throw new InvalidOperationException("Wrong destination");
        Open(7);
        if (!Entry().Text.Contains("Am/C")) throw new InvalidOperationException("Missing copy");
        MenuClick("Отмена");
        Click(root, "Отменить · Ctrl+Z");
        Open(7);
        if (Entry().Text != previous) throw new InvalidOperationException("Cannot undo copy");
        MenuClick("Отмена");
        Open(5);
        if (!Entry().Text.Contains("Am/C")) throw new InvalidOperationException("Undo leaked");
        MenuClick("Отмена");
        Open(6);
        MenuClick("Конструктор");
        MenuClick("Готово");
        MenuClick("Отмена");
        tabs.SelectedItem = root.FindName("ChordsPage");
        Pump(120);
        Click((HarmonyView)tabs.SelectedContent, "Прогрессия");
        CaptureMenu("chords-entry");
        MenuClick("Отмена");
        tabs.SelectedItem = root.FindName("CirclePage");
        Pump(120);
        Click((CircleOfFifthsView)tabs.SelectedContent, "Ввод аккордов");
        Entry().Text = "| Am/C | — | Dm E7 | Am |";
        MenuClick("Применить");
        Capture("circle-entry");
        tabs.SelectedItem = root.FindName("JamPage");
        Pump(120);
        Click(view, "Структура джема");
        Entry().Text = "| Am/C | Dm E7 |";
        MenuClick("Копию в…");
        MenuClick("Копировать в «Аккорды»");
        Pump(120);
        if (tabs.SelectedItem != root.FindName("ChordsPage")) throw new InvalidOperationException("Jam copy failed");
        Click((HarmonyView)tabs.SelectedContent, "Прогрессия");
        if (!Entry().Text.Contains("Am/C")) throw new InvalidOperationException("Missing Jam harmony");
        MenuClick("Отмена");
        Click((HarmonyView)tabs.SelectedContent, "Отменить правку прогрессии");
        Console.WriteLine("Shared editor, validation, independent drafts, explicit copy and undo passed");
        tabs.SelectedIndex = 0;
        Pump(80);
        plugin.Process();
        foreach (var x in output.GetAudioBuffer(0))
            if (x != 0) throw new InvalidOperationException("Sound after leaving Jam.");
        window.Close();
    }
}
