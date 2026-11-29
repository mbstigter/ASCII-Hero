namespace ASCII_Hero.Client.Game.Assets;

public enum ResourceDisplay { Count, Percent, Amount }

/// <summary>Capacity and HUD presentation of a resource carried by an individual item.</summary>
public sealed record ResourceDefinition(double Capacity, ResourceDisplay Display, string? ResourceType = null, string? EmptyClip = null)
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
        var type = settings.TryGetValue("Resource", "ResourceType");
        var emptyClip = settings.TryGetValue("Resource", "EmptyClip");
        if ((type is not null && string.IsNullOrWhiteSpace(type)) || (emptyClip is not null && string.IsNullOrWhiteSpace(emptyClip)))
        {
            throw new FormatException($"Sprite '{assetName}' [Resource] ResourceType and EmptyClip cannot be empty.");
        }
        if (type is not null && emptyClip is null)
        {
            throw new FormatException($"Sprite '{assetName}' [Resource] ResourceType requires EmptyClip.");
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

/// <summary>Health restored per unit of resource consumed on use.</summary>
public sealed record HealingDefinition(double HealthPerResource)
{
    public static HealingDefinition? Parse(IniDocument settings, string assetName)
    {
        const string section = "Capability.Healing";
        if (!settings.SectionNames.Contains(section, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }
        return new HealingDefinition(ResourceDefinition.Positive(settings, assetName, section, "HealthPerResource"));
    }
}

/// <summary>Continuous upward thrust and resource consumed per second while active.</summary>
public sealed record ThrustDefinition(double Acceleration, double ConsumptionPerSecond)
{
    public static ThrustDefinition? Parse(IniDocument settings, string assetName)
    {
        const string section = "Capability.Thrust";
        if (!settings.SectionNames.Contains(section, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }
        return new ThrustDefinition(
            ResourceDefinition.Positive(settings, assetName, section, "Acceleration"),
            ResourceDefinition.Positive(settings, assetName, section, "ConsumptionPerSecond"));
    }
}
