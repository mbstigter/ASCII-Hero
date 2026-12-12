using System.Globalization;

namespace ASCII_Hero.Client.Game.World;

/// <summary>The gameplay countdown shared by a world and its sub-worlds for one run.</summary>
public sealed class WorldTimer
{
    public WorldTimer(int durationSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(durationSeconds, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(durationSeconds, 5999);
        DurationSeconds = durationSeconds;
        RemainingSeconds = durationSeconds;
    }

    public int DurationSeconds { get; }
    public double RemainingSeconds { get; private set; }
    public double ElapsedSeconds => DurationSeconds - RemainingSeconds;
    public bool IsExpired => RemainingSeconds == 0;

    public string DisplayTime
    {
        get
        {
            var seconds = (int)Math.Ceiling(RemainingSeconds);
            return string.Create(CultureInfo.InvariantCulture, $"{seconds / 60:00}:{seconds % 60:00}");
        }
    }

    public void Advance(double deltaSeconds)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds), deltaSeconds, "Elapsed time must be finite and non-negative.");
        }
        RemainingSeconds = Math.Max(0, RemainingSeconds - deltaSeconds);
    }
}
