using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

public partial class SettingsView : UserControl
{
    private UserSettings? _settings;
    private bool _isUpdating;

    public SettingsView()
    {
        InitializeComponent();
    }

    public event EventHandler<ToolkitTheme>? ThemeChanged;

    public void Initialize(UserSettings settings)
    {
        _settings = settings;
        _isUpdating = true;
        try
        {
            LanguageBox.SelectedIndex = settings.Language == "en-US" ? 1 : 0;
            var theme = ThemeManager.Parse(settings.ThemeName);
            DarkThemeButton.IsChecked = !theme.IsLight;
            LightThemeButton.IsChecked = theme.IsLight;
            PopulatePalette(theme);
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private void PopulatePalette(ToolkitTheme theme)
    {
        PaletteList.ItemsSource = ThemeManager.Palettes.Select(p => new
        {
            p.Name,
            Swatch = new SolidColorBrush(p.Accent(theme.IsLight))
        }).ToArray();
        PaletteList.SelectedIndex = ThemeManager.Palettes.ToList().FindIndex(p => p.Id == theme.Id);
    }

    private void Scheme_Click(object sender, RoutedEventArgs e)
    {
        if (_settings == null) return;
        var theme = ThemeManager.Parse(_settings.ThemeName) with { IsLight = LightThemeButton.IsChecked == true };
        _isUpdating = true;
        try { PopulatePalette(theme); }
        finally { _isUpdating = false; }
        SetTheme(theme);
    }

    private void Palette_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdating || PaletteList.SelectedIndex < 0) return;
        SetTheme(new(ThemeManager.Palettes[PaletteList.SelectedIndex].Id, LightThemeButton.IsChecked == true));
    }

    private void SetTheme(ToolkitTheme theme)
    {
        if (_settings == null) return;
        _settings.ThemeName = ThemeManager.ToSettingsValue(theme);
        _settings.Save();
        ThemeChanged?.Invoke(this, theme);
    }

    private void LanguageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdating || _settings == null) return;
        _settings.Language = LanguageBox.SelectedIndex == 1 ? "en-US" : "ru-RU";
    }
}
