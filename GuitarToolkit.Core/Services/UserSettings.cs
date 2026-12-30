using System.Text.Json;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.Core.Services;

/// <summary>
/// Настройки пользователя. Сохраняются между сессиями в JSON.
/// </summary>
public class UserSettings
{
    // Тюнер
    public float TunerGainDb { get; set; } = 20f;
    public float ReferenceA { get; set; } = 440f;
    public int TuningIndex { get; set; } = 0;
    public bool TunerPrecise { get; set; }
    public bool TunerMotion { get; set; } = true;

    // Метроном
    public int BPM { get; set; } = 120;
    public int BeatsPerMeasure { get; set; } = 4;
    public float MetronomeVolume { get; set; } = 0.8f;
    public int BeatUnit { get; set; } = 4;
    public int Subdivision { get; set; } = 1;
    public string BeatLevels { get; set; } = "2111";
    public int TempoStep { get; set; } = 5;
    public int ClickSound { get; set; }
    public bool MetronomeMotion { get; set; } = true;
    public PracticePlan Practice { get; set; } = new();

    // Аккорды
    public string LastChordRoot { get; set; } = "C";
    public string LastChordType { get; set; } = "Major";

    // Гаммы
    public string LastScaleRoot { get; set; } = "C";
    public int LastScaleIndex { get; set; } = 0;
    public bool LeftHanded { get; set; }
    public bool FlatFretboard { get; set; }
    public bool OutlineNotes { get; set; }
    public bool PreferFlats { get; set; }
    public int FretCount { get; set; } = 17;
    public int ChordLayout { get; set; }
    public int ChordLabels { get; set; }
    public int ScaleLayout { get; set; }
    public bool ScaleDegrees { get; set; }
    public int ScaleStart { get; set; } = 5;
    public HashSet<string> FavoriteScales { get; set; } = new();

    public int CircleKey { get; set; }
    public HashSet<int> FavoriteKeys { get; set; } = new();
    public int[] IntervalPool { get; set; } = [1, 2, 3, 4, 5, 6, 7];
    public IntervalScore[] IntervalScores { get; set; } = [];
    public IntervalDirection IntervalDirection { get; set; }
    public bool EarTraining { get; set; }

    // Прогрессии
    public ComposerScore? Composer { get; set; }
    public List<SavedSketch> Sketches { get; set; } = [];
    public string? IdeaModelPath { get; set; }
    public string? PhraseModelPath { get; set; }
    public string? PhraseDictionary { get; set; }
    public string LastProgressionKey { get; set; } = "C";
    public int LastModeIndex { get; set; } = 0;
    public int ProgressionBPM { get; set; } = 120;

    // Desktop
    public int LastInputDevice { get; set; } = 0;
    public string ThemeName { get; set; } = "Dark";
    public string Language { get; set; } = "ru-RU";

    // Табы
    public string LastTabFilePath { get; set; } = "";
    public string TabLibraryFolderPath { get; set; } = "";
    public List<string> RecentTabFilePaths { get; set; } = new();
    public List<string> FavoriteTabFilePaths { get; set; } = new();
    public int LastTabTrackIndex { get; set; } = 0;
    public double LastTabTickPosition { get; set; } = 0d;
    public double TabVolumePercent { get; set; } = 35d;
    public double TabSpeedPercent { get; set; } = 100d;
    public bool TabAutoScroll { get; set; } = true;
    public double TabSyncOffsetMilliseconds { get; set; } = 0d;
    public bool TabSoloSelectedTrack { get; set; }
    public List<TabBookmark> TabBookmarks { get; set; } = [];
    public int TabNotation { get; set; }
    public int TabBarsPerRow { get; set; }
    public bool TabRibbon { get; set; }
    public bool TabLarge { get; set; }
    public bool TabFrets { get; set; }
    public bool TabRhythm { get; set; } = true;
    public bool TabMetronome { get; set; }
    public int TabCountIn { get; set; }
    public bool TabCountEach { get; set; }
    public bool TabMuteSelectedTrack { get; set; }

    // ── Файл ─────────────────────────────────────────────────

    private static string FilePath =>
        System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GuitarToolkit", "settings.json");

    public static UserSettings Load()
    {
        try
        {
            if (!System.IO.File.Exists(FilePath)) return new UserSettings();
            string json = System.IO.File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<UserSettings>(json) ?? new UserSettings();
        }
        catch (Exception ex)
        {
            AppLogger.Warning("Failed to load user settings.", ex);
            return new UserSettings();
        }
    }

    public void Save()
    {
        try
        {
            var dir = System.IO.Path.GetDirectoryName(FilePath)!;
            if (!System.IO.Directory.Exists(dir))
                System.IO.Directory.CreateDirectory(dir);

            var options = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(this, options);
            // A crash mid-write must not truncate the user's sketches and bookmarks.
            var temp = System.IO.Path.Combine(dir, System.IO.Path.GetRandomFileName());
            try
            {
                System.IO.File.WriteAllText(temp, json);
                System.IO.File.Move(temp, FilePath, overwrite: true);
            }
            finally
            {
                System.IO.File.Delete(temp);
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warning("Failed to save user settings.", ex);
        }
    }
}
