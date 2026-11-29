namespace ASCII_Hero.Client.Game.Assets;

/// <summary>Where equipment sits relative to the player's top-left corner for one pose and facing, and whether it is drawn in front of the player.</summary>
public readonly record struct EquipmentAttachment(int X, int Y, bool InFront);

/// <summary>Movement and player-pose rules for an equipped sprite.</summary>
public sealed class EquipmentDefinition
{
    private static readonly HashSet<string> MovementNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Walk", "Crawl", "Jump", "Climb", "Hang", "Clamber", "Swim"
    };

    public required IReadOnlySet<string> AllowedMovement { get; init; }
    public required IReadOnlyDictionary<string, string> PoseReplacements { get; init; }
    public required IReadOnlyDictionary<string, EquipmentAttachment> AttachmentOffsets { get; init; }
    public required string WornClip { get; init; }
    public string? ActiveClip { get; init; }

    public static EquipmentDefinition? Parse(IniDocument settings, string assetName)
    {
        var section = settings.Section("Equipment");
        if (section.Count == 0)
        {
            return null;
        }

        var movementText = settings.TryGetValue("Equipment", "AllowedMovement");
        var movement = new HashSet<string>((movementText ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.OrdinalIgnoreCase);
        if (movement.Count == 0 || movement.Any(name => !MovementNames.Contains(name)))
        {
            throw new FormatException($"Sprite '{assetName}' [Equipment] AllowedMovement must list known movement names.");
        }

        string Required(string key) => settings.TryGetValue("Equipment", key) is { Length: > 0 } value
            ? value : throw new FormatException($"Sprite '{assetName}' [Equipment] requires {key}.");

        var poses = new Dictionary<string, string>(settings.Section("Equipment.Poses"), StringComparer.OrdinalIgnoreCase);
        if (poses.Any(pair => (!MovementNames.Contains(pair.Key) && !string.Equals(pair.Key, "Shimmy", StringComparison.OrdinalIgnoreCase)) || string.IsNullOrWhiteSpace(pair.Value)))
        {
            throw new FormatException($"Sprite '{assetName}' [Equipment.Poses] must map known poses to nonempty player poses.");
        }

        var offsets = new Dictionary<string, EquipmentAttachment>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in settings.Section("Equipment.Offsets"))
        {
            var parts = value.Split(',', StringSplitOptions.TrimEntries);
            var layerText = parts.Length == 3 ? parts[2] : null;
            var layerValid = layerText is null
                || layerText.Equals("Front", StringComparison.OrdinalIgnoreCase)
                || layerText.Equals("Behind", StringComparison.OrdinalIgnoreCase);
            if (parts.Length is < 2 or > 3 || !layerValid
                || !IniValueParser.TryParseInt(parts[0], out var x) || !IniValueParser.TryParseInt(parts[1], out var y))
            {
                throw new FormatException($"Sprite '{assetName}' [Equipment.Offsets] {key} must be two integer offsets, optionally followed by Front or Behind.");
            }
            offsets.Add(key, new EquipmentAttachment(x, y, layerText?.Equals("Front", StringComparison.OrdinalIgnoreCase) == true));
        }
        if (offsets.Count == 0)
        {
            throw new FormatException($"Sprite '{assetName}' requires [Equipment.Offsets].");
        }

        return new EquipmentDefinition
        {
            AllowedMovement = movement,
            PoseReplacements = poses,
            AttachmentOffsets = offsets,
            WornClip = Required("WornClip"),
            ActiveClip = settings.TryGetValue("Equipment", "ActiveClip")
        };
    }
}
