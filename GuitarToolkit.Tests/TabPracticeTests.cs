using GuitarToolkit.Core.Models;
using Xunit;

namespace GuitarToolkit.Tests;

public class TabPracticeTests
{
    [Fact]
    public void SpeedStopsExactlyAtTarget()
    {
        var p = new TabPractice();
        p.Start(PracticeMode.Accelerate, 2, 7, 100);
        var speed = 90;
        foreach (int expected in new[] { 90, 97, 97, 100, 100 })
            Assert.Equal(expected, speed = p.Complete(speed));
        Assert.Equal(PracticeMode.Off, p.Mode);
    }

    [Fact]
    public void AlternationRestoresPartWhenStopped()
    {
        var p = new TabPractice();
        p.Start(PracticeMode.Alternate, 2, 0, 0);
        foreach (bool expected in new[] { false, true, true, false, false, true })
        {
            Assert.Equal(80, p.Complete(80));
            Assert.Equal(expected, p.MyTurn);
        }
        p.Stop();
        Assert.False(p.MyTurn);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(3839, 0)]
    [InlineData(3840, 1)]
    [InlineData(6720, 2)]
    [InlineData(100000, 2)]
    public void LocatesUnequalMeasures(double tick, int index) =>
        Assert.Equal(index, TabPractice.Locate([0, 3840, 6720], tick));
}
