using System.Windows;
using System.Windows.Controls;
using GuitarToolkit.Core.Jam;

namespace GuitarToolkit.UI;

public partial class JamView
{
    StackPanel Degrees(bool popup)
    {
        var row = Row();
        for (int k = 0; k < scale.Pitches.Length; k++)
        {
            int pitch = scale.Pitches[k];
            var note = Txt(scale.Labels[k], 14, k == 0 ? Mint : Ink);
            var degree = Txt(scale.Degrees[k], 12, k == 0 ? Mint : Dim);
            if (scale.Color[k]) note.Foreground = degree.Foreground = JamNeck.Amber;
            note.HorizontalAlignment = degree.HorizontalAlignment = HorizontalAlignment.Center;
            var b = Btn(scale.Labels[k] + " · " + scale.Degrees[k], _ => { if (popup) Dismiss(); Note(pitch); }, Neck.FocusNote == pitch);
            b.Width = popup ? 53 : Math.Clamp(ActualWidth * .031, 32, 49); b.Padding = new(1, 3, 1, 3);
            if (scale.Color[k] && Neck.FocusNote != pitch) b.SetResourceReference(BackgroundProperty, "SubtleBrush");
            b.Content = new StackPanel { Children = { note, degree } };
            row.Children.Add(b);
        }
        row.HorizontalAlignment = HorizontalAlignment.Center;
        return row;
    }
    void DrawGuide()
    {
        lesson = JamTheory.Analyze(chart, Current.Symbol, FollowingName);
        bool auto = Opt.Learn && lesson.Options.Length > 0;
        var key = JamChord.Parse(chart.Key)!;
        scale = auto ? lesson.Options.FirstOrDefault(x => ChoiceKey(x) == chart.Choices.GetValueOrDefault(ChoiceId)) ?? lesson.Options[0]
            : JamTheory.At(chart.Scale, key.Root, key.Tonic);
        moves = auto ? JamTheory.Moves(lesson, scale, Settings.PracticeDropD) : [];
        bool arrival = selectedMove != null && destination == (bar, slot) && phase * Beats < Current.Beat + 1;
        Neck.DropD = Settings.PracticeDropD;
        Neck.Scale = scale; Neck.Lesson = lesson;
        Neck.Highlight(Tracing || arrival ? selectedMove : null, arrival);
        var learn = Btn("Лады", _ => { Opt.Learn = !Opt.Learn; ClearNote(); DrawGuide(); }, Opt.Learn, "M9 17c0-4-4-4-4-9a7 7 0 0 1 14 0c0 5-4 5-4 9zM10 21h4");
        var chooser = Picker(scale.Name, b => ModesMenu(b, false), max: ActualWidth * .21);
        var right = Row();
        if (Opt.Learn)
        {
            var move = Tracing ? selectedMove : moves.FirstOrDefault();
            right.Children.Add(Btn(auto ? (move == null ? "" : move.Label + "   ") + "Разбор" : "Нет разбора", _ => Explain(), true));
        }
        var target = Symbol("Ноты следующего аккорда пунктиром", "M21 12a9 9 0 1 1-9-9M17 12a5 5 0 1 1-5-5M12 12l8-8M17 3v4h4", _ => { Opt.NextNotes = !Opt.NextNotes; DrawGuide(); });
        if (Opt.NextNotes) target.SetResourceReference(BackgroundProperty, "KeyBrush");
        right.Children.Add(target); right.Children.Add(Symbol("Настроить гриф", Sliders, _ => NeckMenu()));
        Three(Guide, Row(learn, chooser), auto ? Degrees(false) : Row(Txt("●  Основной тон    ", 13, Mint), Txt("●  Аккорд    ", 13, Accent), Txt("○  Гамма", 13, Dim)), right);
    }
    void NeckMenu()
    {
        Panel("Гриф");
        Items.Children.Add(Segments(["Стандартный", "Drop D"], Settings.PracticeDropD ? 1 : 0, i =>
        {
            Settings.PracticeDropD = i == 1;
            ClearNote(); DrawGuide(); NeckMenu();
        }));
        Items.Children.Add(Segments(["Всё", "Гамма", "Аккорд"], Opt.Show, i => { Opt.Show = i; DrawGuide(); NeckMenu(); }));
        Item("Открыть тюнер в этом строе", () => Host.TuneFor(Enumerable.Range(0, 6)
            .Select(s => Core.Models.Harmony.OpenNote(s, Settings.PracticeDropD)).ToArray()));
        Hint("Подписи");
        Items.Children.Add(Segments(["Ноты", "Ступени", "Точки"], Opt.Labels, i => { Opt.Labels = i; DrawGuide(); NeckMenu(); }));
        Hint("Янтарное кольцо отмечает характерные ступени лада. Нажми на ноту, чтобы увидеть все её позиции. Пунктир показывает новые ноты следующего аккорда.");
    }

    string ChoiceKey(JamScale choice) => chart.SourceMode == choice.Mode.Id && lesson.Chord?.Root == choice.Pitches[0]
        ? choice.Mode.Id + "@chord" : choice.Mode.Id;

