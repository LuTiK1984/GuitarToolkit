using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GuitarToolkit.Core.Services;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public partial class ToolkitHostView : UserControl
{
    private readonly UserSettings _settings;
    private readonly TabPlayerView? _tabPlayerTab;
    internal ComposerSession ChordSession { get; }
    internal ComposerSession ForPage(SketchPage page) => page switch
    {
        SketchPage.Progressions => ProgressionTab.Session,
        SketchPage.Melody => MelodyIdeasTab.Session,
        SketchPage.Ideas => InspirationTab.Session,
        _ => ChordSession
    };

    internal void Transfer(ComposerScore score, SketchPage page)
    {
        ForPage(page).Replace(score);
        if (page == SketchPage.Chords) ToolkitTabs.SelectedItem = ChordsPage;
        else ShowComposer((int)page);
    }

    public ToolkitHostView(TunerEngine tuner, MetronomeEngine metronome, IAudioPlayback audioHost,
        bool enableTabs = true, UserSettings? settings = null)
    {
        InitializeComponent();

        _settings = settings ?? UserSettings.Load();
        if (_settings.LoadFailed)
            StorageWarning.Visibility = Visibility.Visible;

        TunerTab.Initialize(tuner, audioHost, _settings, TunerTools);
        MetronomeTab.Initialize(metronome, _settings, this);
        IntervalTab.Initialize(this, audioHost, _settings);
        Core.Models.ProgressionBuilder.LoadPresetsFromDisk();
        HarmonyInput.Initialize(this, audioHost, _settings);
        ChordSession = new ComposerSession(_settings, SketchPage.Chords);
        ChordTab.Initialize(this, audioHost, _settings, scales: false);
        foreach (var view in new ComposerView[] { ProgressionTab, InspirationTab, MelodyIdeasTab })
        {
            view.Session = new ComposerSession(_settings, (SketchPage)view.Page);
            view.Initialize(this, audioHost, _settings);
            view.IsVisibleChanged += HarmonyVisibility;
        }
        CircleTab.Initialize(this, audioHost, _settings);
        FretboardTab.Initialize(this, audioHost, _settings, scales: true);
        ChordTab.IsVisibleChanged += HarmonyVisibility;
        FretboardTab.IsVisibleChanged += HarmonyVisibility;
        CircleTab.IsVisibleChanged += HarmonyVisibility;
        IntervalTab.IsVisibleChanged += HarmonyVisibility;
        Library.Click += (_, _) =>
        {
            if (ActiveTheory != null) ActiveTheory.OpenLibrary(Library);
            else ActiveHarmony?.OpenLibrary(Library);
        };
        HarmonyOptions.Click += (_, _) =>
        {
            if (ActiveTheory != null) ActiveTheory.OpenOptions(HarmonyOptions);
            else ActiveHarmony?.OpenOptions(HarmonyOptions);
        };
        HarmonyFocus.Click += (_, _) =>
        {
            ActiveTheory?.SetFocus(HarmonyFocus.IsChecked == true);
            ActiveHarmony?.SetFocus(HarmonyFocus.IsChecked == true);
        };
        SettingsTab.Initialize(_settings);
        JamTab.Initialize(this, audioHost, _settings);
        JamTab.IsVisibleChanged += HarmonyVisibility;
        AboutTab.Audio = audioHost;
        SettingsTab.ThemeChanged += SettingsTab_ThemeChanged;

        if (enableTabs)
        {
            _tabPlayerTab = new TabPlayerView();
            TabPlayerTabItem.Content = _tabPlayerTab;
            _tabPlayerTab.Initialize(this, audioHost, _settings);
            _tabPlayerTab.IsVisibleChanged += HarmonyVisibility;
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
        Unloaded += (s, e) =>
        {
            if (!SaveSettings()) AppLogger.Warning("Could not save the editor profile on unload.");
        };
        PreviewKeyDown += OnKeyDown;
    }

    public event MouseButtonEventHandler? HeaderPressed;

    private HarmonyView? ActiveHarmony => ToolkitTabs.SelectedContent as HarmonyView;

    private TheoryView? ActiveTheory => ToolkitTabs.SelectedContent as TheoryView;

    private TabItem Partner(object sender) => sender == CircleTab ? IntervalsPage : sender == IntervalTab ? CirclePage :
        sender == ChordTab ? ScalesPage : ChordsPage;

    internal void TuneFor(int[] midi)
    {
        TunerTab.TuneFor(midi);
        ToolkitTabs.SelectedIndex = 0;
    }

    internal void ImportProgression(GuitarToolkit.Core.Models.ComposerScore score)
    {
        Transfer(score, SketchPage.Progressions);
    }

    internal Core.Models.ComposerScore CurrentSketch => ProgressionTab.Session.Score;

    internal void SendToJam(ComposerScore score)
    {
        ToolkitTabs.SelectedItem = JamPage;
        JamTab.FromSketch(score);
    }

    internal void OpenJam(string file, int skip = 0, (int A, int B)? range = null, int speed = 100)
    {
        ToolkitTabs.SelectedItem = JamPage;
        // A small score can finish parsing before the tab is mounted.
        Dispatcher.InvokeAsync(() =>
        {
            if (ToolkitTabs.SelectedItem == JamPage && JamTab.IsVisible)
                JamTab.LoadFile(file, Core.Jam.JamSource.Tab, skip, range: range, speed: speed);
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    internal void ShowComposer(int page) => ToolkitTabs.SelectedIndex = 5 + page;

    private void HarmonyVisibility(object sender, DependencyPropertyChangedEventArgs e)
    {
        HarmonyTools.Visibility = ChordTab.IsVisible || FretboardTab.IsVisible || CircleTab.IsVisible || IntervalTab.IsVisible || ActiveTheory is ComposerView or TabPlayerView or JamView ? Visibility.Visible : Visibility.Collapsed;
        if (!(bool)e.NewValue) return;
        bool tabs = sender is TabPlayerView or JamView;
        bool composer = sender is ComposerView || tabs;
        Library.Visibility = tabs ? Visibility.Collapsed : Visibility.Visible;
        ComposerTools.Visibility = composer ? Visibility.Visible : Visibility.Collapsed;
        OtherButton.Visibility = composer ? Visibility.Collapsed : Visibility.Visible;
        HarmonyFocus.IsChecked = false;
        if (sender is JamView jam) { jam.Header(ComposerTools); return; }
        if (sender is TabPlayerView sheet) { sheet.Header(ComposerTools); return; }
        if (sender is ComposerView studio) { studio.Header(ComposerTools); return; }
        var other = Partner(sender);
        OtherLabel.Text = (string)other.Header;
        OtherIcon.Data = System.Windows.Media.Geometry.Parse((string)other.Tag);
        HarmonyFocus.IsChecked = false;
    }

    private void OtherHarmony(object sender, RoutedEventArgs e) =>
        ToolkitTabs.SelectedItem = Partner(ToolkitTabs.SelectedContent);

    internal void OpenCircle(int slot)
    {
        ToolkitTabs.SelectedItem = CirclePage;
        CircleTab.SelectKey(slot);
    }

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
        if (HarmonyInput.Editing || Keyboard.FocusedElement is TextBox || ToolSelector.IsDropDownOpen) return;
        if (TunerTab.IsVisible && TunerTab.HandleShortcut(e)) return;
        if (MetronomeTab.IsVisible && MetronomeTab.HandleShortcut(e)) return;
        if (ActiveTheory is ComposerView composer && composer.HandleEditorKey(e)) return;
        if (ActiveTheory?.HandleShortcut(e) == true || ActiveHarmony?.HandleShortcut(e) == true) return;
        if (e.Key == Key.Space && Keyboard.FocusedElement is not (System.Windows.Controls.Primitives.ButtonBase or ComboBox))
        {
            if (ActiveTheory is TabPlayerView or JamView) return;
            if (!e.IsRepeat) MetronomeTab.ToggleStartStop();
            e.Handled = true;
        }
    }

    /// <summary>
    /// Вызывается при закрытии — сохраняет настройки.
    /// </summary>
    public bool SaveSettings()
    {
        TunerTab.SaveTo(_settings);
        MetronomeTab.SaveTo(_settings);
        bool draftSaved = true;
        foreach (var page in Enum.GetValues<SketchPage>()) draftSaved &= ForPage(page).Save(_settings);
        bool tabsSaved = _tabPlayerTab?.SaveTo(_settings) ?? true;
        return _settings.Save() && draftSaved && tabsSaved;
    }
}
