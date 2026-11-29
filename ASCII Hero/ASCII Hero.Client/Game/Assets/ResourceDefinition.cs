namespace ASCII_Hero.Client.Game.Assets;

public enum ResourceDisplay { Count, Percent, Amount }

/// <summary>Capacity and HUD presentation of a resource carried by an individual item.</summary>
public sealed record ResourceDefinition(double Capacity, ResourceDisplay Display, string? Type = null, string? EmptyClip = null)
{
    public static ResourceDefinition? Parse(IniDocument settings, string assetName)
    {
        if (!settings.SectionNames.Contains("Resource", StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }
        var text = settings.TryGetValue("Resource", "Display");
        if (text is not null && !Enum.GetNames<ResourceDisplay>().Contains(text, StringComparer.OrdinalIgnoreCase))
        {
            throw new FormatException($"Sprite '{assetName}' [Resource] Display must be Count, Percent or Amount.");
        }
        var display = text is null ? ResourceDisplay.Count : Enum.Parse<ResourceDisplay>(text, true);
        var type = settings.TryGetValue("Resource", "Type");
        var emptyClip = settings.TryGetValue("Resource", "EmptyClip");
        if ((type is not null && string.IsNullOrWhiteSpace(type)) || (emptyClip is not null && string.IsNullOrWhiteSpace(emptyClip)))
        {
            throw new FormatException($"Sprite '{assetName}' [Resource] Type and EmptyClip cannot be empty.");
        }
        if (type is not null && emptyClip is null)
        {
            throw new FormatException($"Sprite '{assetName}' [Resource] Type requires EmptyClip.");
        }
        return new ResourceDefinition(Positive(settings, assetName, "Resource", "Capacity"), display, type, emptyClip);
    }

    internal static double Positive(IniDocument settings, string assetName, string section, string key)
    {
        var text = settings.TryGetValue(section, key);
        if (!IniValueParser.TryParseDouble(text, out var value) || !double.IsFinite(value) || value <= 0)
        {
            throw new FormatException($"Sprite '{assetName}' [{section}] {key} must be a positive finite number.");
        }
        return value;
    }
}

/// <summary>Continuous upward thrust and resource consumed per second while active.</summary>
public sealed record ThrustDefinition(double Acceleration, double ConsumptionPerSecond)
{
    public static ThrustDefinition? Parse(IniDocument settings, string assetName)
    {
        if (!settings.SectionNames.Contains("Thrust", StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }
        return new ThrustDefinition(
            ResourceDefinition.Positive(settings, assetName, "Thrust", "Acceleration"),
            ResourceDefinition.Positive(settings, assetName, "Thrust", "ConsumptionPerSecond"));
    }
}
