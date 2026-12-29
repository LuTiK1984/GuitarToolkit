using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public partial class IntervalTrainerView : TheoryView
{
    private IntervalTrainer _trainer = null!;
    private bool _hint;
    private static readonly string[] DirectionNames = ["Вверх", "Вниз", "Вместе"];
    private static readonly string[] ModeNames = ["Тренировка", "Ошибки", "Экзамен"];
    private static readonly int[] Easy = [1, 2, 3, 4, 5, 6, 7];
    private bool Exam => _trainer.Mode == TrainingMode.Exam;
    private bool Revealed => _trainer.Answer != null;
    private const string Chart = "M4 19v-6m5 6V7m5 12V3m5 16V9";
    private const string Ear = "M3 16v-4a9 9 0 0 1 18 0v4M3 13h4v7H5a2 2 0 0 1-2-2zM21 13h-4v7h2a2 2 0 0 0 2-2z";
    private const string Hint = "M9 17c0-4-4-4-4-9a7 7 0 0 1 14 0c0 5-4 5-4 9zM10 21h4";
    private static string Percent(int correct, int total) => total == 0 ? "—" : $"{Math.Round(100d * correct / total)}%";

    public IntervalTrainerView() => InitializeComponent();

    protected override void Setup()
    {
        _trainer = new IntervalTrainer(Settings.IntervalScores);
        Settings.IntervalScores = _trainer.Scores;
        _trainer.SetDirection(Enum.IsDefined(Settings.IntervalDirection) ? Settings.IntervalDirection : IntervalDirection.Up);
        if (!_trainer.Start(TrainingMode.Practice, Settings.IntervalPool ?? Easy)) _trainer.Start(TrainingMode.Practice, Easy);
        Settings.IntervalPool = _trainer.Pool;
        Play.Content = Glyph(Triangle, true, 21);
        Listen.Content = Row(Glyph(Ear, size: 38), Txt("   Слушать интервал", 22));
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        Neck.InvalidateVisual();
    }

    private void PlayClick(object sender, RoutedEventArgs e) => PlayPair(true);

    private void PlayPair(bool toggle = false)
    {
        if (!toggle) Stop();
        Sound(sr => TheoryAudio.Interval(_trainer.Shape, _trainer.Direction, sr), Play);
    }

    private void ChangeDirection(int value)
    {
        _trainer.SetDirection((IntervalDirection)value);
        Settings.IntervalDirection = _trainer.Direction;
        Refresh();
        PlayPair();
    }

    private void ToggleEar()
    {
        Settings.EarTraining = !Settings.EarTraining;
        Refresh();
        if (Settings.EarTraining && !Revealed) PlayPair();
    }

    private void Start(TrainingMode mode, IEnumerable<int>? selected = null)
    {
        if (!_trainer.Start(mode, selected)) { Notice("Пока нет ошибок для повторения"); return; }
        Settings.IntervalPool = _trainer.Pool;
        _hint = false;
        Refresh();
        PlayPair();
    }

    private void Answer(int value)
    {
        if (Revealed) return;
        _trainer.CheckAnswer(value);
        _hint = false;
        Refresh();
        if (Actions.Children[^1] is Button next) next.Focus();
    }

    private void Advance()
    {
        if (Exam && !Revealed) return;
        Stop();
        bool finished = Exam && _trainer.ExamCount == IntervalTrainer.ExamLength;
        bool reviewed = _trainer.Mode == TrainingMode.Review && _trainer.Missed.Length == 0;
        _trainer.Next();
        _hint = false;
        Refresh();
        if (finished) Statistics(true);
        else
        {
            if (reviewed) Notice("Все ошибки исправлены");
            PlayPair();
        }
    }

    protected override bool Shortcut(Key key)
    {
        if (key == Key.P) PlayPair(true);
        else if (key == Key.Enter && Revealed && (Keyboard.FocusedElement is not Button button ||
                 Actions.Children.Contains(button))) Advance();
        else if (key is >= Key.D1 and <= Key.D9 || key is >= Key.NumPad1 and <= Key.NumPad9)
        {
            int index = key >= Key.NumPad1 ? key - Key.NumPad1 : key - Key.D1;
            if (index >= _trainer.Choices.Length) return false;
            Answer(_trainer.Choices[index]);
        }
        else return false;
        return true;
    }

    protected override void Refresh()
    {
        var pool = _trainer.Pool;
        string range = pool.SequenceEqual(Easy) ? "До квинты" : pool.Length == 12 && pool[0] == 1 ? "До октавы" :
            pool.Length == 13 ? "Все интервалы" : $"Свой набор · {pool.Length}";
        RangeButton.Content = Row(Glyph("M3 6h18M6 12h12M9 18h6", size: 17), Txt("   " + range + "  "), Glyph(Down, size: 12));
        string stats = Exam ? $"{_trainer.ExamCount} / {IntervalTrainer.ExamLength}" :
            _trainer.TotalAnswers == 0 ? "Статистика" : $"{_trainer.CorrectAnswers} / {_trainer.TotalAnswers}    {Percent(_trainer.CorrectAnswers, _trainer.TotalAnswers)}";
        Stats.Content = Row(Glyph(Chart), Txt("  " + stats));
        Bar.Visibility = Training.Visibility = Show(!Zoom);
        HeaderRow.Height = new GridLength(Zoom ? 0 : 70);
        Directions.Content = Segments(DirectionNames, (int)_trainer.Direction, ChangeDirection,
            ["M4 18 19 5m-9 0h9v9", "M4 6l15 13M10 19h9v-9", "M7 4v16M17 4v16"]);
        Training.Content = Segments(ModeNames, (int)_trainer.Mode, i =>
        {
            if ((int)_trainer.Mode == i) return;
            if (i == 1 && _trainer.Missed.Length == 0) { Notice("Пока нет ошибок для повторения"); return; }
            ConfirmExam(() => Start((TrainingMode)i));
        }, ["M21 12a9 9 0 1 1-9-9M17 12a5 5 0 1 1-5-5M12 12l8-8M17 3v4h4",
            "M4 10a8 8 0 1 1 1 7M4 5v5h5", "M7 4H4v17h16V4h-3M8 3h8v4H8zM8 14l3 3 5-6"]);

        DrawQuestion();
        BuildAnswers();
        Actions.Children.Clear();
        var ear = Btn("На слух", _ => ToggleEar(), Settings.EarTraining, Ear);
        ear.ToolTip = "Скрывать гриф до ответа";
        Actions.Children.Add(ear);
        if (Revealed)
        {
            var next = Btn(Exam && _trainer.ExamCount == IntervalTrainer.ExamLength ? "Итоги" : "Дальше   →", _ => Advance());
            next.SetResourceReference(BackgroundProperty, Accent);
            next.SetResourceReference(ForegroundProperty, "DarkBrush");
            next.Width = 138;
            next.Height = 45;
            next.Margin = new Thickness(10, 0, 0, 0);
            Actions.Children.Add(next);
        }
        else if (Exam) Actions.Children.Add(Btn("Завершить экзамен", _ =>
        {
            Stop();
            _trainer.Start(TrainingMode.Practice);
            Refresh();
            Statistics(true);
        }));
        else
        {
            Actions.Children.Add(Btn("Подсказка", _ => { _hint = !_hint; Refresh(); }, _hint, Hint));
            Actions.Children.Add(Btn("Пропустить   ›", _ => Advance()));
        }
    }

    private string Note(FretPoint p) => Harmony.Name(p.Pitch, Settings.PreferFlats) + (p.Midi / 12 - 1);

    private string Finger(FretPoint p, FretPoint other)
    {
        string where = $"{6 - p.String}-я · ";
        if (p.Fret == 0) return where + "открытая";
        int span = p.Fret - other.Fret;
        string finger = other.Fret == 0 || span < 0 ? "указательный" : span switch
        {
            0 when _trainer.Direction == IntervalDirection.Together && Math.Abs(p.String - other.String) == 1 => "мини-баррэ",
            0 when p.String < other.String => "указательный",
            0 or 1 => "средний", 2 => "безымянный", _ => "мизинец"
        };
        return where + $"{p.Fret} лад · {finger}";
    }

    private void DrawQuestion()
    {
        int n = _trainer.Shape.Distance;
        bool together = _trainer.Direction == IntervalDirection.Together;
        var (a, b) = _trainer.Shape.Ordered(_trainer.Direction);
        string distance = n + (n == 1 ? " полутон" : n is >= 2 and <= 4 ? " полутона" : " полутонов");
        Question.Text = Revealed ? _trainer.CurrentInterval.Name : "Какой интервал?";
        Question.FontSize = Revealed ? 35 : 43;
        bool correct = n == _trainer.Answer;
        Fingers.Children.Clear();
        if (Revealed)
        {
            string verdict = correct ? "Верно" : "Ваш ответ — " + IntervalTrainer.AllIntervals[_trainer.Answer!.Value].ShortName;
            Detail.Text = $"{verdict}    ·    {Note(a)}{(together ? " + " : " → ")}{Note(b)}    ·    {distance}";
            Fingers.Children.Add(Txt("●  " + Finger(a, b) + "     ", 13, Accent));
            Fingers.Children.Add(Txt("●  " + Finger(b, a), 13, Mint));
            if (_trainer.Alternatives.Length > 1)
            {
                var change = Btn("Другая позиция", _ => { _trainer.ChangeShape(); DrawQuestion(); }, icon: Shuffle);
                change.ToolTip = "Те же ноты на других струнах";
                Fingers.Children.Add(change);
            }
        }
        else Detail.Text = _hint ? distance : Exam ? $"Задание {_trainer.ExamCount + 1} из {IntervalTrainer.ExamLength}" :
            _trainer.Mode == TrainingMode.Review ? $"Осталось исправить · {_trainer.Missed.Length}" :
            Settings.EarTraining ? "Нажмите P или кнопку воспроизведения" : "Определите расстояние между нотами на грифе";
        Detail.SetResourceReference(ForegroundProperty, !Revealed ? Dim : correct ? Mint : "DangerBrush");
        bool hidden = Settings.EarTraining && !Revealed;
        Neck.Visibility = Show(!hidden);
        Listen.Visibility = Show(hidden);
        var pair = new IntervalMarkers(a, b, Revealed ? Note(a) : together ? "•" : "1",
            Revealed ? Note(b) : together ? "•" : "2", together);
        Neck.Update(new(Settings, 0, [], [], NoteMode.Notes, -1, null, null, 0, null, pair), null, true);
        Neck.IsHitTestVisible = false;
        AutomationProperties.SetName(Neck, $"{6-a.String}-я струна, лад {a.Fret}. {6-b.String}-я струна, лад {b.Fret}");
    }

    private void BuildAnswers()
    {
        Answers.Children.Clear();
        var choices = _trainer.Choices;
        bool compact = choices.Length > 8;
        foreach (int i in choices)
        {
            var item = IntervalTrainer.AllIntervals[i];
            var b = Btn(item.Name, _ => Answer(i));
            b.ToolTip = item.Name;
            bool hit = Revealed && i == _trainer.Shape.Distance, wrong = _trainer.Answer == i && !hit;
            string color = hit ? Mint : wrong ? "DangerBrush" : Accent;
            var stack = new StackPanel();
            var shorthand = Txt(item.ShortName, compact ? 19 : 23, color);
            shorthand.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(shorthand);
            if (!compact)
            {
                var title = Txt(item.Name, 12, "ToneTextBrush");
                title.HorizontalAlignment = HorizontalAlignment.Center;
                stack.Children.Add(title);
            }
            b.Content = stack;
            b.Padding = new Thickness(1);
            b.Margin = new Thickness(4);
            b.MaxWidth = 160;
            b.Height = compact ? 64 : 82;
            b.SetResourceReference(BackgroundProperty, hit || wrong ? "KeyBrush" : "SubtleBrush");
            b.IsEnabled = !Revealed || hit || wrong;
            Answers.Children.Add(b);
        }
    }
}
