using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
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
    public bool PracticeDropD { get; set; }
    public int ScaleStart { get; set; } = 5;
    public HashSet<string> FavoriteScales { get; set; } = new();

    public int CircleKey { get; set; }
    public HashSet<int> FavoriteKeys { get; set; } = new();
    public int[] IntervalPool { get; set; } = [1, 2, 3, 4, 5, 6, 7];
    public IntervalScore[] IntervalScores { get; set; } = [];
    public IntervalDirection IntervalDirection { get; set; }
    public bool EarTraining { get; set; }

    // Прогрессии
    public string? IdeaModelPath { get; set; }
    public string? PhraseModelPath { get; set; }
    public string? PhraseDictionary { get; set; }
    public string LastProgressionKey { get; set; } = "C";
    public int LastModeIndex { get; set; } = 0;
    public int ProgressionBPM { get; set; } = 120;

    // Desktop
    public int LastInputDevice { get; set; } = 0;
    public string? LastInputName { get; set; }

    public int ResolveInput(string[] devices)
    {
        if (devices.Length == 0) return -1;
        if (string.IsNullOrEmpty(LastInputName))
            return Math.Clamp(LastInputDevice, 0, devices.Length - 1);
        // Never start recording an unrelated microphone when the preferred USB input disappears.
        if ((uint)LastInputDevice < devices.Length && devices[LastInputDevice] == LastInputName)
            return LastInputDevice;
        return Array.IndexOf(devices, LastInputName);
    }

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

    public Jam.JamPreferences JamOptions { get; set; } = new();
    private ProfileFiles? files;
    private JsonObject? baseline;

    [JsonIgnore] public MusicLibrary Library { get; private set; } = null!;
    [JsonIgnore] public bool LoadFailed { get; private set; }

    // Set on the test process only so installer and host checks never migrate a real profile.
    public static string ProfileDirectory { get; } =
        Environment.GetEnvironmentVariable("GUITARTOOLKIT_PROFILE_DIR") is { Length: > 0 } path &&
        Path.IsPathFullyQualified(path) ? path :
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GuitarToolkit");

    public static UserSettings Load() => Load(ProfileDirectory);

    public static UserSettings Load(string folder)
    {
        var store = new ProfileFiles(folder);
        var settings = new UserSettings();
        try
        {
            using var handle = store.Enter();
            var preferences = store.LoadPreferences();
            settings = preferences.Deserialize<UserSettings>() ?? new UserSettings();
            settings.Library = new MusicLibrary(store, store.OpenLibrary(preferences));
            settings.Library.OpenJams(preferences);
        }
        catch (Exception ex) when (ProfileFiles.StorageError(ex))
        {
            settings.LoadFailed = true;
            settings.Library = new MusicLibrary(store, MusicLibrary.Data.Import(new JsonObject()));
        }
        settings.files = store;
        settings.baseline = JsonSerializer.SerializeToNode(settings)!.AsObject();
        return settings;
    }

    public bool Save()
    {
        if (files == null || baseline == null || LoadFailed) return false;
        try
        {
            var local = JsonSerializer.SerializeToNode(this)!.AsObject();
            if (JsonNode.DeepEquals(local, baseline)) return true;
            using var handle = files.Enter();
            var latest = files.LoadPreferences();
            foreach (var (key, value) in local)
            {
                if (JsonNode.DeepEquals(value, baseline[key])) continue;
                latest[key] = key switch
                {
                    nameof(JamOptions) => MergeJamOptions(baseline[key], value, latest[key]),
                    nameof(FavoriteKeys) => MergeFavorites<int>(baseline[key], value, latest[key]),
                    nameof(FavoriteScales) or nameof(FavoriteTabFilePaths) =>
                        MergeFavorites<string>(baseline[key], value, latest[key], StringComparer.OrdinalIgnoreCase),
                    _ => value?.DeepClone()
                };
            }
            ProfileFiles.Write(files.Settings, latest);
            // Keep our own snapshot as the reference for the next delta.
            baseline = local;
            return true;
        }
        catch (Exception ex) when (ProfileFiles.StorageError(ex)) { return false; }
    }

    private static JsonNode? MergeJamOptions(JsonNode? before, JsonNode? local, JsonNode? disk)
    {
        if (local is not JsonObject edited) return disk?.DeepClone();
        var merged = disk?.DeepClone().AsObject() ?? new JsonObject();
        foreach (var (name, value) in edited)
        {
            if (JsonNode.DeepEquals(value, before?[name])) continue;
            merged[name] = name == nameof(Jam.JamPreferences.Favorites)
                ? MergeFavorites<string>(before?[name], value, disk?[name])
                : value?.DeepClone();
        }
        return merged;
    }

    private static JsonNode? MergeFavorites<T>(JsonNode? before, JsonNode? local, JsonNode? disk,
        IEqualityComparer<T>? comparer = null)
    {
        var old = before?.Deserialize<T[]>() ?? [];
        var edited = local?.Deserialize<T[]>() ?? [];
        var current = disk?.Deserialize<T[]>() ?? [];
        return JsonSerializer.SerializeToNode(current.Except(old.Except(edited, comparer), comparer)
            .Union(edited.Except(old, comparer), comparer).ToArray());
    }
}
