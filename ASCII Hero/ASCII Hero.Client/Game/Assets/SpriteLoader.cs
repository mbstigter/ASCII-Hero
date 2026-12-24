namespace ASCII_Hero.Client.Game.Assets;

/// <summary>
/// Loads a sprite asset's settings and artwork/light layers using the
/// Global/World fallback rule (via <see cref="AssetPathResolver"/>) and layer parsing/padding
/// rules (via <see cref="AssetTextReader"/>). All sprites share layer loading;
/// the explicit player entry point also supplies movement and equipment artwork conventions.
/// </summary>
public class SpriteLoader(IAssetFileProvider fileProvider)
{
    /// <summary>
    /// Loads requested clips plus declared poses, capability clips and carried equipment families.
    /// Equipment world clips also discover optional idle/left/right variants by their characters files.
    /// </summary>
    public Task<SpriteAsset> LoadAsync(string assetName, IReadOnlyList<string> clipNames, string? worldName) =>
        LoadCoreAsync(assetName, clipNames, worldName, playerArtworkFolders: null);

    /// <summary>Loads canonical player poses and optional equipment artwork before gameplay starts.</summary>
    public Task<SpriteAsset> LoadPlayerAsync(string assetName, IReadOnlyList<string> clipNames, string? worldName,
        IReadOnlyDictionary<string, string>? playerArtworkFolders = null) =>
        LoadCoreAsync(assetName, clipNames, worldName, playerArtworkFolders ?? new Dictionary<string, string>());

    private static readonly (string Pose, string Prefix, string Folder, Facing[] Facings)[] PlayerPoses =
    [
        ("Walk", "walk", "Walk", [Facing.Idle, Facing.Left, Facing.Right]),
        ("Crawl", "crawl", "Crawl", [Facing.Idle, Facing.Left, Facing.Right]),
        ("Jump", "jump", "Jump", [Facing.Idle, Facing.Left, Facing.Right]),
        ("Climb", "climb", "Climb", [Facing.Idle, Facing.Up, Facing.Down]),
        ("Hang", "hang", "Hang", [Facing.Idle, Facing.Left, Facing.Right]),
        ("Clamber", "clamber", "Clamber", [Facing.Idle, Facing.Left, Facing.Right]),
        ("Swim", "swim", "Swim", [Facing.Idle, Facing.Left, Facing.Right, Facing.Up, Facing.Down]),
        ("Shimmy", "climb_shimmy", "Climb", [Facing.Idle, Facing.Up, Facing.Down]),
    ];

