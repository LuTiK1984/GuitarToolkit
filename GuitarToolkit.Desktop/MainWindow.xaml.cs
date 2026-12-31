using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using GuitarToolkit.Core.Services;
using GuitarToolkit.UI;

namespace GuitarToolkit.Desktop;

public partial class MainWindow : Window
{
    private readonly AudioBridge _audio = new();
    private readonly System.Windows.Threading.DispatcherTimer _devices = new() { Interval = TimeSpan.FromSeconds(2) };
    private string[]? _inputs;
    private UserSettings Profile => ((App)Application.Current).Profile;
    private ToolkitHostView? _toolkitView;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += MainWindow_SourceInitialized;

        try
        {
            var settings = Profile;
            _toolkitView = new ToolkitHostView(_audio.Tuner, _audio.Metronome, _audio, settings: settings);
            _toolkitView.InputDeviceSelected += ToolkitView_InputDeviceSelected;
            _toolkitView.ReserveWindowButtons(146);
            _toolkitView.HeaderPressed += TitleBar_MouseLeftButtonDown;
            ContentArea.Content = _toolkitView;

            _devices.Tick += (_, _) => RefreshDevices();
            RefreshDevices();
            _devices.Start();
        }
        catch (Exception ex)
        {
            AppLogger.Error("Desktop startup failed.", ex);
            MessageBox.Show(ex.ToString(), "\u041E\u0448\u0438\u0431\u043A\u0430 \u0437\u0430\u043F\u0443\u0441\u043A\u0430");
        }
    }

    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        if (PresentationSource.FromVisual(this) is HwndSource source)
            source.AddHook(WindowProc);
    }

    private static IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int wmGetMinMaxInfo = 0x0024;
        if (msg == wmGetMinMaxInfo)
        {
            AdjustMaximizedWindow(hwnd, lParam);
            handled = true;
        }

        return IntPtr.Zero;
    }

    private static void AdjustMaximizedWindow(IntPtr hwnd, IntPtr lParam)
    {
        IntPtr monitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero) return;

        var monitorInfo = new NativeMethods.MonitorInfo();
        if (!NativeMethods.GetMonitorInfo(monitor, monitorInfo)) return;

        var minMaxInfo = Marshal.PtrToStructure<NativeMethods.MinMaxInfo>(lParam);
        var workArea = monitorInfo.WorkArea;
        var monitorArea = monitorInfo.Monitor;

        minMaxInfo.MaxPosition.X = Math.Abs(workArea.Left - monitorArea.Left);
        minMaxInfo.MaxPosition.Y = Math.Abs(workArea.Top - monitorArea.Top);
        minMaxInfo.MaxSize.X = Math.Abs(workArea.Right - workArea.Left);
        minMaxInfo.MaxSize.Y = Math.Abs(workArea.Bottom - workArea.Top);
        minMaxInfo.MinTrackSize.X = 1050;
        minMaxInfo.MinTrackSize.Y = 780;

        Marshal.StructureToPtr(minMaxInfo, lParam, true);
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        UpdateMaximizeButton();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            Maximize_Click(sender, e);
            return;
        }

        DragMove();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        UpdateMaximizeButton();
    }

    private void UpdateMaximizeButton()
    {
        if (MaximizeIcon != null)
            MaximizeIcon.Data = System.Windows.Media.Geometry.Parse(WindowState == WindowState.Maximized
                ? "M3 5H11V13H3Z M5 5V3H13V11H11"
                : "M3 3H13V13H3Z");
    }

    private void ToolkitView_InputDeviceSelected(object? sender, int deviceIndex)
    {
        if (_inputs == null || (uint)deviceIndex >= _inputs.Length) return;
        Profile.LastInputDevice = deviceIndex;
        Profile.LastInputName = _inputs[deviceIndex];
        RefreshDevices();
    }

    private void RefreshDevices()
    {
        _audio.RefreshOutput();
        NoOutput.Visibility = _audio.OutputAvailable ? Visibility.Collapsed : Visibility.Visible;
        string[] inputs;
        try { inputs = AudioBridge.GetInputDevices(); }
        catch (NAudio.MmException) { return; } // Device list changed during enumeration.
        int index = Profile.ResolveInput(inputs);
        if (_inputs == null || !_inputs.SequenceEqual(inputs))
        {
            _inputs = inputs;
            _toolkitView!.SetInputDevices(inputs, index);
        }
        if (index >= 0)
        {
            Profile.LastInputName = inputs[index];
            Profile.LastInputDevice = index;
        }
        bool active = _audio.EnsureInput(index);
        _toolkitView!.SetInputStatus(active ? "Вход" : index < 0 ? "Нет входа" : "Ошибка входа", active);
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_toolkitView?.SaveSettings() == false &&
            MessageBox.Show(this, "Не удалось записать все изменения. Закрыть программу без повторной попытки?",
                "Guitar-Toolkit", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            e.Cancel = true;
            return;
        }
        _devices.Stop();
        _audio.Dispose();
    }

    private static class NativeMethods
    {
        public const int MonitorDefaultToNearest = 2;

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, MonitorInfo lpmi);

        [StructLayout(LayoutKind.Sequential)]
        public struct Point
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MinMaxInfo
        {
            public Point Reserved;
            public Point MaxSize;
            public Point MaxPosition;
            public Point MinTrackSize;
            public Point MaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public sealed class MonitorInfo
        {
            public int Size = Marshal.SizeOf<MonitorInfo>();
            public Rect Monitor;
            public Rect WorkArea;
            public int Flags;
        }
    }
}
