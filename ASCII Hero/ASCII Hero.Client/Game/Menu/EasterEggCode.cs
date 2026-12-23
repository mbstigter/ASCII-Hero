namespace ASCII_Hero.Client.Game.Menu;

/// <summary>Recognizes uppercase Easter egg names on fresh key presses.</summary>
public sealed class EasterEggCode
{
    private static readonly string[] Codes = ["AMIGA", "ATARI", "BREAKOUT"];
    private string _entered = string.Empty;

    public string? WorldName { get; private set; }

    public bool HandleKey(string key)
    {
        if (key is "Shift" or "CapsLock")
        {
            return false;
        }

        var candidate = _entered + key;
        if (key.Length != 1 || key[0] is < 'A' or > 'Z' || !Codes.Any(code => code.StartsWith(candidate, StringComparison.Ordinal)))
        {
            Reset();
            return false;
        }

        _entered = candidate;
        if (Codes.Contains(candidate, StringComparer.Ordinal))
        {
            WorldName = candidate switch
            {
                "AMIGA" => "_EasterEggs/Amiga",
                "ATARI" => "_EasterEggs/Atari",
                "BREAKOUT" => "_EasterEggs/Breakout",
                _ => throw new InvalidOperationException("Unknown Easter egg code.")
            };
            _entered = string.Empty;
        }
        return true;
    }

    public void Reset()
    {
        _entered = string.Empty;
        WorldName = null;
    }
}
