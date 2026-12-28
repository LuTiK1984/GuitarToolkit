using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

public partial class TunerToolbar : UserControl
{
    private bool _updatingDevices;
    private TunerEngine? _tuner;

    public TunerToolbar()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => { if (!IsVisible) Options.IsOpen = false; };
    }

    public event EventHandler<int>? InputDeviceSelected;
    public int SelectedInputDeviceIndex => InputDeviceBox.SelectedIndex;

    internal void Initialize(TunerEngine tuner, UserSettings settings)
    {
        _tuner = tuner;
        Precise.IsChecked = settings.TunerPrecise;
        Motion.IsChecked = settings.TunerMotion;
        GainSlider.Value = settings.TunerGainDb;
        ApplyGain();
        SetInputDevices(["Вход управляется хостом"], 0);
        InputDeviceBox.IsEnabled = false;
        SetInputStatus("DAW", true);
    }

    internal void SaveTo(UserSettings settings)
    {
        if (InputDeviceBox.IsEnabled && SelectedInputDeviceIndex >= 0)
            settings.LastInputDevice = SelectedInputDeviceIndex;
        settings.TunerGainDb = (float)GainSlider.Value;
        settings.TunerPrecise = Precise.IsChecked == true;
        settings.TunerMotion = Motion.IsChecked == true;
    }

    internal void SetLevel(double level)
    {
        LevelClip.Rect = new Rect(0, 0, Math.Clamp(level * 30, 0, 30), 22);
    }

    private void OpenInput(object sender, RoutedEventArgs e)
    {
        Options.PlacementTarget = InputButton;
        OptionsPanel.Visibility = Visibility.Collapsed;
        InputPanel.Visibility = Visibility.Visible;
        Options.IsOpen = true;
        if (InputDeviceBox.IsEnabled) InputDeviceBox.Focus();
        else GainSlider.Focus();
    }

    private void OpenOptions(object sender, RoutedEventArgs e)
    {
        Options.PlacementTarget = OptionsButton;
        InputPanel.Visibility = Visibility.Collapsed;
        OptionsPanel.Visibility = Visibility.Visible;
        Options.IsOpen = true;
        Precise.Focus();
    }

    private void Options_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || InputDeviceBox.IsDropDownOpen) return;
        Options.IsOpen = false;
        Options.PlacementTarget.Focus();
        e.Handled = true;
    }

    public void SetInputDevices(IReadOnlyList<string> devices, int selectedIndex)
    {
        _updatingDevices = true;
        InputDeviceBox.ItemsSource = devices;
        InputDeviceBox.IsEnabled = devices.Count > 0;
        InputDeviceBox.SelectedIndex = devices.Count == 0 ? -1 : Math.Clamp(selectedIndex, 0, devices.Count - 1);
        _updatingDevices = false;
    }

    public void SetInputStatus(string text, bool isActive)
    {
        InputStatusLabel.Text = text;
        InputStatusLabel.SetResourceReference(TextBlock.ForegroundProperty, isActive ? "ToneTextBrush" : "DangerBrush");
    }

    private void InputDeviceBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingDevices || SelectedInputDeviceIndex < 0) return;
        InputDeviceSelected?.Invoke(this, SelectedInputDeviceIndex);
    }

    private void GainSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => ApplyGain();

    private void ApplyGain()
    {
        if (_tuner == null) return;
        _tuner.Gain = MathF.Pow(10, (float)GainSlider.Value / 20);
        GainLabel.Text = $"+{GainSlider.Value:F0} дБ";
    }
}
