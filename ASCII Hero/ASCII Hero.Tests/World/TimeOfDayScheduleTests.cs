using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

/// <summary>
/// Global/Settings.ini's [TimeOfDay] start hours, which choose a parallax layer's dawn, day,
/// dusk or night variant.
/// </summary>
[TestClass]
public sealed class TimeOfDayScheduleTests
{
    private static TimeOfDaySchedule Parse(string section) =>
        TimeOfDaySchedule.Parse(IniDocument.Parse($"[TimeOfDay]\n{section}\n"));

    [TestMethod]
    [DataRow(0, "Night")]
    [DataRow(4, "Night")]
    [DataRow(5, "Dawn")]
    [DataRow(9, "Day")]
    [DataRow(13, "Dusk")]
    [DataRow(20, "Night")]
    [DataRow(23, "Night")]
    public void PeriodForHour_FollowsTheStartHours(int hour, string expectedPeriod)
    {
        var schedule = Parse("DawnStart = 5\nDayStart = 9\nDuskStart = 13\nNightStart = 20");

        Assert.AreEqual(expectedPeriod, schedule.PeriodForHour(hour));
    }

    [TestMethod]
    [DataRow(4, "Night")]
    [DataRow(6, "Night")]
    [DataRow(7, "Day")]
    [DataRow(15, "Day")]
    [DataRow(16, "Night")]
    [DataRow(23, "Night")]
    public void DayOrNightForHour_SwitchesHalfwayThroughDawnAndDusk(int hour, string expectedPeriod)
    {
        // Dawn 5-9 switches to day at 7; dusk 13-20 switches to night at 16 (16.5 rounded down).
        var schedule = Parse("DawnStart = 5\nDayStart = 9\nDuskStart = 13\nNightStart = 20");

        Assert.AreEqual(expectedPeriod, schedule.DayOrNightForHour(hour));
    }

    [TestMethod]
    public void MissingSection_UsesTheDefaultHours()
    {
        var schedule = TimeOfDaySchedule.Parse(IniDocument.Parse(string.Empty));

        Assert.AreEqual("Dawn", schedule.PeriodForHour(GameDefaults.DawnStartHour));
        Assert.AreEqual("Day", schedule.PeriodForHour(GameDefaults.DayStartHour));
        Assert.AreEqual("Dusk", schedule.PeriodForHour(GameDefaults.DuskStartHour));
        Assert.AreEqual("Night", schedule.PeriodForHour(GameDefaults.NightStartHour));
    }

    [TestMethod]
    [DataRow("DawnStart = 24", "DawnStart")]
    [DataRow("DayStart = morning", "DayStart")]
    [DataRow("DuskStart = 7", "ascending")]
    [DataRow("Noon = 12", "Noon")]
    public void InvalidSchedule_Throws(string section, string expectedInMessage)
    {
        var error = Assert.ThrowsExactly<FormatException>(() => Parse(section));

        Assert.Contains(expectedInMessage, error.Message);
    }
}
