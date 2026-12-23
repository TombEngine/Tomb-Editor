namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="WheelStepCollector"/>: a notch of a mouse is one step, and the small turns of a touchpad are one step once they are a notch.
/// </summary>
[TestClass]
public class WheelStepCollectorTests
{
    [TestMethod]
    [DataRow("120 120 -120", "1 1 -1", DisplayName = "One step per notch")]
    [DataRow("240 360 -240", "1 1 -1", DisplayName = "One step per event of a fast wheel")]
    [DataRow("240 60 60", "1 0 1", DisplayName = "A fast wheel leaves nothing behind")]
    [DataRow("50 50 50 50 50", "0 0 1 0 1", DisplayName = "The rest counts for the next step")]
    [DataRow("105 -15 -105 15 105", "0 0 -1 0 1", DisplayName = "The other direction drops the rest")]
    [DataRow("105 120 15", "0 1 1", DisplayName = "A notch is one step after a rest too")]
    public void TheTurnsOfTheWheel_BecomeSteps(string turns, string steps)
    {
        var collector = new WheelStepCollector();

        Assert.AreEqual(steps, string.Join(' ', turns.Split(' ').Select(turn => collector.Collect(int.Parse(turn)))));
    }
}
