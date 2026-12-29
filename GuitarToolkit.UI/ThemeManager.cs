using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace GuitarToolkit.UI;

public interface IThemeAware
{
    void ApplyTheme();
}

public readonly record struct ToolkitTheme(string Id, bool IsLight);

public sealed record Palette(string Id, string Name, uint Night, uint NightCentre,
    uint NightAccent, uint Day, uint DayCentre, uint DayAccent, uint DayInk)
{
    public Color Accent(bool light) => Rgb(light ? DayAccent : NightAccent);
    internal static Color Rgb(uint hex) => Color.FromRgb((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);

    private static Color Mix(Color a, Color b, double amount)
    {
        byte Blend(byte x, byte y) => (byte)Math.Round(x + (y - x) * amount);
        return Color.FromRgb(Blend(a.R, b.R), Blend(a.G, b.G), Blend(a.B, b.B));
    }

    internal Dictionary<string, Color> CreateColors(bool light)
    {
        Color bg = Rgb(light ? Day : Night);
        Color centre = Rgb(light ? DayCentre : NightCentre);
        Color accent = Accent(light);
        Color ink = Rgb(light ? DayInk : 0xfafafau);
        Color dim = Mix(bg, ink, light ? .81 : .70);
        Color panel = light ? Mix(bg, Colors.White, .09) : Mix(bg, accent, .07);
        Color edge = Mix(bg, ink, light ? .21 : .13);
        Color key = Mix(bg, accent, light ? .14 : .23);
        Color hover = Mix(bg, accent, .24);
        Color onAccent = light ? Rgb(0xf3f4f6) : bg;
        Color good = Rgb(light ? 0x00503du : 0x69e8c1u);
        Color warning = Rgb(light ? 0x885000u : 0xffcf72u);
        Color danger = Rgb(light ? 0x8a1e19u : 0xffa585u);

        // Separate tuner feedback from a similar palette accent.
        Color target = Id is "lagoon" or "forest" or "lime"
            ? Rgb(light ? 0x29348bu : 0xb5aaffu) : good;
        Color sharp = Id is "amber" or "coral" or "garnet"
            ? Rgb(light ? 0x69238du : 0xd8a1ffu) : danger;
        return new()
        {
            ["AppBackgroundBrush"] = bg, ["PanelBrush"] = panel, ["PanelBorderBrush"] = edge,
            ["SectionBrush"] = Mix(bg, centre, .32), ["ControlBrush"] = Mix(bg, accent, .14),
            ["ControlHoverBrush"] = hover, ["AccentBrush"] = accent, ["AccentGreenBrush"] = good,
            ["StartBrush"] = good, ["GoodBrush"] = good, ["WarnBrush"] = warning,
            ["DangerBrush"] = danger, ["FavBrush"] = warning, ["TextBrush"] = ink,
            ["MutedTextBrush"] = dim, ["DarkBrush"] = onAccent, ["TabBrush"] = panel,
            ["TabHoverBrush"] = hover, ["TabSelectedBrush"] = accent, ["TabSelectedTextBrush"] = onAccent,
            ["TitleBarBrush"] = bg, ["TitleBorderBrush"] = edge, ["TitleButtonBrush"] = bg,
            ["TitleTextBrush"] = ink, ["TitleHoverBrush"] = accent, ["TitleCloseHoverBrush"] = danger,
            ["TitleDarkBrush"] = onAccent, ["CentreBrush"] = centre,
            ["ToneTextBrush"] = Mix(ink, accent, .32), ["SubtleBrush"] = Mix(bg, ink, .065),
            ["KeyBrush"] = key, ["DialDotBrush"] = light ? bg : Colors.White, ["TargetBrush"] = target, ["SharpBrush"] = sharp,
            ["TicksBrush"] = Mix(centre, ink, light ? .63 : .55), ["WireBrush"] = Mix(bg, ink, .26),
            ["KnobBrush"] = light ? Mix(bg, Colors.White, .18) : Mix(bg, ink, .1),
            ["KnobEdgeBrush"] = Mix(bg, ink, light ? .33 : .24),
            ["ActiveModeBrush"] = light ? accent : key, ["ActiveModeTextBrush"] = light ? onAccent : ink
        };
    }
}

public static class ThemeManager
{
    public static IReadOnlyList<Palette> Palettes { get; } =
    [
        new("amethyst", "Аметист", 0x110e1c, 0x2a1944, 0xc9a6ff, 0xe1dfea, 0xd6cee6, 0x592599, 0x1b112c),
        new("cobalt", "Кобальт", 0x080f21, 0x112e60, 0x83b4ff, 0xdfe5ee, 0xc8d6ea, 0x164293, 0x101e37),
        new("lagoon", "Лагуна", 0x07151f, 0x093949, 0x61dcfb, 0xdae6e9, 0xc4dfe8, 0x00546d, 0x0a2933),
        new("forest", "Хвоя", 0x071915, 0x0c3c31, 0x61e3ba, 0xdde8e3, 0xc7e0d5, 0x00513d, 0x0c2b23),
        new("lime", "Лайм", 0x11170c, 0x293b16, 0xbeeb76, 0xe5e9d8, 0xd3dfb9, 0x384f09, 0x1e2d0b),
        new("amber", "Янтарь", 0x1d150b, 0x432e10, 0xffc459, 0xeae5d7, 0xe8d5b1, 0x6b3b00, 0x32200b),
        new("coral", "Терракота", 0x20110f, 0x492118, 0xff9e7b, 0xebe1dc, 0xe7caba, 0x872e13, 0x391810),
        new("garnet", "Гранат", 0x1c0c14, 0x481426, 0xff859e, 0xeae0e3, 0xe5c7d0, 0x901232, 0x38111d),
        new("orchid", "Орхидея", 0x1a0e20, 0x411944, 0xee9afa, 0xe9dfeb, 0xe2cce7, 0x751980, 0x321036),
        new("graphite", "Графит", 0x101216, 0x262c36, 0xd5deeb, 0xdfe2e6, 0xced4dd, 0x27394a, 0x101924),
    ];

    public static ToolkitTheme CurrentTheme { get; private set; } = new("amethyst", false);
    private static Dictionary<string, Color> _colors = Palettes[0].CreateColors(false);

    public static ToolkitTheme Parse(string? themeName)
    {
        // Existing settings used the standalone names Dark and Light.
        string[] parts = (themeName ?? "").Split('-', 2);
        var palette = Palettes.FirstOrDefault(p => string.Equals(parts[0], p.Id, StringComparison.OrdinalIgnoreCase));
        return new(palette?.Id ?? Palettes[0].Id, parts[^1].Equals("light", StringComparison.OrdinalIgnoreCase));
    }

    public static string ToSettingsValue(ToolkitTheme theme) => $"{theme.Id}-{(theme.IsLight ? "light" : "dark")}";

    private static void Select(ToolkitTheme theme)
    {
        if (CurrentTheme == theme) return;
        CurrentTheme = theme;
        _colors = (Palettes.FirstOrDefault(p => p.Id == theme.Id) ?? Palettes[0]).CreateColors(theme.IsLight);
    }

    public static void Apply(ToolkitTheme theme)
    {
        Select(theme);
        if (Application.Current != null) SetBrushes(Application.Current.Resources, true);
    }

    public static void Apply(DependencyObject root, ToolkitTheme theme)
    {
        Select(theme);
        // Keep the host application's resource dictionary untouched in a DAW.
        ApplyResources(root, true, []);
    }

    public static Color GetColor(string name) => _colors.GetValueOrDefault(name, Colors.Transparent);

    public static SolidColorBrush GetBrush(string name)
    {
        var brush = new SolidColorBrush(GetColor(name));
        brush.Freeze();
        return brush;
    }

    private static void SetBrushes(ResourceDictionary resources, bool all)
    {
        foreach (var name in _colors.Keys)
            if (all || resources.Contains(name)) resources[name] = GetBrush(name);
    }

    private static void ApplyResources(DependencyObject root, bool all, HashSet<DependencyObject> visited)
    {
        if (!visited.Add(root)) return;
        if (root is FrameworkElement element)
        {
            if (all || element is UserControl)
                SetBrushes(element.Resources, all || element is ToolkitHostView);
            if (element is IThemeAware aware) aware.ApplyTheme();

            foreach (object child in LogicalTreeHelper.GetChildren(element))
                if (child is DependencyObject dependency) ApplyResources(dependency, false, visited);
        }

        if (root is not Visual and not Visual3D) return;
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
            ApplyResources(VisualTreeHelper.GetChild(root, i), false, visited);
    }
}
