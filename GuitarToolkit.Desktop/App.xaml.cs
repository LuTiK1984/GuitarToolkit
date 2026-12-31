using System.Windows;
using GuitarToolkit.Core.Services;
using GuitarToolkit.UI;

namespace GuitarToolkit.Desktop;

public partial class App : Application
{
    internal UserSettings Profile { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        Profile = UserSettings.Load();
        ThemeManager.Apply(ThemeManager.Parse(Profile.ThemeName));
        base.OnStartup(e);
    }
}
