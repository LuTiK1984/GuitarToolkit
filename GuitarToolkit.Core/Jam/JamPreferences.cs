namespace GuitarToolkit.Core.Jam;

public sealed class JamPreferences
{
    public bool Landscape { get; set; } = true;
    public bool Learn { get; set; } = true;
    public bool NextNotes { get; set; }
    public int Labels { get; set; }
    public int Show { get; set; }
    public int View { get; set; }
    public int Count { get; set; } = 1;
    public int Locks { get; set; }
    public List<string> Favorites { get; set; } = [];
}