    private async Task<SpriteAsset> LoadCoreAsync(string assetName, IReadOnlyList<string> clipNames, string? worldName,
        IReadOnlyDictionary<string, string>? playerArtworkFolders)
    {
        var folder = await AssetPathResolver.ResolveSpriteFolderAsync(fileProvider, assetName, worldName);
        var settingsContent = await fileProvider.TryReadTextAsync($"{folder}/{AssetPathResolver.GetFileStem(assetName)}_settings.ini");
        var settings = IniDocument.Parse(settingsContent ?? string.Empty);
        var smoothingFacings = ParseSmoothingFacings(settings, assetName);

        var emptyChar = IniValueParser.ParseEmptyChar(settings.TryGetValue("Layout", "EmptyChar"));
        var materialChar = IniValueParser.ParseOptionalChar(settings.TryGetValue("Layout", "MaterialChar"));
        var tileAxis = ParseTileAxis(settings.TryGetValue("Layout", "TileAxis"));
        var lightOffsetX = ParseLightOffset(settings, assetName, "OffsetX");
        var lightOffsetY = ParseLightOffset(settings, assetName, "OffsetY");
        var lightOriginX = ParseLightOrigin(settings, assetName, "OriginX");
        var lightOriginY = ParseLightOrigin(settings, assetName, "OriginY");
        var lightStart = ParseSectionLength(settings, assetName, "Light", "StartLength");
        var lightEnd = ParseSectionLength(settings, assetName, "Light", "EndLength");
        var defaultForeColor = IniValueParser.ParseColorCode(settings.TryGetValue("Colors", "DefaultForegroundColor"));
        var defaultBackColor = IniValueParser.ParseBackColorCode(settings.TryGetValue("Colors", "DefaultBackgroundColor"));
        var defaultMaterial = settings.TryGetValue("Physics", "DefaultMaterial");
        var defaultFrameDurationSeconds = ParseFrameDurationSeconds(settings.TryGetValue("Animation", "FrameDurationSeconds"));
        var defaultCellsPerFrame = ParseCellsPerFrame(settings.TryGetValue("Animation", "CellsPerFrame"));
        var defaultAnimationMode = ParseAnimationMode(settings.TryGetValue("Animation", "Mode"));
        var defaultDefaultFrame = ParseDefaultFrame(settings.TryGetValue("Animation", "DefaultFrame"));
        var defaultReverse = ParseOptionalBoolean(settings.TryGetValue("Animation", "Reverse"), assetName, "Animation", "Reverse") ?? false;
        var (poses, defaultPose) = ParsePoses(assetName, settings.Section("Poses"));
        var clipFolders = ParseClipFolders(settings.Section("ClipFolders"));
        var equipment = EquipmentDefinition.Parse(settings, assetName);
        var resource = ResourceDefinition.Parse(settings, assetName);
        var healing = HealingDefinition.Parse(settings, assetName);
        var thrust = ThrustDefinition.Parse(settings, assetName);
        var lightSource = LightSourceDefinition.Parse(settings, assetName);
        if (equipment?.EmptyCarriedClip is not null && resource?.EmptyClip is null)
        {
            throw new FormatException($"Sprite '{assetName}' [Equipment] EmptyCarriedClip requires [Resource] with EmptyClip.");
        }
        if (lightSource is not null && (equipment?.ActiveClip is null || resource?.EmptyClip is null))
        {
            throw new FormatException($"Sprite '{assetName}' [Capability.Light] requires [Resource] with EmptyClip and [Equipment] with ActiveClip.");
        }
        if (lightSource is not null && (healing is not null || thrust is not null))
        {
            throw new FormatException($"Sprite '{assetName}' [Capability.Light] cannot combine with healing or thrust.");
        }
        if (healing is not null && resource is null)
        {
            throw new FormatException($"Sprite '{assetName}' [Capability.Healing] requires [Resource].");
        }
        if (thrust is not null && (equipment is null || resource is null))
        {
            throw new FormatException($"Sprite '{assetName}' [Capability.Thrust] requires [Resource] and [Equipment].");
        }
        if (healing is not null && thrust is not null)
        {
            throw new FormatException($"Sprite '{assetName}' cannot combine [Capability.Healing] and [Capability.Thrust].");
        }

        var allClipNames = new List<string>(clipNames);
        var requiredPlayerArtwork = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (playerArtworkFolders is not null)
        {
            foreach (var powerUpClip in new[] { "invincibility", "speedboost", "highjump" })
            {
                if (settings.Section($"Animation.{powerUpClip}").Count > 0)
                {
                    allClipNames.Add(powerUpClip);
                }
            }
            if (poses is null)
            {
                foreach (var (_, prefix, poseFolder, _) in PlayerPoses)
                {
                    clipFolders.TryAdd(prefix == "climb_shimmy" ? "climb" : prefix, poseFolder);
                }
                var discoveredPoses = new Dictionary<string, PoseDefinition>(StringComparer.OrdinalIgnoreCase);
                foreach (var (pose, prefix, _, facings) in PlayerPoses)
                {
                    if (pose == "Shimmy")
                    {
                        var found = false;
                        foreach (var facing in facings)
                        {
                            var candidate = $"{prefix}_{facing.ToString().ToLowerInvariant()}";
                            found |= await fileProvider.TryReadTextAsync($"{ResolveClipFolder(folder, candidate, clipFolders)}/{AssetPathResolver.GetFileStem(assetName)}_{candidate}_characters.txt") is not null;
                        }
                        if (!found)
                        {
                            continue;
                        }
                    }
                    discoveredPoses[pose] = new PoseDefinition
                    {
                        IdleClip = $"{prefix}_idle",
                        DirectionalClips = facings.Where(facing => facing != Facing.Idle).ToDictionary(
                            facing => facing, facing => $"{prefix}_{facing.ToString().ToLowerInvariant()}"),
                    };
                }
                poses = discoveredPoses;
                defaultPose = "Walk";
            }
            var missingPoses = World.Player2D.RequiredPoses.Where(pose => !poses.ContainsKey(pose)).ToArray();
            if (missingPoses.Length > 0)
            {
                throw new InvalidDataException($"Player sprite '{assetName}' is missing required pose(s): {string.Join(", ", missingPoses)}.");
            }
            foreach (var (family, artworkFolder) in playerArtworkFolders)
            {
                clipFolders.TryAdd(family, artworkFolder);
                var candidates = PlayerPoses.SelectMany(pose => Enum.GetValues<Facing>()
                    .Select(facing => $"{family}_{pose.Prefix}_{facing.ToString().ToLowerInvariant()}")).ToArray();
                foreach (var candidate in candidates)
                {
                    if (ResolveClipFolder(folder, candidate, clipFolders) == folder)
                    {
                        clipFolders.TryAdd(candidate, clipFolders[family]);
                    }
                }
                var available = await Task.WhenAll(candidates.Select(async candidate => (Name: candidate,
                    Exists: await fileProvider.TryReadTextAsync($"{ResolveClipFolder(folder, candidate, clipFolders)}/{AssetPathResolver.GetFileStem(assetName)}_{candidate}_characters.txt") is not null)));
                foreach (var (name, _) in available.Where(candidate => candidate.Exists))
                {
                    allClipNames.Add(name);
                    requiredPlayerArtwork.Add(name);
                }
            }
        }
        if (lightSource is not null)
        {
            allClipNames.Add(lightSource.WorldOnClip);
        }
        if (resource?.EmptyClip is { } emptyClip)
        {
            allClipNames.Add(emptyClip);
        }
        if (equipment is not null)
        {
            foreach (var baseClip in allClipNames.Where(name => !name.Equals("icon", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray())
            {
                foreach (var facing in new[] { "idle", "left", "right" })
                {
                    var variant = $"{baseClip}_{facing}";
                    var variantFolder = ResolveClipFolder(folder, variant, clipFolders);
                    if (await fileProvider.TryReadTextAsync($"{variantFolder}/{AssetPathResolver.GetFileStem(assetName)}_{variant}_characters.txt") is not null)
                    {
                        allClipNames.Add(variant);
                    }
                }
            }
            allClipNames.AddRange(equipment.RequiredCarriedClipNames(resource?.EmptyClip));
        }
        if (poses is not null)
        {
            foreach (var poseDef in poses.Values)
            {
                allClipNames.Add(poseDef.IdleClip);
                allClipNames.AddRange(poseDef.DirectionalClips.Values);
                if (playerArtworkFolders is not null)
                {
                    requiredPlayerArtwork.Add(poseDef.IdleClip);
                    requiredPlayerArtwork.UnionWith(poseDef.DirectionalClips.Values);
                }
            }
        }

        var distinctClipNames = allClipNames.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var clips = new Dictionary<string, SpriteClip>(StringComparer.OrdinalIgnoreCase);
        foreach (var clipName in distinctClipNames)
        {
            // Per-clip [Animation.{clipName}] overrides fall back to the asset-wide [Animation]
            // section for any key it doesn't itself set.
            var clipAnimationSection = settings.Section($"Animation.{clipName}");
            var frameDurationSeconds = clipAnimationSection.TryGetValue("FrameDurationSeconds", out var clipDurationText)
                ? ParseFrameDurationSeconds(clipDurationText)
                : defaultFrameDurationSeconds;
            var cellsPerFrame = clipAnimationSection.TryGetValue("CellsPerFrame", out var clipCellsPerFrameText)
                ? ParseCellsPerFrame(clipCellsPerFrameText)
                : defaultCellsPerFrame;
            var animationMode = clipAnimationSection.TryGetValue("Mode", out var clipModeText)
                ? ParseAnimationMode(clipModeText)
                : defaultAnimationMode;
            var clipDefaultFrame = clipAnimationSection.TryGetValue("DefaultFrame", out var clipDefaultFrameText)
                ? ParseDefaultFrame(clipDefaultFrameText)
                : defaultDefaultFrame;
            var reverse = ParseOptionalBoolean(clipAnimationSection.GetValueOrDefault("Reverse"), assetName, $"Animation.{clipName}", "Reverse") ?? defaultReverse;
            var effectDurationSeconds = clipAnimationSection.TryGetValue("EffectDurationSeconds", out var effectDurationText)
                ? ParseFrameDurationSeconds(effectDurationText)
                : null;
            var effectSettings = new SpriteClip
            {
                Name = clipName,
                Frames = [],
                Reverse = reverse,
                CellsPerFrame = cellsPerFrame,
                VerticalSmoothing = FacingSuffix(clipName) is { } facing && smoothingFacings.Contains(facing),
                LightOffsetX = ParseClipLightOffset(settings, assetName, clipName, "OffsetX"),
                LightOffsetY = ParseClipLightOffset(settings, assetName, clipName, "OffsetY"),
                LightOriginX = ParseLightOrigin(settings, assetName, "OriginX", $"Light.{clipName}"),
                LightOriginY = ParseLightOrigin(settings, assetName, "OriginY", $"Light.{clipName}"),
                EffectOffsetX = IniValueParser.TryParseInt(clipAnimationSection.GetValueOrDefault("OffsetX"), out var offsetX) ? offsetX : 0,
                EffectOffsetY = IniValueParser.TryParseInt(clipAnimationSection.GetValueOrDefault("OffsetY"), out var offsetY) ? offsetY : 0,
                TintColor = ParseTintColor(clipAnimationSection, "TintColor", assetName, clipName),
                TintAlternateColor = ParseTintColor(clipAnimationSection, "TintAlternateColor", assetName, clipName),
                TintThirdColor = ParseTintColor(clipAnimationSection, "TintThirdColor", assetName, clipName),
                TintBlinkSeconds = clipAnimationSection.TryGetValue("TintBlinkSeconds", out var tintBlinkText)
                    ? ParseFrameDurationSeconds(tintBlinkText)
                    : null,
            };
            if (clipAnimationSection.ContainsKey("TintBlinkSeconds") &&
                (effectSettings.TintBlinkSeconds is not > 0 || !double.IsFinite(effectSettings.TintBlinkSeconds.Value)))
            {
                throw new FormatException($"Sprite '{assetName}' [Animation.{clipName}] TintBlinkSeconds must be positive and finite.");
            }
            if (effectSettings.TintThirdColor is not null &&
                (effectSettings.TintColor is null || effectSettings.TintAlternateColor is null || effectSettings.TintBlinkSeconds is null))
            {
                throw new FormatException($"Sprite '{assetName}' [Animation.{clipName}] TintThirdColor requires three tint colors and a positive finite TintBlinkSeconds.");
            }
            if (effectSettings.TintAlternateColor is not null &&
                (effectSettings.TintColor is null || effectSettings.TintBlinkSeconds is null))
            {
                throw new FormatException($"Sprite '{assetName}' [Animation.{clipName}] TintAlternateColor requires TintColor and a positive finite TintBlinkSeconds.");
            }
            // Per-clip [Layout.{clipName}]
            var clipTileAxis = settings.Section($"Layout.{clipName}").TryGetValue("TileAxis", out var clipTileAxisText)
                ? ParseTileAxis(clipTileAxisText)
                : tileAxis;
            var start = ParseSectionLength(settings, assetName, $"Layout.{clipName}", "StartLength")
                ?? ParseSectionLength(settings, assetName, "Layout", "StartLength");
            var end = ParseSectionLength(settings, assetName, $"Layout.{clipName}", "EndLength")
                ?? ParseSectionLength(settings, assetName, "Layout", "EndLength");
            var sections = start is not null || end is not null
                ? new SpriteSectionLayout(start ?? 0, end ?? 0, lightStart, lightEnd)
                : null;
            if (sections is not null && clipTileAxis is not (TileAxis.Horizontal or TileAxis.Vertical))
            {
                throw new FormatException($"Sprite '{assetName}/{clipName}' section lengths require a horizontal or vertical TileAxis.");
            }
            if (sections is null && (lightStart is not null || lightEnd is not null))
            {
                throw new FormatException($"Sprite '{assetName}/{clipName}' light section lengths require artwork section lengths.");
            }

            var clipFolder = ResolveClipFolder(folder, clipName, clipFolders);
            var clipMaterial = settings.TryGetValue($"Physics.{clipName}", "DefaultMaterial");
            if (clipMaterial is not null && string.IsNullOrWhiteSpace(clipMaterial))
            {
                throw new FormatException($"Sprite '{assetName}' [Physics.{clipName}] DefaultMaterial cannot be empty.");
            }

            clips[clipName] = await LoadClipAsync(
                clipFolder, assetName, clipName, emptyChar,
                frameDurationSeconds, animationMode, clipDefaultFrame, effectDurationSeconds, clipTileAxis, sections, effectSettings, clipMaterial,
                requireCharacters: requiredPlayerArtwork.Contains(clipName));
            if (sections is not null)
            {
                foreach (var frame in clips[clipName].Frames)
                {
                    try
                    {
                        SpriteFrameTiler.Tile(frame, clipTileAxis, 0, sections,
                            effectSettings.LightOffsetX ?? lightOffsetX, effectSettings.LightOffsetY ?? lightOffsetY);
                    }
                    catch (FormatException error)
                    {
                        throw new FormatException($"Sprite '{assetName}/{clipName}': {error.Message}", error);
                    }
                }
            }
        }

        return new SpriteAsset
        {
            Name = assetName,
            EmptyChar = emptyChar,
            MaterialChar = materialChar,
            Clips = clips,
            Equipment = equipment,
            Resource = resource,
            Healing = healing,
            Thrust = thrust,
            LightSource = lightSource,
            LightOffsetX = lightOffsetX,
            LightOffsetY = lightOffsetY,
            LightOriginX = lightOriginX,
            LightOriginY = lightOriginY,
            Poses = poses,
            DefaultPose = defaultPose,
            PoseSounds = new Dictionary<string, string>(
                settings.Section("Sounds").Where(entry => !string.IsNullOrWhiteSpace(entry.Value)),
                StringComparer.OrdinalIgnoreCase),
            DefaultForeColor = defaultForeColor,
            DefaultBackColor = defaultBackColor,
            DefaultMaterial = defaultMaterial,
        };
    }

    private static char? ParseTintColor(IReadOnlyDictionary<string, string> section, string key, string assetName, string clipName)
    {
        if (!section.TryGetValue(key, out var value))
        {
            return null;
        }
        value = value.Trim();
        if (value.Equals("Normal", StringComparison.OrdinalIgnoreCase))
        {
            return SpriteClip.NormalTintColor;
        }
        if (value.Length == 1 && value[0] != SpriteClip.NormalTintColor)
        {
            return value[0];
        }
        throw new FormatException($"Sprite '{assetName}' [Animation.{clipName}] {key} must be a palette color code or Normal, not '{value}'.");
    }

    private static bool? ParseOptionalBoolean(string? text, string assetName, string section, string key)
    {
        if (text is null)
        {
            return null;
        }
        return bool.TryParse(text, out var value)
            ? value
            : throw new FormatException($"Sprite '{assetName}' [{section}] {key} must be true or false, not '{text}'.");
    }

    private static HashSet<Facing> ParseSmoothingFacings(IniDocument settings, string assetName)
    {
        foreach (var section in settings.SectionNames)
        {
            if (section.StartsWith("Light.", StringComparison.OrdinalIgnoreCase) &&
                settings.Section(section).ContainsKey("VerticalSmoothing"))
            {
                throw new FormatException($"Sprite '{assetName}' [{section}] VerticalSmoothing is not supported; use the [Light] facing list.");
            }
        }

        var facings = new HashSet<Facing>();
        var text = settings.TryGetValue("Light", "VerticalSmoothing");
        if (string.IsNullOrWhiteSpace(text))
        {
            return facings;
        }
        foreach (var part in text.Split(','))
        {
            var name = part.Trim();
            var match = Enum.GetNames<Facing>().FirstOrDefault(candidate => candidate.Equals(name, StringComparison.OrdinalIgnoreCase))
                ?? throw new FormatException($"Sprite '{assetName}' [Light] VerticalSmoothing must be a comma-separated list of Idle, Left, Right, Up or Down, not '{text}'.");
            facings.Add(Enum.Parse<Facing>(match));
        }
        return facings;
    }

    private static int? ParseSectionLength(IniDocument settings, string assetName, string section, string key)
    {
        var text = settings.TryGetValue(section, key);
        if (text is null)
        {
            return null;
        }
        return IniValueParser.TryParseInt(text, out var value) && value >= 0
            ? value
            : throw new FormatException($"Sprite '{assetName}' [{section}] {key} must be a non-negative whole number, not '{text}'.");
    }

    private static int ParseLightOffset(IniDocument settings, string assetName, string key)
    {
        var text = settings.TryGetValue("Light", key);
        if (text is null)
        {
            return 0;
        }
        return IniValueParser.TryParseInt(text, out var offset)
            ? offset
            : throw new FormatException($"Sprite '{assetName}' [Light] {key} must be a whole number, not '{text}'.");
    }

    private static int? ParseClipLightOffset(IniDocument settings, string assetName, string clipName, string key)
    {
        var text = settings.TryGetValue($"Light.{clipName}", key);
        if (text is null)
        {
            return null;
        }
        return IniValueParser.TryParseInt(text, out var offset)
            ? offset
            : throw new FormatException($"Sprite '{assetName}' [Light.{clipName}] {key} must be a whole number, not '{text}'.");
    }

    private static double? ParseLightOrigin(IniDocument settings, string assetName, string key, string section = "Light")
    {
        var text = settings.TryGetValue(section, key);
        if (text is null)
        {
            return null;
        }
        return IniValueParser.TryParseDouble(text, out var origin) && double.IsFinite(origin)
            ? origin
            : throw new FormatException($"Sprite '{assetName}' [{section}] {key} must be a number, not '{text}'.");
    }

    private async Task<SpriteClip> LoadClipAsync(
        string folder,
        string assetName,
        string clipName,
        char emptyChar,
        double? frameDurationSeconds,
        AnimationMode animationMode,
        int? defaultFrame,
        double? effectDurationSeconds,
        TileAxis tileAxis,
        SpriteSectionLayout? sections,
        SpriteClip effectSettings,
        string? defaultMaterial,
        bool requireCharacters)
    {
        var baseName = $"{folder}/{AssetPathResolver.GetFileStem(assetName)}_{clipName}";

        var charsTask = fileProvider.TryReadTextAsync($"{baseName}_characters.txt");
        var foreTask = fileProvider.TryReadTextAsync($"{baseName}_foregroundcolors.txt");
        var backTask = fileProvider.TryReadTextAsync($"{baseName}_backgroundcolors.txt");
        var lightTask = fileProvider.TryReadTextAsync($"{baseName}_light.txt");
        await Task.WhenAll(charsTask, foreTask, backTask, lightTask);

        var foreContent = foreTask.Result;
        var backContent = backTask.Result;

        // A glow-only effect (a tint with nothing drawn) needs no drawing: it gets one blank cell.
        IReadOnlyList<char[,]> charFrames = charsTask.Result is { } charsContent
            ? AssetTextReader.ParseCharsLayer(charsContent, emptyChar)
            : !requireCharacters && effectSettings.TintColor is not null
                ? [new char[,] { { emptyChar } }]
                : throw new FileNotFoundException($"Missing required characters layer for {assetName}/{clipName}.");
        if (requireCharacters && charFrames.Any(frame => frame.GetLength(0) == 0 || frame.GetLength(1) == 0))
        {
            throw new FormatException($"Player artwork '{assetName}/{clipName}' contains an empty character frame.");
        }
        var foreFrames = AssetTextReader.ParseSecondaryLayer(foreContent, charFrames, emptyChar);
        var backFrames = AssetTextReader.ParseSecondaryLayer(backContent, charFrames, emptyChar);
        var lightFrames = lightTask.Result is { } lightContent
            ? AssetTextReader.ParseLightLayer(lightContent, charFrames.Count, $"{assetName}/{clipName}")
            : null;

        var frames = new List<SpriteFrame>(charFrames.Count);
        for (var i = 0; i < charFrames.Count; i++)
        {
            frames.Add(new SpriteFrame
            {
                Chars = charFrames[i],
                Fore = foreFrames[i],
                Back = backFrames[i],
                Light = lightFrames?[i],
            });
        }

        return new SpriteClip
        {
            Name = clipName,
            Frames = frames,
            DefaultMaterial = defaultMaterial,
            FrameDurationSeconds = frameDurationSeconds,
            CellsPerFrame = effectSettings.CellsPerFrame,
            VerticalSmoothing = effectSettings.VerticalSmoothing,
            Facing = ResolveFacingFromClipName(clipName),
            AnimationMode = animationMode,
            Reverse = effectSettings.Reverse,
            DefaultFrame = defaultFrame ?? (effectSettings.Reverse ? frames.Count - 1 : 0),
            EffectDurationSeconds = effectDurationSeconds,
            TileAxis = tileAxis,
            SectionLayout = sections,
            LightOffsetX = effectSettings.LightOffsetX,
            LightOffsetY = effectSettings.LightOffsetY,
            LightOriginX = effectSettings.LightOriginX,
            LightOriginY = effectSettings.LightOriginY,
            EffectOffsetX = effectSettings.EffectOffsetX,
            EffectOffsetY = effectSettings.EffectOffsetY,
            TintColor = effectSettings.TintColor,
            TintAlternateColor = effectSettings.TintAlternateColor,
            TintThirdColor = effectSettings.TintThirdColor,
            TintBlinkSeconds = effectSettings.TintBlinkSeconds,
        };
    }

    /// <summary>
    /// Parses the optional <c>[ClipFolders]</c> section, mapping a clip-name prefix (e.g. "walk",
    /// matching "walk_idle"/"walk_left"/"walk_right") to the subfolder its files live in, for
    /// sprites busy enough to want to group clips by pose instead of keeping every clip's files
    /// flat in the asset's root folder. Absent entirely for simple single-/few-clip assets (e.g.
    /// Pipe), which keep the flat layout.
    /// </summary>
    private static Dictionary<string, string> ParseClipFolders(
        IReadOnlyDictionary<string, string> clipFoldersSection) =>
        new(clipFoldersSection, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Resolves the folder a given clip's files should be read from: the asset's own root
    /// <paramref name="assetFolder"/> by default, or a subfolder if <paramref name="clipFolders"/>
    /// maps the clip name (or its "_"-prefix, e.g. "walk" for "walk_left") to one.
    /// </summary>
    private static string ResolveClipFolder(
        string assetFolder, string clipName, Dictionary<string, string> clipFolders)
    {
        if (clipFolders.Count == 0)
        {
            return assetFolder;
        }

        if (clipFolders.TryGetValue(clipName, out var exactSubFolder))
        {
            return $"{assetFolder}/{exactSubFolder}";
        }

        var prefix = clipName;
        var underscoreIndex = clipName.IndexOf('_');
        if (underscoreIndex > 0)
        {
            prefix = clipName[..underscoreIndex];
        }

        return clipFolders.TryGetValue(prefix, out var subFolder)
            ? $"{assetFolder}/{subFolder}"
            : assetFolder;
    }

    private static (IReadOnlyDictionary<string, PoseDefinition>? Poses, string? DefaultPose) ParsePoses(
        string assetName,
        IReadOnlyDictionary<string, string> posesSection)
    {
        if (posesSection.Count == 0)
        {
            return (null, null);
        }

        var defaultPose = posesSection.TryGetValue("Default", out var defaultValue) ? defaultValue : null;
        var poses = new Dictionary<string, PoseDefinition>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, value) in posesSection)
        {
            if (string.Equals(key, "Default", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var clipNames = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (clipNames.Length == 0)
            {
                continue;
            }

            // Each clip name's own trailing suffix (_idle/_left/_right/_up/_down) says which
            // Facing it's for, rather than a fixed slot position/count, so a pose can freely
            // declare any subset of the five facings it actually needs (just Left/Right for
            // walking, just Up/Down for climbing, or all four directions plus Idle for something
            // like swimming).
            string? idleClip = null;
            var directionalClips = new Dictionary<Facing, string>();
            foreach (var clipName in clipNames)
            {
                var facing = ResolveFacingFromClipName(clipName);
                if (facing == Facing.Idle)
                {
                    idleClip = clipName;
                }
                else
                {
                    directionalClips[facing] = clipName;
                }
            }

            // A pose with no clip whose suffix actually resolved to Idle (e.g. an author typo,
            // or a pose authored with only directional clips) falls back to its first-listed
            // clip as Idle, so a malformed line still resolves to *something* playable rather than
            // throwing at spawn.
            idleClip ??= clipNames[0];

            poses[key] = new PoseDefinition
            {
                IdleClip = idleClip,
                DirectionalClips = directionalClips,
            };
        }

        if (string.IsNullOrWhiteSpace(defaultPose))
        {
            throw new InvalidDataException($"Sprite '{assetName}' declares [Poses] but no Default pose.");
        }

        if (!poses.ContainsKey(defaultPose))
        {
            throw new InvalidDataException($"Sprite '{assetName}' [Poses] Default '{defaultPose}' is not a declared pose.");
        }

        return (poses, defaultPose);
    }

    /// <summary>
    /// Resolves which <see cref="Facing"/> a pose's clip name is for, from its own trailing
    /// suffix (<c>_idle</c>/<c>_left</c>/<c>_right</c>/<c>_up</c>/<c>_down</c>). A clip with none
    /// of these suffixes is treated as <see cref="Facing.Idle"/> (the neutral/only orientation for
    /// a pose that declares just one clip).
    /// </summary>
    private static Facing ResolveFacingFromClipName(string clipName) => FacingSuffix(clipName) ?? Facing.Idle;

    private static Facing? FacingSuffix(string clipName)
    {
        if (clipName.EndsWith("_idle", StringComparison.OrdinalIgnoreCase)) return Facing.Idle;
        if (clipName.EndsWith("_left", StringComparison.OrdinalIgnoreCase)) return Facing.Left;
        if (clipName.EndsWith("_right", StringComparison.OrdinalIgnoreCase)) return Facing.Right;
        if (clipName.EndsWith("_up", StringComparison.OrdinalIgnoreCase)) return Facing.Up;
        if (clipName.EndsWith("_down", StringComparison.OrdinalIgnoreCase)) return Facing.Down;
        return null;
    }

    private static TileAxis ParseTileAxis(string? rawValue) =>
        Enum.TryParse<TileAxis>(rawValue, ignoreCase: true, out var parsed) ? parsed : TileAxis.None;

    internal static double? ParseFrameDurationSeconds(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return null;
        }

        return double.TryParse(rawValue, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;
    }

    /// <summary>Parses a <c>CellsPerFrame</c> value; anything but a positive finite number means "not travel-driven" (null).</summary>
    internal static double? ParseCellsPerFrame(string? rawValue) =>
        ParseFrameDurationSeconds(rawValue) is { } parsed && parsed > 0 && double.IsFinite(parsed) ? parsed : null;

    internal static AnimationMode ParseAnimationMode(string? rawValue) =>
        Enum.TryParse<AnimationMode>(rawValue, ignoreCase: true, out var parsed) ? parsed : AnimationMode.Loop;

    internal static int? ParseDefaultFrame(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return null;
        }

        return int.TryParse(rawValue, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;
    }
}
