namespace ASCII_Hero.Client.Game.Assets;

/// <summary>
/// The interface colors (Global/InterfaceColors.ini): CSS hex colors for menus, HUD, overlays and
/// message boxes. Separate from <see cref="ColorPalette"/>, which is for world and sprite assets.
/// Each color section (<c>[Green]</c>, <c>[Amber]</c>, ...) holds a Dark, Normal and Light tint;
/// <c>[Defaults] Foreground</c> names the section used for the whole interface (Green if unset), and
/// <c>[Defaults] Background</c> is the canvas color. Any value that is missing (or the
/// whole file) falls back to <see cref="Constants.RenderConstants.DefaultForegroundColor"/> for every
/// tint and <see cref="Constants.RenderConstants.DefaultBackgroundColor"/> for the background, so
/// the game is then simply green on black.
/// </summary>
public class InterfaceColors
{
    private readonly IniDocument _ini;
    private readonly List<string> _foregroundNames;

    private InterfaceColors(IniDocument ini, string? foregroundName = null)
    {
        _ini = ini;
        var defaultName = ini.TryGetValue("Defaults", "Foreground") ?? "Green";
        ForegroundName = foregroundName ?? defaultName;
        var names = ini.SectionNames.Where(name => !string.IsNullOrWhiteSpace(name)
            && !name.Equals("Defaults", StringComparison.OrdinalIgnoreCase)
            && (ini.TryGetValue(name, $"{name}Dark") is not null
                || ini.TryGetValue(name, $"{name}Normal") is not null
                || ini.TryGetValue(name, $"{name}Light") is not null)).ToList();
        if (!names.Contains(defaultName, StringComparer.OrdinalIgnoreCase))
        {
            names.Insert(0, defaultName);
        }
        _foregroundNames = names;
        Green = GetTints(ini, "Green");
        Amber = GetTints(ini, "Amber");
        Red = GetTints(ini, "Red");
        Blue = GetTints(ini, "Blue");
        White = GetTints(ini, "White");
        Interface = GetTints(ini, ForegroundName);
        Background = ini.TryGetValue("Defaults", "Background") ?? Constants.RenderConstants.DefaultBackgroundColor;
    }

    /// <summary>The selected interface color section.</summary>
    public string ForegroundName { get; }

    /// <summary>The selected interface color, initially from <c>[Defaults] Foreground</c>; also the fallback for uncolored world characters.</summary>
    public ColorTints Interface { get; }

    /// <summary>The color behind everything (<c>[Defaults] Background</c>), unless a world has its own backdrop.</summary>
    public string Background { get; }

    /// <summary>The World Complete box.</summary>
    public ColorTints Green { get; }

    /// <summary>The exit confirmation box.</summary>
    public ColorTints Amber { get; }

    /// <summary>The Game Over box.</summary>
    public ColorTints Red { get; }

    /// <summary>The Time's Up box; also available as the interface color.</summary>
    public ColorTints Blue { get; }

    /// <summary>Available as the interface color.</summary>
    public ColorTints White { get; }

    /// <summary>Colors used when no InterfaceColors.ini is available: green on black.</summary>
    public static InterfaceColors Fallback { get; } = new(IniDocument.Parse(string.Empty));

    public static async Task<InterfaceColors> LoadAsync(IAssetFileProvider fileProvider)
    {
        var content = await fileProvider.TryReadTextAsync($"{AssetPathResolver.GlobalRoot}/InterfaceColors.ini");
        return content is null ? Fallback : new InterfaceColors(IniDocument.Parse(content));
    }

    /// <summary>Selects a configured color by name, or returns null if it is unavailable.</summary>
    public InterfaceColors? FindForeground(string name)
    {
        var match = _foregroundNames.FirstOrDefault(candidate => string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase));
        return match is null ? null : new InterfaceColors(_ini, match);
    }

    /// <summary>Selects the previous or next configured interface color, wrapping at either end.</summary>
    public InterfaceColors CycleForeground(int direction)
    {
        if (direction is not (-1 or 1))
        {
            throw new ArgumentOutOfRangeException(nameof(direction));
        }
        var index = 0;
        while (!string.Equals(_foregroundNames[index], ForegroundName, StringComparison.OrdinalIgnoreCase))
        {
            index++;
        }
        return new InterfaceColors(_ini, _foregroundNames[(index + direction + _foregroundNames.Count) % _foregroundNames.Count]);
    }

    private static ColorTints GetTints(IniDocument ini, string name) =>
        new(Get(ini, name, $"{name}Dark"), Get(ini, name, $"{name}Normal"), Get(ini, name, $"{name}Light"));

    private static string Get(IniDocument ini, string section, string key) =>
        ini.TryGetValue(section, key) ?? Constants.RenderConstants.DefaultForegroundColor;
}
