using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

public partial class ToolkitHostView : UserControl
{
    private readonly UserSettings _settings;
    private readonly TabPlayerView? _tabPlayerTab;

    public ToolkitHostView(TunerEngine tuner, MetronomeEngine metronome, IAudioPlayback audioHost, bool enableTabs = true)
    {
        InitializeComponent();

        _settings = UserSettings.Load();

        TunerTab.Initialize(tuner, audioHost, _settings, TunerTools);
        MetronomeTab.Initialize(metronome, _settings, this);
        ChordTab.Initialize(this, audioHost, _settings, scales: false);
        IntervalTab.Initialize(audioHost);
        ProgressionTab.Initialize(audioHost, _settings);
        InspirationTab.Initialize(audioHost);
        MelodyIdeasTab.Initialize(audioHost);
        CircleTab.Initialize(audioHost);
        FretboardTab.Initialize(this, audioHost, _settings, scales: true);
        ChordTab.IsVisibleChanged += HarmonyVisibility;
        FretboardTab.IsVisibleChanged += HarmonyVisibility;
        Library.Click += (_, _) => ActiveHarmony?.OpenLibrary(Library);
        HarmonyOptions.Click += (_, _) => ActiveHarmony?.OpenOptions(HarmonyOptions);
        HarmonyFocus.Click += (_, _) => ActiveHarmony?.SetFocus(HarmonyFocus.IsChecked == true);
        SettingsTab.Initialize(_settings);
        SettingsTab.ThemeChanged += SettingsTab_ThemeChanged;

        if (enableTabs)
        {
            _tabPlayerTab = new TabPlayerView(_settings);
            TabPlayerTabItem.Content = _tabPlayerTab;
        }
        else
        {
            ToolkitTabs.Items.Remove(TabPlayerTabItem);
        }

        ToolSelector.ItemsSource = ToolkitTabs.Items.Cast<TabItem>().Select(tab => new { tab.Header, tab.Tag }).ToArray();
        ToolkitTabs.SelectedIndex = 0;
        ThemeManager.Apply(this, ThemeManager.Parse(_settings.ThemeName));

        // Горячие клавиши
        Focusable = true;
        Loaded += (s, e) => Focus();
        Unloaded += (s, e) => SaveSettings();
        PreviewKeyDown += OnKeyDown;
    }

    public event MouseButtonEventHandler? HeaderPressed;

    private HarmonyView? ActiveHarmony => ToolkitTabs.SelectedContent as HarmonyView;

    private void HarmonyVisibility(object sender, DependencyPropertyChangedEventArgs e)
    {
        HarmonyTools.Visibility = ChordTab.IsVisible || FretboardTab.IsVisible ? Visibility.Visible : Visibility.Collapsed;
        if (!(bool)e.NewValue) return;
        var other = sender == ChordTab ? ScalesPage : ChordsPage;
        OtherLabel.Text = (string)other.Header;
        OtherIcon.Data = System.Windows.Media.Geometry.Parse((string)other.Tag);
        HarmonyFocus.IsChecked = false;
    }

    private void OtherHarmony(object sender, RoutedEventArgs e) =>
        ToolkitTabs.SelectedItem = ChordTab.IsVisible ? ScalesPage : ChordsPage;

    internal void OpenHarmony(bool scales, int root, int type, bool triad = false)
    {
        var target = scales ? FretboardTab : ChordTab;
        target.SelectMusic(root, type, triad);
        ToolkitTabs.SelectedItem = scales ? ScalesPage : ChordsPage;
    }

    internal void SetHarmonyTheme(ToolkitTheme theme)
    {
        _settings.ThemeName = ThemeManager.ToSettingsValue(theme);
        SettingsTab.Initialize(_settings);
        ApplyTheme(theme);
    }

    public void ReserveWindowButtons(double width) => WindowButtons.Width = width;

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource == sender) HeaderPressed?.Invoke(this, e);
    }

    private void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        if (WindowButtons.Width > 0) ApplyTheme(ThemeManager.Parse(_settings.ThemeName));
    }

    private void SettingsTab_ThemeChanged(object? sender, ToolkitTheme theme)
    {
        ApplyTheme(theme);
    }

    private void ApplyTheme(ToolkitTheme theme)
    {
        if (WindowButtons.Width > 0 && Window.GetWindow(this) is Window window)
            ThemeManager.Apply(window, theme);
        else
            ThemeManager.Apply(this, theme);
    }

    public event EventHandler<int> InputDeviceSelected
    {
        add => TunerTools.InputDeviceSelected += value;
        remove => TunerTools.InputDeviceSelected -= value;
    }

    public int SelectedInputDeviceIndex => TunerTools.SelectedInputDeviceIndex;

    public void SetInputDevices(IReadOnlyList<string> devices, int selectedIndex)
    {
        TunerTools.SetInputDevices(devices, selectedIndex);
    }

    public void SetInputStatus(string text, bool isActive)
    {
        TunerTools.SetInputStatus(text, isActive);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox || ToolSelector.IsDropDownOpen) return;
        if (TunerTab.IsVisible && TunerTab.HandleShortcut(e)) return;
        if (MetronomeTab.IsVisible && MetronomeTab.HandleShortcut(e)) return;
        if (ActiveHarmony?.HandleShortcut(e) == true) return;
        if (e.Key == Key.Space && Keyboard.FocusedElement is not (System.Windows.Controls.Primitives.ButtonBase or ComboBox))
        {
            if (ToolkitTabs.SelectedContent is TabPlayerView && _tabPlayerTab?.HandleShortcut(e) == true)
                return;

            if (!e.IsRepeat) MetronomeTab.ToggleStartStop();
            e.Handled = true;
        }
    }

    /// <summary>
    /// Вызывается при закрытии — сохраняет настройки.
    /// </summary>
    public void SaveSettings()
    {
        TunerTab.SaveTo(_settings);
        MetronomeTab.SaveTo(_settings);
        ProgressionTab.SaveTo(_settings);
        _tabPlayerTab?.SaveTo(_settings);
        _settings.Save();
    }
}
