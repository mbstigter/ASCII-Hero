using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Constants;

namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// The local hours at which dawn, day, dusk and night start, from <c>Global/Settings.ini</c>'s
/// optional <c>[TimeOfDay]</c> section (falling back to the <see cref="GameDefaults"/> hours).
/// Night runs past midnight until dawn. Used to pick a world's parallax time-of-day variant when
/// its <c>[Parallax] Clip</c> is <c>Auto</c>, for a world with all four variants or with only day
/// and night.
/// </summary>
public sealed class TimeOfDaySchedule
{
    /// <summary>The parts of the day in daily order, each followed by the next and night by dawn.</summary>
    public static readonly IReadOnlyList<string> Periods = ["Dawn", "Day", "Dusk", "Night"];

    private static readonly string[] Keys = ["DawnStart", "DayStart", "DuskStart", "NightStart"];

    private readonly int[] _startHours;

    private TimeOfDaySchedule(int[] startHours) => _startHours = startHours;

    /// <summary>
    /// Reads the four start hours. Each must be a whole hour from 0 to 23, and they must be in
    /// strictly ascending order dawn, day, dusk, night; otherwise this throws.
    /// </summary>
    public static TimeOfDaySchedule Parse(IniDocument globalSettings)
    {
        int[] defaults = [GameDefaults.DawnStartHour, GameDefaults.DayStartHour, GameDefaults.DuskStartHour, GameDefaults.NightStartHour];
        var startHours = new int[Keys.Length];
        for (var index = 0; index < Keys.Length; index++)
        {
            var text = globalSettings.TryGetValue("TimeOfDay", Keys[index]);
            startHours[index] = defaults[index];
            if (text is not null && (!IniValueParser.TryParseInt(text, out startHours[index]) || startHours[index] is < 0 or > 23))
            {
                throw new FormatException($"Global/Settings.ini [TimeOfDay] {Keys[index]} '{text}' must be a whole hour from 0 to 23.");
            }
        }

        foreach (var key in globalSettings.Section("TimeOfDay").Keys)
        {
            if (!Keys.Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                throw new FormatException($"Global/Settings.ini [TimeOfDay] has unknown key '{key}'; use {string.Join(", ", Keys)}.");
            }
        }

        for (var index = 1; index < startHours.Length; index++)
        {
            if (startHours[index] <= startHours[index - 1])
            {
                throw new FormatException(
                    $"Global/Settings.ini [TimeOfDay] start hours must be in ascending order {string.Join(" < ", Keys)}, but are {string.Join(", ", startHours)}.");
            }
        }

        return new TimeOfDaySchedule(startHours);
    }

    /// <summary>Returns <c>Dawn</c>, <c>Day</c>, <c>Dusk</c> or <c>Night</c> for a local hour (0-23).</summary>
    public string PeriodForHour(int hour) =>
        hour >= _startHours[3] || hour < _startHours[0] ? "Night"
        : hour >= _startHours[2] ? "Dusk"
        : hour >= _startHours[1] ? "Day"
        : "Dawn";

    /// <summary>
    /// Returns <c>Day</c> or <c>Night</c> for a local hour (0-23), for a world with only those two
    /// variants: day starts halfway through dawn and night halfway through dusk (rounded down to the
    /// whole hour), so each covers the same hours as its four-variant counterpart and half of the
    /// twilight on either side.
    /// </summary>
    public string DayOrNightForHour(int hour) =>
        hour >= (_startHours[0] + _startHours[1]) / 2 && hour < (_startHours[2] + _startHours[3]) / 2 ? "Day" : "Night";
}