    void UseMode(JamScale choice, bool popup)
    {
        if (choice == lesson.Options[0]) chart.Choices.Remove(ChoiceId);
        else chart.Choices[ChoiceId] = ChoiceKey(choice);
        ClearNote(); DrawGuide();
        if (popup) Explain();
    }
    void ModesMenu(Button b, bool popup)
    {
        Pause();
        bool learn = Opt.Learn && lesson.Options.Length > 0;
        if (popup) Panel("Лады над " + Part(bar), 405); else MenuAt(b, 325);
        if (learn)
        {
            foreach (var m in lesson.Options)
                Item(m.Name + (m == lesson.Options[0] ? "   ·   Авто" : ""), () => UseMode(m, popup), scale == m);
            Item("Одна гамма на весь джем", () => { Opt.Learn = false; ClearNote(); DrawGuide(); });
        }
        else foreach (var m in JamTheory.Modes)
                Item(m.Name, () => { chart.Scale = m.Id; ClearNote(); DrawGuide(); }, m.Id == chart.Scale);
    }
    void Explain()
    {
        Pause();
        Panel("Разбор   ·   " + Part(bar) + (Following == (bar, slot) ? "" : " → " + FollowingName), 505);
        if (lesson.Options.Length == 0)
        {
            Hint("В этом такте нет знакомой подписи аккорда. Выбери гамму вручную или укажи гармонию в редакторе.");
            Item("Редактор", Editor); return;
        }
        void Step(int d)
        {
            int k = slot + d;
            if (k < 0 || k >= changes.Length)
            {
                Jump(d);
                k = d > 0 ? 0 : changes.Length - 1;
            }
            paused = null;
            slot = k;
            phase = (double)Current.Beat / Beats;
            Refresh(); Explain();
        }
        Items.Children.Add(Split(Symbol("Назад", Prev, _ => Step(-1)), Row(Txt($"Такт {bar + 1} / {chart.Bars.Length}     ·     {chart.Key}     ·     {lesson.Numerals}             ", 14, Mint),
            Symbol("Вперёд", Next, _ => Step(1)))));
        if (Following != (bar, slot)) Items.Children.Add(Btn("Повторять переход", _ => RepeatTransition(), icon: RepeatIcon));
        Items.Children.Add(Picker(scale.Name, b => ModesMenu(b, true)));
        Items.Children.Add(Degrees(true));
        Hint(scale.Reason);
        var marks = Enumerable.Range(0, scale.Pitches.Length).Where(i => scale.Color[i]).ToArray();
        Hint(string.Join("  и  ", marks.Select(i => scale.Degrees[i] + " · " + scale.Labels[i])) + "    " + scale.Mode.Tip);
        if (lesson.Chord?.Quality == "5") Hint("В пауэр-аккорде нет терции. Сверяй выбор с риффом и басом.");
        var alt = lesson.Options.Where(m => m != scale && m.Pitches.Length == scale.Pitches.Length)
            .OrderBy(m => m.Pitches.Except(scale.Pitches).Count()).FirstOrDefault();
        if (alt != null)
        {
            var diff = alt.Pitches.Except(scale.Pitches).ToArray();
            if (diff.Length <= 1)
            {
                string label = diff.Length == 0 ? "Те же ноты" : "Сравнить   ·   " + scale.Labels[Array.IndexOf(scale.Pitches, scale.Pitches.Except(alt.Pitches).First())] + " → " + alt.Labels[Array.IndexOf(alt.Pitches, diff[0])];
                Items.Children.Add(Btn(label + "    " + alt.Name, _ => UseMode(alt, true), icon: Shuffle));
            }
        }
        if (chart.Source == JamSource.Band)
        {
            var x = scale.Labels[marks[0]]; var y = scale.Labels[marks[1]];
            string[] tips = [$"Оставь паузу после {x} и ответь {y} на слабой доле.",$"Сыграй {x} и {y} восьмыми, задержись на {scale.Labels[0]}.",
                $"Чередуй приглушённую тонику с акцентами на {x} и {y}.",$"Повторяй {lesson.Chord?.Tonic} на нижней струне. Вставь {x} на последней восьмой.",
                $"Возьми {x} на начало триоли и {y} на третий звук.",$"Возьми {y} на «и» и сразу заглуши струну.",
                $"Повтори короткий мотив, меняя в конце {x} и {y}.",$"Дай {y} прозвучать над аккордом. Добавь {x} на соседней струне.",
                $"Сыграй {x} тихо, протяни {y} с вибрато.",$"Подойди к {y} слайдом и оставь место клавишам."];
            Hint(JamChart.Genres[chart.Genre] + "   ·   " + tips[chart.Genre]);
        }
        foreach (var move in moves)
        {
            var b = Btn(move.Label, _ =>
            {
                Dismiss();
                traceBar = bar; traceSlot = slot; destination = Following;
                selectedMove = move;
                Neck.FocusNote = -1;
                DrawGuide();
                Notice(move.Label + "   ·   Esc для сброса");
            }, true);
            b.Content = Row(Txt(move.Label + "    ", 16, Mint), new StackPanel
            {
                Children ={Txt(move.Reason),
                Txt($"{move.String+1}-я струна   ·   "+(move.Fret==move.End?$"лад {move.Fret}":$"лады {move.Fret} → {move.End}"),12,Dim)}
            });
            b.Margin = new(0, 2, 0, 2); Items.Children.Add(b);
        }
        Items.Children.Add(Split(Btn("Упражнения", _ => LibraryMenu(3)), Btn("К грифу", _ => Dismiss(), true)));
    }
}
