using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ScaleTransform = System.Windows.Media.ScaleTransform;
using System.Windows.Threading;
using AlphaTab;
using AlphaTab.Importer;
using AlphaTab.Midi;
using AlphaTab.Model;
using AlphaTab.Rendering.Utils;
using AlphaTab.Synth;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;
using Microsoft.Win32;

namespace GuitarToolkit.UI;

public partial class TabPlayerView : TheoryView
{
    private static readonly string[] Formats = [".gp", ".gp3", ".gp4", ".gp5", ".gpx", ".xml", ".musicxml", ".mxl"];
    private const string Example = @"\title ""После полуночи""
\tempo 96
.
\track ""Соло-гитара""
\tuning E4 B3 G3 D3 A2 E2
\section ""Вступление"" :8 5.3{h} 7.3 5.2 8.2 5.1 8.2 5.2 7.3 |
3.4 5.3 5.2{h} 6.2 5.1 6.2 5.2 5.3 |
\section ""Куплет"" 5.3 5.2 8.2 8.1 7.1 8.1 8.2 5.2 |
5.4 4.3 7.3 8.2 7.1 8.2 7.3 4.3 |
5.1{h} 8.1 5.1 8.2 5.2 7.3 5.3 7.3 |
5.1 6.2 5.1 8.1 5.1 6.2 5.2 5.3 |
\section ""Припев"" 8.1 8.2 5.2 5.3 7.3 5.3 5.2 8.2 |
7.1 5.1 8.2 5.2 7.3 5.3 4.3 7.3 |
\track ""Ритм-гитара""
\tuning E4 B3 G3 D3 A2 E2
:4 (0.5 2.4 2.3 1.2) * 4 | (1.6 3.5 3.4 2.3) * 4 | (3.5 2.4 0.3 1.2) * 4 | (3.6 2.5 0.4 0.3) * 4 |
(0.5 2.4 2.3 1.2) * 4 | (1.6 3.5 3.4 2.3) * 4 | (3.5 2.4 0.3 1.2) * 4 | (3.6 2.5 0.4 0.3) * 4";
    private readonly LatestRequest<Score> _import = new();
    private Score? _score;
    private string _file = "";
    private int _index, _other = -1, _bar, _shift, _volume;
    private bool _restored, _practice, _attached, _moving;
    private Track Current => _score!.Tracks[_index];
    private int Count => _score?.MasterBars.Count ?? 0;
    private int? _down;
    private (int A, int B)? _loop => _training.Loop;
    private int _speed => _training.Speed;
    private readonly TabPractice _training = new();
    private double? _pending;
    private double[] _starts = [];
    private MasterBarTickLookup[] _sequence = [];
    private TabScrollHandler? _scroll;
    private readonly ScaleTransform _pageScale = new();
    private bool _resizeOnly;
    private readonly DispatcherTimer _resize = new() { Interval = TimeSpan.FromMilliseconds(240) };
    private readonly DispatcherTimer _volumeRampTimer = new() { Interval = TimeSpan.FromMilliseconds(20) };
    private double _currentMasterVolume = .35, _targetMasterVolume = .35;
    private readonly HashSet<string> _failed = new(StringComparer.OrdinalIgnoreCase);
    public ObservableCollection<Track> TracksToDisplay { get; } = [];

    public TabPlayerView()
    {
        InitializeComponent();
        DataContext = this;
    }

