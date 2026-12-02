using System.Globalization;

namespace ASCII_Hero.Client.Game.World;

/// <summary>RGB color resolved from a world palette for emitted sprite light.</summary>
public readonly record struct LightColor(byte Red, byte Green, byte Blue)
{
    public static bool TryParse(string value, out LightColor color)
    {
        color = default;
        if (value.Length == 4 && value[0] == '#')
        {
            value = $"#{value[1]}{value[1]}{value[2]}{value[2]}{value[3]}{value[3]}";
        }
        if (value.Length != 7 || value[0] != '#' ||
            !uint.TryParse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
        {
            return false;
        }
        color = new LightColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return true;
    }
}
