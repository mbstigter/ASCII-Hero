namespace ASCII_Hero.Client.Game.Assets;

/// <summary>Movement, pose, and carried-clip rules for an equipped sprite.</summary>
public sealed class EquipmentDefinition
{
    private static readonly HashSet<string> MovementNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Walk", "Crawl", "Jump", "Climb", "Hang", "Clamber", "Swim"
    };

    private static readonly string[] FacingNames = ["left", "right", "idle"];

    public required IReadOnlySet<string> AllowedMovement { get; init; }
    public required IReadOnlyDictionary<string, string> PoseReplacements { get; init; }
    public required IReadOnlySet<string> DrawInFrontPoses { get; init; }
    public required string CarriedClip { get; init; }
    public string? ActiveClip { get; init; }

    public string GetCarriedClipName(Facing facing, bool isActive, string? emptyClip)
    {
        var facingName = facing switch
        {
            Facing.Left => "left",
            Facing.Right => "right",
            _ => "idle"
        };
        var clipRoot = emptyClip is not null ? $"{CarriedClip}_{emptyClip}"
            : isActive && ActiveClip is not null ? ActiveClip
            : CarriedClip;
        return $"{clipRoot}_{facingName}";
    }

    public bool IsDrawnInFront(string resolvedPose) =>
        DrawInFrontPoses.Contains(resolvedPose)
        || PoseReplacements.Any(replacement =>
            DrawInFrontPoses.Contains(replacement.Key)
            && string.Equals(replacement.Value, resolvedPose, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<string> RequiredCarriedClipNames(string? emptyClip)
    {
        var clipRoots = new List<string> { CarriedClip };
        if (ActiveClip is not null)
        {
            clipRoots.Add(ActiveClip);
        }
        if (emptyClip is not null)
        {
            clipRoots.Add($"{CarriedClip}_{emptyClip}");
        }

        return clipRoots.Distinct(StringComparer.OrdinalIgnoreCase)
            .SelectMany(root => FacingNames.Select(facing => $"{root}_{facing}"));
    }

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

        string Required(string key) => settings.TryGetValue("Equipment", key) is { } value && !string.IsNullOrWhiteSpace(value)
            ? value : throw new FormatException($"Sprite '{assetName}' [Equipment] requires {key}.");

        var poses = new Dictionary<string, string>(settings.Section("Equipment.Poses"), StringComparer.OrdinalIgnoreCase);
        if (poses.Any(pair => (!MovementNames.Contains(pair.Key) && !string.Equals(pair.Key, "Shimmy", StringComparison.OrdinalIgnoreCase)) || string.IsNullOrWhiteSpace(pair.Value)))
        {
            throw new FormatException($"Sprite '{assetName}' [Equipment.Poses] must map known poses to nonempty player poses.");
        }

        var frontPoseText = settings.TryGetValue("Equipment", "DrawInFront");
        var frontPoses = new HashSet<string>((frontPoseText ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.OrdinalIgnoreCase);
        if (frontPoses.Any(name => !MovementNames.Contains(name) && !string.Equals(name, "Shimmy", StringComparison.OrdinalIgnoreCase)))
        {
            throw new FormatException($"Sprite '{assetName}' [Equipment] DrawInFront must list known player poses.");
        }

        var activeClip = settings.TryGetValue("Equipment", "ActiveClip");
        if (activeClip is not null && string.IsNullOrWhiteSpace(activeClip))
        {
            throw new FormatException($"Sprite '{assetName}' [Equipment] ActiveClip cannot be empty.");
        }

        return new EquipmentDefinition
        {
            AllowedMovement = movement,
            PoseReplacements = poses,
            DrawInFrontPoses = frontPoses,
            CarriedClip = Required("CarriedClip"),
            ActiveClip = activeClip
        };
    }
}