    protected override void Setup()
    {
        Settings.RecentTabFilePaths ??= [];
        Settings.FavoriteTabFilePaths ??= [];
        Settings.TabNotation = Math.Clamp(Settings.TabNotation, 0, 2);
        Settings.TabBarsPerRow = Math.Clamp(Settings.TabBarsPerRow, 0, 4);
        Settings.TabCountIn = Math.Clamp(Settings.TabCountIn, 0, 2);
        _volume = Math.Clamp((int)Settings.TabVolumePercent, 0, 100);
        _training.SetSpeed((int)Settings.TabSpeedPercent);
        _countTimer.Tick += CountProgress;
        _volumeRampTimer.Tick += VolumeRampTimer_Tick;
        Page.LayoutTransform = _pageScale;
        _resize.Tick += (_, _) =>
        {
            _resize.Stop();
            if (!IsVisible || (_resizeOnly && (Running || Counting))) return;
            Render();
        };
        Loaded += (_, _) =>
        {
            if (!IsVisible) return;
            Configure();
            RestoreFile();
        };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) { CancelImport(); CancelScan(); Pause(); _resize.Stop(); _down = null; }
            else if (_restored) QueueRender();
            else if (IsLoaded) RestoreFile();
        };
        Unloaded += (_, _) => { CancelImport(); CancelScan(); Pause(); _resize.Stop(); _volumeRampTimer.Stop(); };
        TabScrollViewer.PreviewMouseWheel += (_, e) =>
        {
            if (Settings.TabRibbon) TabScrollViewer.ScrollToHorizontalOffset(TabScrollViewer.HorizontalOffset - e.Delta);
            else TabScrollViewer.ScrollToVerticalOffset(TabScrollViewer.VerticalOffset - e.Delta);
            e.Handled = true;
        };
        TabScrollViewer.SizeChanged += (_, e) =>
        {
            if (!e.WidthChanged || Settings.TabRibbon || _score == null) return;
            // Keep the laid-out score and cursor together while the player is live.
            if (AlphaTab.Width > 0 && e.NewSize.Width > 0)
                _pageScale.ScaleX = _pageScale.ScaleY = Math.Max(310, e.NewSize.Width - 4) / AlphaTab.Width;
            if (!Running && !Counting) QueueRender(resizeOnly: true);
        };
        SizeChanged += (_, _) => { Neck.Height = Math.Clamp(ActualHeight * .31, 125, 245); };
        Seek.ValueChanged += (_, _) =>
        {
            if (_moving || Count == 0) return;
            var tick = Seek.Value;
            var i = MeasureAt(tick);
            if (_loop is { } l && (i < l.A || i > l.B)) ClearLoop();
            Go(tick, i);
        };
        AlphaTab.PreviewMouseRightButtonUp += (_, e) =>
        {
            var beat = Hit(e);
            if (beat != null) ContextMenuFor((int)beat.Voice.Bar.Index);
            e.Handled = true;
        };
        AlphaTab.PreviewMouseLeftButtonDown += (_, e) =>
        {
            var beat = Hit(e);
            if (beat == null) return;
            _down = (int)beat.Voice.Bar.Index;
            AlphaTab.CaptureMouse();
            e.Handled = true;
        };
        AlphaTab.PreviewMouseMove += (_, e) =>
        {
            if (_down is int a && Hit(e) is Beat beat) Highlight(Math.Min(a, (int)beat.Voice.Bar.Index), Math.Max(a, (int)beat.Voice.Bar.Index));
        };
        AlphaTab.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (_down is not int a) return;
            _down = null;
            AlphaTab.ReleaseMouseCapture();
            e.Handled = true;
            if (Hit(e) is not Beat beat) { HighlightLoop(); return; }
            int b = (int)beat.Voice.Bar.Index;
            if (a != b) SetLoop(Math.Min(a, b), Math.Max(a, b));
            else
            {
                if (_loop is { } l && (b < l.A || b > l.B)) ClearLoop();
                HighlightLoop();
                Go(AlphaTab.Api!.TickCache?.GetBeatStart(beat) ?? StartOf(b), b);
                Neck.SetBeat(beat, _shift, Settings.TabFrets);
                if (AlphaTab.Api.PlayerState != PlayerState.Playing) AlphaTab.Api.PlayBeat(beat);
            }
        };
        AlphaTab.LostMouseCapture += (_, _) => { _down = null; HighlightLoop(); };
        Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.FirstOrDefault(Supported) is string file)
                LoadTab(file);
        };
        Refresh();
    }

    private void RestoreFile()
    {
        if (_restored) return;
        _restored = true;
        if (!string.IsNullOrEmpty(Settings.LastTabFilePath)) LoadTab(Settings.LastTabFilePath, true);
        Refresh();
    }

    private Beat? Hit(MouseEventArgs e)
    {
        var p = e.GetPosition(AlphaTab);
        return AlphaTab.Api?.Renderer?.BoundsLookup?.GetBeatAtPos(p.X, p.Y);
    }

    private void QueueRender(bool resizeOnly = false)
    {
        if (_score == null || !IsVisible) return;
        _resizeOnly = resizeOnly && (!_resize.IsEnabled || _resizeOnly);
        _resize.Stop();
        _resize.Start();
    }

    private void Open()
    {
        var d = new OpenFileDialog { Filter = "Guitar Pro и MusicXML|*.gp;*.gp3;*.gp4;*.gp5;*.gpx;*.xml;*.musicxml;*.mxl" };
        if (d.ShowDialog() == true) LoadTab(d.FileName);
    }

    private void CancelImport_Click(object sender, RoutedEventArgs e) => CancelImport();

    private void CancelImport()
    {
        _import.Cancel();
        ImportStatus.Visibility = Visibility.Collapsed;
    }

    internal static Score ParseTab(string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Score score;
        if (path.Length == 0) score = ScoreLoader.LoadAlphaTex(Example, new());
        else
        {
            using var stream = File.OpenRead(path);
            var bytes = new byte[checked((int)stream.Length)];
            for (int p = 0; p < bytes.Length;)
            {
                token.ThrowIfCancellationRequested();
                int count = Math.Min(bytes.Length - p, 65536);
                stream.ReadExactly(bytes.AsSpan(p, count));
                p += count;
            }
            token.ThrowIfCancellationRequested();
            score = ScoreLoader.LoadScoreFromBytes(bytes, new());
        }
        if (score.Tracks.Count == 0 || score.MasterBars.Count == 0 ||
            score.Tracks.Any(t => t.Staves.Count == 0 || t.Staves.Any(s => s.Bars.Count == 0)))
            throw new InvalidDataException("Пустая партия");
        return score;
    }

    private async void LoadTab(string path, bool restore = false)
    {
        if (SynchronizationContext.Current == null)
        {
            await Dispatcher.InvokeAsync(() => LoadTab(path, restore));
            return;
        }
        if (!IsVisible) return;
        ImportLabel.Text = path.Length == 0 ? "Открываю пример…" : "Открываю " + Path.GetFileName(path) + "…";
        ImportStatus.Visibility = Visibility.Visible;
        await _import.RunAsync(token => ParseTab(path, token), score =>
        {
            ImportStatus.Visibility = Visibility.Collapsed;
            ShowScore(score, path, restore);
        }, ex =>
        {
            ImportStatus.Visibility = Visibility.Collapsed;
            AppLogger.Warning("Tab import failed", ex, "Импорт табов");
            _failed.Add(path);
            Notice(ex is FileNotFoundException or DirectoryNotFoundException ? "Файл не найден" :
                "Не удалось прочитать " + Path.GetFileName(path) + ". Попробуйте другой экспорт.");
        });
    }

    private void ShowScore(Score score, string path, bool restore)
    {
        Pause();
        _resize.Stop();
        _training.ClearLoop();
        Selection.Children.Clear();
        DisconnectBacking();
        _file = path;
        _score = score;
        _failed.Remove(path);
        _index = restore ? Math.Clamp(Settings.LastTabTrackIndex, 0, score.Tracks.Count - 1) : 0;
        _other = -1;
        _bar = _shift = 0;
        _tempo = score.Tempo;
        _sequence = [];
        _starts = [];
        _mix = score.Tracks.Select(t => new Channel()).ToArray();
        if (restore) { _mix[_index].Solo = Settings.TabSoloSelectedTrack; _mix[_index].Mute = Settings.TabMuteSelectedTrack; }
        if (path.Length > 0)
        {
            var recent = Settings.RecentTabFilePaths;
            recent.RemoveAll(x => Same(x, path));
            recent.Insert(0, path);
            if (recent.Count > 10) recent.RemoveRange(10, recent.Count - 10);
        }
        _pending = restore ? Math.Max(0, Settings.LastTabTickPosition) : 0;
        Render();
        Refresh();
    }

    private void Configure()
    {
        var api = AlphaTab.Api;
        if (api == null) return;
        if (AlphaTab.Template?.FindName("PART_ScrollView", AlphaTab) is ScrollViewer inner)
        {
            inner.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            inner.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
        }
        var settings = api.Settings;
        settings.Player.EnableCursor = true;
        settings.Player.EnableAnimatedBeatCursor = true;
        settings.Player.EnableUserInteraction = false;
        settings.Player.ScrollMode = ScrollMode.Smooth;
        settings.Player.ScrollSpeed = 250;
        _scroll ??= new TabScrollHandler(TabScrollViewer, () => Settings.TabAutoScroll, _pageScale);
        api.CustomScrollHandler = _scroll;
        var display = settings.Display;
        display.LayoutMode = Settings.TabRibbon ? LayoutMode.Horizontal : LayoutMode.Page;
        if (_score != null)
            foreach (var staff in _score.Tracks.SelectMany(t => t.Staves))
            {
                staff.ShowTablature = !staff.IsPercussion && staff.Tuning.Count > 0 && Settings.TabNotation != 1;
                staff.ShowStandardNotation = !staff.ShowTablature || Settings.TabNotation != 0;
            }
        display.BarsPerRow = Settings.TabBarsPerRow > 0 ? Settings.TabBarsPerRow : -1;
        display.JustifyLastSystem = true;
        display.Scale = (Settings.TabLarge ? 1.25 : 1) * Math.Clamp(ActualWidth / 985, .9, 1.26);
        settings.Notation.RhythmMode = Settings.TabRhythm ? TabRhythmMode.ShowWithBeams : TabRhythmMode.Hidden;
        foreach (var item in new[] { NotationElement.ScoreTitle, NotationElement.ScoreArtist, NotationElement.ScoreSubTitle,
            NotationElement.ScoreAlbum, NotationElement.ScoreWords, NotationElement.ScoreMusic, NotationElement.ScoreWordsAndMusic,
            NotationElement.GuitarTuning, NotationElement.ChordDiagrams })
            settings.Notation.Elements.Set(item, false);
        static Color Tone(string key)
        {
            var c = ThemeManager.GetColor(key);
            return new Color(c.R, c.G, c.B, 255);
        }
        var r = display.Resources;
        AlphaTab.BarCursorFill = new System.Windows.Media.SolidColorBrush(ThemeManager.GetColor(Mint)) { Opacity = .09 };
        r.MainGlyphColor = Tone(Ink);
        r.SecondaryGlyphColor = Tone("ToneTextBrush");
        r.BarNumberColor = Tone(Accent);
        r.StaffLineColor = Tone("TicksBrush");
        r.BarSeparatorColor = Tone("MutedTextBrush");
        r.ScoreInfoColor = Tone(Ink);
        api.UpdateSettings();
        if (_attached) return;
        _attached = true;
        api.RenderFinished.On(e =>
        {
            if (e == null) return;
            Dispatcher.InvokeAsync(() =>
            {
                if (e.TotalHeight > 0) Page.Height = Math.Ceiling(e.TotalHeight) + 2;
                if (e.TotalWidth > 0) Page.Width = Math.Ceiling(e.TotalWidth) + 2;
            });
        });
        api.PlayerReady.On(() => Dispatcher.InvokeAsync(Ready));
        api.PostRenderFinished.On(() => Dispatcher.InvokeAsync(() =>
        {
            if (_pending.HasValue || _sequence.Length == 0) Ready();
            else HighlightLoop();
        }));
        api.PlayerFinished.On(() =>
        {
            int revision = Volatile.Read(ref _revision);
            Dispatcher.InvokeAsync(() =>
            {
                if (revision == _revision && CountEach && !Counting && IsVisible) Repeat();
            });
        });
        api.PlayerPositionChanged.On(e =>
        {
            int revision = Volatile.Read(ref _revision);
            Dispatcher.InvokeAsync(() => { if (revision == _revision) Position(e); });
        });
        api.PlayedBeatChanged.On(b => Dispatcher.InvokeAsync(() =>
        {
            if (Counting || _score == null || !IsVisible || b?.Voice?.Bar?.Staff?.Track != Current) return;
            Neck.SetBeat(b, _shift, Settings.TabFrets);
        }));
        api.PlayerStateChanged.On(e => Dispatcher.InvokeAsync(() =>
        {
            if (e.State != PlayerState.Playing && !Running)
            {
                _media.Pause();
                _mediaPlaying = false;
                if (!Counting && _pageScale.ScaleX != 1) QueueRender(resizeOnly: true);
            }
            UpdateTransport();
        }));
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        Neck?.InvalidateVisual();
        QueueRender();
    }

    private void Render()
    {
        if (_score == null || AlphaTab.Api == null) return;
        try
        {
            _pageScale.ScaleX = _pageScale.ScaleY = 1;
            var second = _other >= 0 && !_practice ? _score.Tracks[_other] : null;
            bool sameTracks = TracksToDisplay.Count == (second == null ? 1 : 2) &&
                TracksToDisplay[0] == Current && (second == null || TracksToDisplay[1] == second);
            Configure();
            AlphaTab.Width = Settings.TabRibbon ? double.NaN : Math.Max(310, TabScrollViewer.ActualWidth - 4);
            if (sameTracks)
            {
                // Relayout only. RenderTracks also rebuilds MIDI and rewinds the player.
                AlphaTab.Api.Render();
                return;
            }
            _pending ??= AlphaTab.Api.TickPosition;
            TracksToDisplay.Clear();
            TracksToDisplay.Add(Current);
            if (second != null) TracksToDisplay.Add(second);
            AlphaTab.RenderTracks();
        }
        catch (Exception ex)
        {
            AppLogger.Warning("Tab render failed", ex, "Отображение табов");
            Notice("Не удалось отобразить дорожку");
        }
    }

    public bool SaveTo(UserSettings settings)
    {
        bool tempoSaved = _tempoWrites.Flush();
        if (_score == null) return tempoSaved;
        settings.LastTabFilePath = _file;
        settings.LastTabTrackIndex = _index;
        settings.LastTabTickPosition = _pending ?? AlphaTab.Api?.TickPosition ?? 0;
        settings.TabVolumePercent = _volume;
        settings.TabSpeedPercent = _speed;
        settings.TabSoloSelectedTrack = _mix[_index].Solo;
        settings.TabMuteSelectedTrack = _mix[_index].Mute;
        return tempoSaved;
    }

    private void SetMasterVolumeSmoothly(double volume)
    {
        _targetMasterVolume = volume;

        if (!_volumeRampTimer.IsEnabled)
        {
            _volumeRampTimer.Start();
        }
    }

    private void VolumeRampTimer_Tick(object? sender, EventArgs e)
    {
        var api = AlphaTab?.Api;
        if (api == null)
        {
            _volumeRampTimer.Stop();
            return;
        }

        double difference = _targetMasterVolume - _currentMasterVolume;
        if (Math.Abs(difference) <= 0.005d)
        {
            _currentMasterVolume = _targetMasterVolume;
            api.MasterVolume = _currentMasterVolume;
            _volumeRampTimer.Stop();
            return;
        }

        _currentMasterVolume += Math.Sign(difference) * Math.Min(Math.Abs(difference), 0.025d);
        api.MasterVolume = _currentMasterVolume;
    }

    private sealed class TabScrollHandler : IScrollHandler
    {
        private readonly ScrollViewer _scrollViewer;
        private readonly Func<bool> _isEnabled;
        private readonly ScaleTransform _scale;
        private DateTime _lastScrollUtc = DateTime.MinValue;

        public TabScrollHandler(
            ScrollViewer scrollViewer,
            Func<bool> isEnabled, ScaleTransform scale)
        {
            _scrollViewer = scrollViewer;
            _isEnabled = isEnabled;
            _scale = scale;
        }

        public void ForceScrollTo(BeatBounds currentBeatBounds)
        {
            ScrollToBeat(currentBeatBounds, true);
        }

        public void OnBeatCursorUpdating(
            BeatBounds startBeat,
            BeatBounds? endBeat,
            MidiTickLookupFindBeatResultCursorMode cursorMode,
            double actualBeatCursorStartX,
            double actualBeatCursorEndX,
            double actualBeatCursorTransitionDuration)
        {
            ScrollToBeat(startBeat, false);
        }

        public void Dispose()
        {
        }

        private void ScrollToBeat(BeatBounds? beatBounds, bool force)
        {
            if (beatBounds == null || !_isEnabled())
                return;

            if (!force && (DateTime.UtcNow - _lastScrollUtc).TotalMilliseconds < 220)
                return;

            _lastScrollUtc = DateTime.UtcNow;

            _scrollViewer.Dispatcher.BeginInvoke(() =>
            {
                var bounds = beatBounds.VisualBounds;
                double top = bounds.Y * _scale.ScaleY;
                double bottom = (bounds.Y + bounds.H) * _scale.ScaleY;
                double viewportTop = _scrollViewer.VerticalOffset;
                double viewportBottom = viewportTop + _scrollViewer.ViewportHeight;

                if (force || top < viewportTop + 80d || bottom > viewportBottom - 120d)
                {
                    double targetY = Math.Max(0d, top - 120d);
                    _scrollViewer.ScrollToVerticalOffset(targetY);
                }

                double cursorX = beatBounds.OnNotesX > 0d
                    ? beatBounds.OnNotesX
                    : bounds.X + bounds.W / 2d;
                cursorX *= _scale.ScaleX;
                double viewportLeft = _scrollViewer.HorizontalOffset;
                double viewportRight = viewportLeft + _scrollViewer.ViewportWidth;
                double viewportWidth = _scrollViewer.ViewportWidth;
                double comfortRight = viewportLeft + viewportWidth * 0.84d;

                if (force)
                {
                    double targetX = Math.Max(0d, cursorX - viewportWidth * 0.40d);
                    _scrollViewer.ScrollToHorizontalOffset(targetX);
                }
                else if (cursorX > comfortRight || cursorX < viewportLeft)
                {
                    double targetX = Math.Max(0d, cursorX - viewportWidth * 0.38d);
                    if (targetX != viewportLeft)
                    {
                        _scrollViewer.ScrollToHorizontalOffset(targetX);
                    }
                }
            }, DispatcherPriority.Background);
        }
    }
}
