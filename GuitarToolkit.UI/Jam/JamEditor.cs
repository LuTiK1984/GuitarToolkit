namespace GuitarToolkit.UI;

public partial class JamView
{
    void Editor()
    {
        Pause();
        Host.HarmonyInput.OpenJam(chart, bar, BeatsAt, (bars, sections) =>
        {
            Remember();
            Change(() =>
            {
                if (bars.Length != chart.Bars.Length)
                {
                    chart.First = 0; chart.Last = bars.Length - 1;
                }
                if (!chart.Bars.SequenceEqual(bars)) chart.Choices.Clear();
                chart.Bars = bars; chart.Sections = sections;
            }, true);
        });
    }
}
