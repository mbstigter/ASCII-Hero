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
    public required string InactiveClip { get; init; }
    public string? ActiveClip { get; init; }
    public string? EmptyCarriedClip { get; init; }
    public string? PlayerArtwork { get; init; }

    public string GetCarriedClipName(Facing facing, bool isActive, string? emptyClip)
    {
        var state = emptyClip is not null ? EmptyCarriedClip ?? emptyClip
            : isActive && ActiveClip is not null ? ActiveClip
            : InactiveClip;
        return CarriedClipName(state, GetFacingName(facing));
    }

    internal static string GetFacingName(Facing facing) => facing switch
    {
        Facing.Left => "left",
        Facing.Right => "right",
        _ => "idle"
    };

    private static string CarriedClipName(string state, string facing) => $"{state}_carried_{facing}";

    public bool IsDrawnInFront(string resolvedPose) =>
        DrawInFrontPoses.Contains(resolvedPose)
        || PoseReplacements.Any(replacement =>
            DrawInFrontPoses.Contains(replacement.Key)
            && string.Equals(replacement.Value, resolvedPose, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<string> RequiredCarriedClipNames(string? emptyClip)
    {
        var states = new List<string> { InactiveClip };
        if (ActiveClip is not null)
        {
            states.Add(ActiveClip);
        }
        if (emptyClip is not null)
        {
            states.Add(EmptyCarriedClip ?? emptyClip);
        }

        return states.Distinct(StringComparer.OrdinalIgnoreCase)
            .SelectMany(state => FacingNames.Select(facing => CarriedClipName(state, facing)));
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
        var emptyCarriedClip = settings.TryGetValue("Equipment", "EmptyCarriedClip");
        if (emptyCarriedClip is not null && string.IsNullOrWhiteSpace(emptyCarriedClip))
        {
            throw new FormatException($"Sprite '{assetName}' [Equipment] EmptyCarriedClip cannot be empty.");
        }

        var playerArtwork = settings.TryGetValue("Equipment", "PlayerArtwork");
        if (playerArtwork is not null && (string.IsNullOrWhiteSpace(playerArtwork)
            || playerArtwork.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '_')))
        {
            throw new FormatException($"Sprite '{assetName}' [Equipment] PlayerArtwork must be a nonempty artwork family name (letters, digits or underscores).");
        }

        return new EquipmentDefinition
        {
            AllowedMovement = movement,
            PlayerArtwork = playerArtwork?.ToLowerInvariant(),
            PoseReplacements = poses,
            DrawInFrontPoses = frontPoses,
            InactiveClip = Required("InactiveClip"),
            ActiveClip = activeClip,
            EmptyCarriedClip = emptyCarriedClip
        };
    }
}
