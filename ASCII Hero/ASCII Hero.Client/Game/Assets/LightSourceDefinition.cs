namespace ASCII_Hero.Client.Game.Assets;

/// <summary>A toggleable item's world clip and resource consumed per second while lit.</summary>
public sealed record LightSourceDefinition(string WorldOnClip, double ConsumptionPerSecond)
{
    public static LightSourceDefinition? Parse(IniDocument settings, string assetName)
    {
        const string section = "Capability.Light";
        if (!settings.SectionNames.Contains(section, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }
        var clip = settings.TryGetValue(section, "WorldOnClip");
        if (string.IsNullOrWhiteSpace(clip))
        {
            throw new FormatException($"Sprite '{assetName}' [{section}] requires WorldOnClip.");
        }
        return new LightSourceDefinition(clip,
            ResourceDefinition.Positive(settings, assetName, section, "ConsumptionPerSecond"));
    }
}
