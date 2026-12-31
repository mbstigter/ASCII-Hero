using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Rendering;

namespace ASCII_Hero.Client.Game.World;

public partial class World2D
{
    /// <summary>
    /// Pairs every <see cref="Switch2D"/> with the <see cref="ILinkTarget"/> sharing its link name
    /// and applies its initial state to it. One-to-many: an unmatched, duplicated-switch or target-less
    /// link is a world authoring error and fails loudly.
    /// </summary>
    private static void ResolveLinks(World2D world, string worldName)
    {
        var targets = world.Objects.OfType<ILinkTarget>().Where(target => target.LinkName is not null).ToList();

        var switches = world.Objects.OfType<Switch2D>().ToList();
        foreach (var duplicateSwitch in switches.Where(s => s.LinkName is not null).GroupBy(s => s.LinkName!, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
        {
            throw new FormatException($"More than one switch in world '{worldName}' has Link '{duplicateSwitch.Key}'; each link has exactly one switch.");
        }

        foreach (var switchObject in switches)
        {
            if (switchObject.LinkName is null)
            {
                throw new FormatException($"A switch in world '{worldName}' is missing its 'Link' key.");
            }

            var matches = targets.Where(candidate => string.Equals(candidate.LinkName, switchObject.LinkName, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
            {
                throw new FormatException($"Switch with Link '{switchObject.LinkName}' in world '{worldName}' has no matching target.");
            }

            foreach (var target in matches)
            {
                switchObject.Targets.Add(target);
                if (target is Gate2D gate)
                {
                    gate.InitializeLinkedState(switchObject.IsOn);
                }
                else
                {
                    target.SetState(switchObject.IsOn);
                }
            }
        }

        foreach (var orphan in targets.Where(target => !switches.Any(s => string.Equals(s.LinkName, target.LinkName, StringComparison.OrdinalIgnoreCase))))
        {
            throw new FormatException($"Object with Link '{orphan.LinkName}' in world '{worldName}' has no matching switch.");
        }
    }

    /// <summary>
    /// Total number of logical steps <see cref="LoadAsync"/> reports through its optional
    /// <c>progress</c> callback - used by <see cref="Menu.WorldSelectScreen"/>/
    /// <see cref="Rendering.WorldSelectRenderer"/> to size the "Loading [World]" progress bar
    /// shown while a world loads (see <c>GameLoop</c>'s LoadingWorld <c>GameMode</c>).
    /// </summary>
    public const int LoadStepCount = 6;

    /// <summary>
    /// Loads a world's settings, layers and object placements together with the sprite assets
    /// they reference, then spawns every object and resolves switch links. See docs/AssetFormat.md
    /// for the file formats and the Global/World fallback rule. The optional <paramref name="progress"/>
    /// callback reports 1-4 after settings, palette/materials, layers and object definitions,
    /// then fractionally through 4-5 per sprite asset loaded and 5-6 per placement-grid row
    /// spawned. Purely a UI hook; it does not affect loading itself. A <paramref name="subWorld"/>
    /// above 0 loads that sub-world's own object files from the main world's folder (no art layers;
    /// everything else is inherited from the main world). The optional <paramref name="clock"/>
    /// (default: the system clock) supplies the local hour that picks the parallax time-of-day variant.
    /// </summary>
    public static async Task<World2D> LoadAsync(IAssetFileProvider fileProvider, string worldName, IProgress<double>? progress = null, int subWorld = 0, TimeProvider? clock = null)
    {
        if (subWorld < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(subWorld), subWorld, "A sub-world number is 0 (the main world) or more.");
        }

        var world = new World2D { WorldName = worldName, SubWorld = subWorld };
        var worldFolder = $"{AssetPathResolver.WorldsRoot}/{worldName}";
        var worldStem = AssetPathResolver.GetFileStem(worldName);

        // A sub-world is only its own object grid and definitions; settings, palette, materials,
        // sounds and sprites come from the main world's folder, and it has no art layers.
        var displayName = subWorld == 0 ? worldName : $"{worldName}-{subWorld}";
        var objectsPath = subWorld == 0
            ? $"{worldFolder}/{worldStem}_objects"
            : $"{worldFolder}/{subWorld}/{worldStem}_{subWorld}_objects";
        Task<string?> ReadArtLayerAsync(string fileSuffix) =>
            subWorld == 0 ? fileProvider.TryReadTextAsync($"{worldFolder}/{worldStem}_{fileSuffix}") : Task.FromResult<string?>(null);

        var settingsContent = await fileProvider.TryReadTextAsync($"{worldFolder}/{worldStem}_settings.ini");
        var settings = IniDocument.Parse(settingsContent ?? string.Empty);
        var emptyChar = IniValueParser.ParseEmptyChar(settings.TryGetValue("Layout", "EmptyChar"));
        world.EmptyChar = emptyChar;
        world.DefaultForeColor = IniValueParser.ParseColorCode(settings.TryGetValue("Colors", "DefaultForegroundColor"));
        world.DefaultBackColor = IniValueParser.ParseColorCode(settings.TryGetValue("Colors", "DefaultBackgroundColor"));
        world.WorldBackdrop = IniValueParser.ParseColorCode(settings.TryGetValue("Colors", "WorldBackdrop"));
        var interfaceBackdropText = settings.TryGetValue("Colors", "InterfaceBackdrop");
        if (interfaceBackdropText is not null)
        {
            if (!IniValueParser.TryParseDouble(interfaceBackdropText, out var interfaceBackdrop)
                || !double.IsFinite(interfaceBackdrop) || interfaceBackdrop < 0 || interfaceBackdrop > 100)
            {
                throw new FormatException($"World '{worldName}' [Colors] InterfaceBackdrop must be a finite number from 0 to 100.");
            }
            world.InterfaceBackdrop = interfaceBackdrop;
        }
        world.StartingLives = IniValueParser.TryParseInt(settings.TryGetValue("World", "Lives"), out var startingLives) && startingLives > 0
            ? startingLives
            : GameDefaults.PlayerStartingLives;
        if (settings.TryGetValue("World", "HUD") is { } hudText)
        {
            if (!bool.TryParse(hudText, out var showHud))
            {
                throw new FormatException($"World '{worldName}' [World] HUD must be true or false.");
            }
            world.ShowHud = showHud;
        }
        var timerText = settings.TryGetValue("World", "Timer");
        if (timerText is not null)
        {
            if (timerText.Length != 5 || timerText[2] != ':'
                || !char.IsAsciiDigit(timerText[0]) || !char.IsAsciiDigit(timerText[1])
                || !char.IsAsciiDigit(timerText[3]) || !char.IsAsciiDigit(timerText[4]))
            {
                throw new FormatException($"World '{worldName}' [World] Timer '{timerText}' must use mm:ss from 00:01 to 99:59.");
            }
            var minutes = (timerText[0] - '0') * 10 + timerText[1] - '0';
            var seconds = (timerText[3] - '0') * 10 + timerText[4] - '0';
            if (seconds > 59 || minutes * 60 + seconds == 0)
            {
                throw new FormatException($"World '{worldName}' [World] Timer '{timerText}' must use mm:ss from 00:01 to 99:59.");
            }
            world.Timer = new WorldTimer(minutes * 60 + seconds);
        }
        world.RingsPerLife = IniValueParser.TryParseInt(settings.TryGetValue("World", "RingsPerLife"), out var ringsPerLife) && ringsPerLife > 0
            ? ringsPerLife
            : GameDefaults.DefaultRingsPerLife;
        world.BronzeScoreThreshold = ReadScoreThreshold("BronzeScore", GameDefaults.DefaultBronzeScore);
        world.SilverScoreThreshold = ReadScoreThreshold("SilverScore", GameDefaults.DefaultSilverScore);
        world.GoldScoreThreshold = ReadScoreThreshold("GoldScore", GameDefaults.DefaultGoldScore);
        if (world.BronzeScoreThreshold > world.SilverScoreThreshold || world.SilverScoreThreshold > world.GoldScoreThreshold)
        {
            throw new FormatException($"World '{worldName}' [World] medal thresholds must be ordered BronzeScore <= SilverScore <= GoldScore.");
        }

        int ReadScoreThreshold(string key, int fallback)
        {
            var value = settings.TryGetValue("World", key);
            if (value is null)
            {
                return fallback;
            }
            if (!IniValueParser.TryParseInt(value, out var score) || score < 0)
            {
                throw new FormatException($"World '{worldName}' [World] {key} '{value}' must be a non-negative integer.");
            }
            return score;
        }

        var globalSettingsContent = await fileProvider.TryReadTextAsync($"{AssetPathResolver.GlobalRoot}/Settings.ini");
        var globalSettings = IniDocument.Parse(globalSettingsContent ?? string.Empty);
        // Gravity always pulls down: a finite, non-negative magnitude (0 = weightless). Inverted
        // gravity is not a supported concept, so a negative or malformed value is rejected here
        // rather than producing undefined physics later.
        var gravityText = settings.TryGetValue("Physics", "Gravity") ?? globalSettings.TryGetValue("Physics", "Gravity");
        if (gravityText is not null)
        {
            if (!IniValueParser.TryParseDouble(gravityText, out var gravity) || !double.IsFinite(gravity) || gravity < 0)
            {
                throw new FormatException($"World '{worldName}' [Physics] Gravity '{gravityText}' must be a finite number of at least 0.");
            }

            world.Gravity = gravity;
        }

        var gearSlots = ParseGearSlots(globalSettings);
        world.Player.Gear.AddRange(gearSlots);
        progress?.Report(1);

        world.Palette = await ColorPalette.LoadAsync(fileProvider, worldName);
        world.Materials = await MaterialLibrary.LoadAsync(fileProvider, worldName);
        world.Sounds = await SoundLibrary.LoadAsync(fileProvider, worldName);
        progress?.Report(2);

        // _objects.txt/_objects.ini is the world's sole authoritative layout definition -
        // WidthCells/HeightCells are always inferred from _objects.txt's own content (widest
        // line, line count), never from the background/foreground art layers, which are always
        // purely visual and optional, padded to these dimensions like any other secondary layer.
        var objectsContent = await fileProvider.TryReadTextAsync($"{objectsPath}.txt")
            ?? throw new FileNotFoundException($"Missing required object placement grid for world '{displayName}'.");
        var objectGrids = AssetTextReader.ParseCharsLayer(objectsContent, emptyChar);
        if (objectGrids.Count != 1)
        {
            throw new FormatException($"World '{displayName}' object placement file must contain exactly one grid.");
        }
        var objectsGrid = objectGrids[0];
        var width = objectsGrid.GetLength(1);
        var height = objectsGrid.GetLength(0);
        world.WidthCells = width;
        world.HeightCells = height;

        var backgroundContent = await ReadArtLayerAsync("background_characters.txt");
        var backgroundFrames = AssetTextReader.ParseFixedSizeFrames(backgroundContent ?? string.Empty, width, height, emptyChar);
        world.BackgroundChars = backgroundFrames.Count > 0 ? backgroundFrames[0] : new char[height, width];

        var backgroundForeContent = await ReadArtLayerAsync("background_foregroundcolors.txt");
        var backgroundBackContent = await ReadArtLayerAsync("background_backgroundcolors.txt");
        world.BackgroundFore = AssetTextReader.ParseFixedSizeSecondaryFrames(backgroundForeContent, 1, width, height, emptyChar)[0];
        world.BackgroundBack = AssetTextReader.ParseFixedSizeSecondaryFrames(backgroundBackContent, 1, width, height, emptyChar)[0];

        // Foreground layer (see its own doc comment on ForegroundChars) is entirely optional - a
        // world with no {worldName}_foreground_characters.txt simply gets an all-empty grid at
        // the world's own dimensions (from _objects.txt, see width/height above), same as an
        // absent background layer file already does. Dimensions are fixed, not independently
        // inferred - a foreground decoration is placed against the same grid, not sized on its
        // own.
        var foregroundContent = await ReadArtLayerAsync("foreground_characters.txt");
        var foregroundFrames = AssetTextReader.ParseFixedSizeFrames(foregroundContent ?? string.Empty, width, height, emptyChar);
        world.ForegroundChars = foregroundFrames.Count > 0 ? foregroundFrames[0] : new char[height, width];
        var foregroundForeContent = await ReadArtLayerAsync("foreground_foregroundcolors.txt");
        var foregroundBackContent = await ReadArtLayerAsync("foreground_backgroundcolors.txt");
        world.ForegroundFore = AssetTextReader.ParseFixedSizeSecondaryFrames(foregroundForeContent, 1, width, height, emptyChar)[0];
        world.ForegroundBack = AssetTextReader.ParseFixedSizeSecondaryFrames(foregroundBackContent, 1, width, height, emptyChar)[0];

        // Background/foreground layers are static world data - resolve every cell's actual
        // color once here (rather than every frame in WorldRenderer) now that the palette and
        // every color code/default this world will ever have are already final.
        world.BackgroundForeColors = PrecomputeLayerColors(world.BackgroundFore, world.Palette, emptyChar, GlyphBuilder.DefaultForeColor, world.DefaultForeColor);
        world.BackgroundBackColors = PrecomputeLayerColors(world.BackgroundBack, world.Palette, emptyChar, null, world.DefaultBackColor);
        world.ForegroundForeColors = PrecomputeLayerColors(world.ForegroundFore, world.Palette, emptyChar, GlyphBuilder.DefaultForeColor, world.DefaultForeColor);
        world.ForegroundBackColors = PrecomputeLayerColors(world.ForegroundBack, world.Palette, emptyChar, null, world.DefaultBackColor);
        if (subWorld == 0)
        {
            var source = settings.TryGetValue("Parallax", "Source");
            if (source is not null && (source.Length == 0 || !source.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
            {
                throw new FormatException($"World '{worldName}' [Parallax] Source '{source}' must be a non-empty shared set name using ASCII letters, digits, hyphens or underscores.");
            }
            var parallaxFolder = source is null ? worldFolder : $"{AssetPathResolver.GlobalRoot}/Parallax/{source}";
            var parallaxStem = source ?? worldStem;
            var parallaxFiles = new Dictionary<string, ParallaxFiles>(StringComparer.OrdinalIgnoreCase);
            foreach (var clip in ParallaxClips)
            {
                var filePrefix = clip == "Default" ? $"{parallaxStem}_parallax" : $"{parallaxStem}_parallax_{clip.ToLowerInvariant()}";
                parallaxFiles[clip] = new ParallaxFiles(
                    filePrefix,
                    Chars: await fileProvider.TryReadTextAsync($"{parallaxFolder}/{filePrefix}_characters.txt"),
                    Fore: await fileProvider.TryReadTextAsync($"{parallaxFolder}/{filePrefix}_foregroundcolors.txt"),
                    Back: await fileProvider.TryReadTextAsync($"{parallaxFolder}/{filePrefix}_backgroundcolors.txt"));
            }

            if (source is not null && parallaxFiles.Values.All(files => files.Chars is null))
            {
                throw new FormatException($"World '{worldName}' [Parallax] Source '{source}' has no characters files in '{parallaxFolder}'.");
            }
            world.Parallax = LoadParallaxLayer(world, settings, globalSettings, parallaxFiles, clock ?? TimeProvider.System);
        }
        progress?.Report(3);

        var objectsIniContent = await fileProvider.TryReadTextAsync($"{objectsPath}.ini")
            ?? throw new FileNotFoundException($"Missing required object placement definitions for world '{displayName}'.");
        var objectsIni = IniDocument.Parse(objectsIniContent);

        progress?.Report(4);

        // Loads every distinct sprite asset once, with the clips needed by placements and gear
        // icons, so the placement loop below never awaits. Reports fractional progress through
        // step 5 per asset, since this is where the HTTP fetches happen.
        var spriteLoader = new SpriteLoader(fileProvider);
        var spriteCache = new Dictionary<string, SpriteAsset>(StringComparer.OrdinalIgnoreCase);
        var clipNamesByAsset = CollectClipNamesByAsset(objectsIni, displayName);
        foreach (var gear in gearSlots)
        {
            var assetName = gear.IconAssetName
                ?? throw new InvalidOperationException($"Gear slot '{gear.Name}' has no sprite asset configured.");
            var clipName = gear.IconClipName
                ?? throw new InvalidOperationException($"Gear slot '{gear.Name}' has no sprite clip configured.");
            if (!clipNamesByAsset.TryGetValue(assetName, out var clipNames))
            {
                clipNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                clipNamesByAsset[assetName] = clipNames;
            }

            clipNames.Add(clipName);
        }

        var playerAssets = objectsIni.Section("ObjectCodes").Values
            .Select(name => new ObjectSection(objectsIni.Section(name), name, displayName))
            .Where(section => section.Text("Kind") == "Player")
            .Select(section => section.Text("Asset")).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var playerArtworkFolders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var assetsLoaded = 0;
        async Task LoadAssetAsync(KeyValuePair<string, HashSet<string>> entry, bool isPlayer)
        {
            var sprite = isPlayer
                ? await spriteLoader.LoadPlayerAsync(entry.Key, [.. entry.Value], worldName, playerArtworkFolders)
                : await spriteLoader.LoadAsync(entry.Key, [.. entry.Value], worldName);
            lock (spriteCache)
            {
                spriteCache[entry.Key] = sprite;
                assetsLoaded++;
                progress?.Report(4.0 + (double)assetsLoaded / clipNamesByAsset.Count);
            }
        }
        await Task.WhenAll(clipNamesByAsset.Where(entry => !playerAssets.Contains(entry.Key))
            .Select(entry => LoadAssetAsync(entry, isPlayer: false)));
        foreach (var asset in spriteCache.Values.Where(asset => asset.Equipment?.PlayerArtwork is not null))
        {
            var family = asset.Equipment!.PlayerArtwork!;
            var artworkFolder = AssetPathResolver.GetFileStem(asset.Name);
            if (playerArtworkFolders.TryGetValue(family, out var existingFolder) && existingFolder != artworkFolder)
            {
                throw new FormatException($"Player artwork family '{family}' names conflicting folders '{existingFolder}' and '{artworkFolder}'.");
            }
            playerArtworkFolders[family] = artworkFolder;
        }
        foreach (var entry in clipNamesByAsset.Where(entry => playerAssets.Contains(entry.Key)))
        {
            await LoadAssetAsync(entry, isPlayer: true);
        }
        if (clipNamesByAsset.Count == 0)
        {
            progress?.Report(5.0);
        }

        foreach (var gear in gearSlots)
        {
            gear.LoadIcon(spriteCache[gear.IconAssetName!]);
        }

        // Materials-only sections get a synthesized asset, shared between placements with the
        // same material, glyph and size.
        var syntheticSpriteCache = new Dictionary<(string Material, char Glyph, int Width, int Height), SpriteAsset>();
        var componentSpriteCache = new Dictionary<string, SpriteAsset>(StringComparer.OrdinalIgnoreCase);

        for (var row = 0; row < height; row++)
        {
            progress?.Report(5.0 + (double)row / height);

            for (var col = 0; col < width; col++)
            {
                var code = objectsGrid[row, col];
                if (code == emptyChar)
                {
                    continue;
                }

                var sectionName = objectsIni.TryGetValue("ObjectCodes", code.ToString());
                if (sectionName is null)
                {
                    continue;
                }

                var section = new ObjectSection(objectsIni.Section(sectionName), sectionName, displayName);
                SpawnPlacement(world, section, new Vector2D(col, row), spriteCache, syntheticSpriteCache, componentSpriteCache);
            }
        }

        ResolveLinks(world, displayName);

        foreach (var asset in spriteCache.Values)
        {
            if (world.Player.Sprite is null || asset.Equipment is not { } equipment)
            {
                continue;
            }

            var poses = new HashSet<string>(equipment.AllowedMovement, StringComparer.OrdinalIgnoreCase) { "Walk", "Jump" };
            if (poses.Contains("Climb") && world.Player.Sprite.Poses?.ContainsKey("Shimmy") == true)
            {
                poses.Add("Shimmy");
            }
            foreach (var basePose in poses)
            {
                var pose = equipment.PoseReplacements.TryGetValue(basePose, out var replacement) ? replacement : basePose;
                if (world.Player.Sprite.Poses?.ContainsKey(pose) != true)
                {
                    throw new FormatException($"Equipment '{asset.Name}' requires missing player pose '{pose}'.");
                }
            }
            if (equipment.DrawInFrontPoses.Any(pose => !poses.Contains(pose)
                && !(pose.Equals("Shimmy", StringComparison.OrdinalIgnoreCase) && poses.Contains("Climb"))))
            {
                throw new FormatException($"Equipment '{asset.Name}' [Equipment] DrawInFront must list poses supported while the item is equipped.");
            }
        }

        if (world.Player.Sprite is not null)
        {
            // Player participates in the generic Objects list alongside every other body.
            world.Objects.Add(world.Player);
            world.CameraTarget ??= world.Player;
        }
        else
        {
            if (subWorld == 0 && world.Timer is not null)
            {
                throw new FormatException($"World '{displayName}' [World] Timer requires an unnamed player placement.");
            }
            if (world.CameraTarget is null)
            {
                throw new FormatException($"World '{displayName}' has no player; a physics body must set CameraTarget = true.");
            }
        }
        progress?.Report(6);

        return world;
    }

    /// <summary>Clip used by a placement with no <c>Clip</c> key, and by every materials-only object.</summary>
    private const string DefaultClipName = "default";

    /// <summary>A timed hazard without a <c>Clip</c> (but with a <c>ClipWhenOn</c>) shows nothing while off.</summary>
    private static bool OffIsHidden(ObjectSection section) =>
        section.Text("Kind") == "TimedHazard" && section.Text("Clip") is null && section.Text("ClipWhenOn") is not null;

    /// <summary>
    /// Scans every object definition (not the placement grid) for the sprite assets this world
    /// needs and, per asset, the union of clips any section requests from it - two sections can
    /// share one asset while asking for different clips, so loading is driven by the union.
    /// Materials-only sections need no sprite file and are skipped.
    /// </summary>
    private static Dictionary<string, HashSet<string>> CollectClipNamesByAsset(IniDocument objectsIni, string worldName)
    {
        var clipNamesByAsset = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        void AddClip(string asset, string clip)
        {
            if (!clipNamesByAsset.TryGetValue(asset, out var clips))
            {
                clips = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                clipNamesByAsset[asset] = clips;
            }
            clips.Add(clip);
        }

        foreach (var sectionName in objectsIni.Section("ObjectCodes").Values.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var section = new ObjectSection(objectsIni.Section(sectionName), sectionName, worldName);
            ValidateComponents(section);
            if (section.Text("Kind") == "LightingArea")
            {
                continue;
            }
            var assetName = section.Text("Asset");
            if (assetName is null)
            {
                if (section.Text("Material") is null)
                {
                    throw section.Error("is missing required key 'Asset' (or 'Material' for a materials-only object)");
                }

                continue;
            }

            AddClip(assetName, section.Text("Clip") ?? (OffIsHidden(section) ? section.Text("ClipWhenOn")! : DefaultClipName));
            if (section.Text("ClipWhenOn") is { } onClipName)
            {
                AddClip(assetName, onClipName);
            }

            foreach (var effectClip in EffectClips.Read(section).Names)
            {
                AddClip(assetName, effectClip);
            }
            foreach (var prefix in new[] { "Start", "End" })
            {
                if (section.Text(prefix + "Asset") is { } componentAsset)
                {
                    AddClip(componentAsset, section.Text(prefix + "Clip") ?? DefaultClipName);
                }
            }
        }

        return clipNamesByAsset;
    }

    private static bool HasComponents(ObjectSection section) =>
        section.Values.ContainsKey("StartAsset") || section.Values.ContainsKey("StartClip") ||
        section.Values.ContainsKey("EndAsset") || section.Values.ContainsKey("EndClip");

    private static void ValidateComponents(ObjectSection section)
    {
        if (!HasComponents(section)) return;
        if (section.Text("Kind") is not ("StaticObject" or "DynamicObject" or "KinematicObject" or "BackgroundDecoration" or "ForegroundDecoration"))
        {
            throw section.Error("uses sprite components but is not a StaticObject, DynamicObject, KinematicObject, BackgroundDecoration or ForegroundDecoration");
        }
        foreach (var key in new[] { "Asset", "Clip", "StartAsset", "StartClip", "EndAsset", "EndClip" })
        {
            if (section.Values.ContainsKey(key) && section.Text(key) is null)
            {
                throw section.Error($"has an empty '{key}'");
            }
        }
        if (section.Text("Asset") is null)
        {
            throw section.Error("requires 'Asset' as the middle sprite when using components");
        }
        foreach (var prefix in new[] { "Start", "End" })
        {
            if (section.Text(prefix + "Clip") is not null && section.Text(prefix + "Asset") is null)
            {
                throw section.Error($"requires '{prefix}Asset' with '{prefix}Clip'");
            }
        }
        foreach (var key in new[] { "ClipWhenOn", "InitialState", "OnSeconds", "OffSeconds", "EffectPersists",
            "EffectClip", "HurtEffectClip", "CheckpointReachedEffectClip", "WorldEndReachedEffectClip",
            "DiedEffectClip", "HealedEffectClip", "ExtraLifeEffectClip", "PortalEnteredEffectClip", "PortalArrivedEffectClip" })
        {
            if (section.Values.ContainsKey(key))
            {
                throw section.Error($"cannot combine sprite components with '{key}'");
            }
        }
    }

    /// <summary>
    /// Resolves a placement's sprite, starting clip/frame and effect clips: either from its
    /// (already loaded) <c>Asset</c>, or - for a materials-only object - a sprite synthesized from
    /// <c>Material</c>, <c>Width</c>, <c>Height</c> and the material's (or placement's own)
    /// <c>Character</c>.
    /// </summary>
    private static (SpriteAsset Sprite, string ClipName, int FrameIndex, EffectClips Effects) ResolveSprite(
        World2D world,
        ObjectSection section,
        Dictionary<string, SpriteAsset> spriteCache,
        Dictionary<(string Material, char Glyph, int Width, int Height), SpriteAsset> syntheticSpriteCache,
        Dictionary<string, SpriteAsset> componentSpriteCache)
    {
        if (section.Text("Asset") is { } assetName)
        {
            var sprite = spriteCache[assetName];
            var clipName = section.Text("Clip") ?? (OffIsHidden(section) ? section.Text("ClipWhenOn")! : DefaultClipName);
            if (HasComponents(section))
            {
                if (!componentSpriteCache.TryGetValue(section.Name, out var composite))
                {
                    (SpriteAsset Asset, string ClipName)? Component(string prefix) =>
                        section.Text(prefix + "Asset") is { } name
                            ? (spriteCache[name], section.Text(prefix + "Clip") ?? DefaultClipName)
                            : null;
                    try
                    {
                        composite = SpriteComponentComposer.Compose(sprite, clipName, Component("Start"), Component("End"));
                    }
                    catch (FormatException error)
                    {
                        throw section.Error(error.Message);
                    }
                    componentSpriteCache[section.Name] = composite;
                }
                return (composite, clipName, 0, EffectClips.None);
            }
            return (sprite, clipName, sprite.GetClip(clipName).DefaultFrame, EffectClips.Read(section));
        }

        var materialName = section.Text("Material")
            ?? throw section.Error("is missing required key 'Asset' (or 'Material' for a materials-only object)");
        if (!world.Materials.Contains(materialName))
        {
            throw section.Error($"uses Material '{materialName}', which is not defined in MaterialLibrary.ini");
        }

        var syntheticWidth = section.PositiveInt("Width") ?? throw section.Error("has 'Material' but no 'Width'");
        var syntheticHeight = section.PositiveInt("Height") ?? throw section.Error("has 'Material' but no 'Height'");

        // A Character on the placement overrides the material's shared Character for this
        // placement only (e.g. localized pollution on otherwise-clean water).
        var glyphOverride = section.Values.TryGetValue("Character", out var characterText) ? IniValueParser.ParseColorCode(characterText) : null;
        var glyph = glyphOverride
            ?? world.Materials.Get(materialName).Character
            ?? throw section.Error($"uses materials-only Material '{materialName}', which has no Character in MaterialLibrary.ini (and no 'Character' override was given)");

        var key = (materialName, glyph, syntheticWidth, syntheticHeight);
        if (!syntheticSpriteCache.TryGetValue(key, out var syntheticSprite))
        {
            syntheticSprite = SyntheticSpriteFactory.Build(materialName, glyph, syntheticWidth, syntheticHeight);
            syntheticSpriteCache[key] = syntheticSprite;
        }

        return (syntheticSprite, DefaultClipName, 0, EffectClips.None);
    }

    private static void ValidateSectionedClips(ObjectSection section, SpriteAsset sprite, string clipName, int span)
    {
        var names = new[] { clipName, section.Text("ClipWhenOn") }.OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var clip in names.Select(sprite.GetClip).Where(clip => clip.SectionLayout is not null))
        {
            foreach (var frame in clip.Frames)
            {
                try
                {
                    SpriteFrameTiler.Tile(frame, clip.TileAxis, span, clip.SectionLayout,
                        lightOffsetX: sprite.LightOffsetXFor(clip), lightOffsetY: sprite.LightOffsetYFor(clip));
                }
                catch (FormatException error)
                {
                    throw section.Error($"has invalid sectioned clip '{clip.Name}': {error.Message}");
                }
            }
        }
    }

    /// <summary>
    /// Spawns one object placement: builds the body for its <c>Kind</c>, applies the settings
    /// every body shares (passability, climbing, conveyor, sound, colors, material) and adds it to
    /// <see cref="Objects"/>. A decoration gets only its appearance settings and goes to
    /// <see cref="Decorations"/> instead. The player is configured in place instead (see <see cref="SpawnPlayer"/>).
    /// </summary>
    private static void SpawnPlacement(
        World2D world,
        ObjectSection section,
        Vector2D position,
        Dictionary<string, SpriteAsset> spriteCache,
        Dictionary<(string Material, char Glyph, int Width, int Height), SpriteAsset> syntheticSpriteCache,
        Dictionary<string, SpriteAsset> componentSpriteCache)
    {
        var kind = section.Required("Kind");
        if (kind == "LightingArea")
        {
            foreach (var key in section.Values.Keys)
            {
                if (key.ToUpperInvariant() is not ("KIND" or "WIDTH" or "HEIGHT" or "LIGHTING" or "LINK" or "INITIALSTATE"))
                {
                    throw section.Error($"is a LightingArea and cannot use '{key}'");
                }
            }
            var width = section.PositiveInt("Width") ?? throw section.Error("requires 'Width'");
            var height = section.PositiveInt("Height") ?? throw section.Error("requires 'Height'");
            var lightingText = section.Required("Lighting");
            if (!IniValueParser.TryParseDouble(lightingText, out var lighting) || !double.IsFinite(lighting) || lighting < -100 || lighting > 100)
            {
                throw section.Error("requires 'Lighting' to be a finite percentage between -100 and 100");
            }
            var initialState = section.Text("InitialState") ?? "On";
            if (!string.Equals(initialState, "On", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(initialState, "Off", StringComparison.OrdinalIgnoreCase))
            {
                throw section.Error("requires 'InitialState' to be On or Off");
            }
            world.Objects.Add(new LightingArea2D(position, width, height, lighting,
                initialOn: string.Equals(initialState, "On", StringComparison.OrdinalIgnoreCase))
            { LinkName = section.Text("Link") });
            return;
        }
        var isDecoration = kind is "BackgroundDecoration" or "ForegroundDecoration";
        if (isDecoration)
        {
            foreach (var key in section.Values.Keys)
            {
                if (key.ToUpperInvariant() is not ("KIND" or "ASSET" or "CLIP" or "SPAN" or "STARTASSET" or "STARTCLIP"
                    or "ENDASSET" or "ENDCLIP" or "MATERIAL" or "WIDTH" or "HEIGHT" or "CHARACTER"
                    or "FOREGROUNDCOLOR" or "BACKGROUNDCOLOR" or "DIMLIGHT" or "LIGHTCOLOR"))
                {
                    throw section.Error($"is a {kind} and cannot use '{key}'; a decoration is only drawn and never takes part in physics, collision or links");
                }
            }
        }
        foreach (var oldKey in new[] { "Sound", "TurnSound", "PickupSound" })
        {
            if (section.Values.ContainsKey(oldKey))
            {
                throw section.Error($"uses obsolete '{oldKey}'; use an event-specific sound key instead");
            }
        }

        foreach (var oldKey in new[] { "LightAngle", "LightSpread", "LightSpreadTop", "LightSpreadBottom", "LightSpreadLeft", "LightSpreadRight" })
        {
            if (section.Values.ContainsKey(oldKey))
            {
                throw section.Error($"uses obsolete '{oldKey}'; use 'LightAngleTop'/'LightAngleBottom' for horizontal beams or 'LightAngleLeft'/'LightAngleRight' for vertical beams");
            }
        }

        void RequireSoundKind(string key, bool allowed)
        {
            if (!allowed && section.Text(key) is not null)
            {
                throw section.Error($"is a {kind} and cannot use '{key}'");
            }
        }

        var isPlayer = kind == "Player" && section.Text("Entry") is null;
        var isHazard = kind is "StaticHazard" or "KinematicHazard" or "DynamicHazard";
        if (kind != "DynamicHazard" && (section.Text("Attacker") is not null
            || section.Text("AttackRange") is not null || section.Text("RetreatRange") is not null))
        {
            throw section.Error("requires a DynamicHazard to use attacker settings");
        }
        if (kind != "DynamicObject" && (section.Values.ContainsKey("ImpactDamage") || section.Values.ContainsKey("ImpactHitSpeed")))
        {
            throw section.Error("requires a DynamicObject to use impact damage settings");
        }
        if (section.Values.ContainsKey("ImpactHitSpeed") && !section.Values.ContainsKey("ImpactDamage"))
        {
            throw section.Error("requires 'ImpactDamage' when 'ImpactHitSpeed' is set");
        }
        if (!isPlayer && section.Values.ContainsKey("AllowedMovement"))
        {
            throw section.Error("requires an unnamed Player to use 'AllowedMovement'");
        }
        RequireSoundKind("CollectSound", kind is "Collectable" or "ThrowableObject");
        RequireSoundKind("HitSound", kind is "DynamicObject" or "ThrowableObject");
        RequireSoundKind("OperateSound", kind is "Switch" or "Gate" or "Device" or "FlowZone" or "KinematicObject");
        RequireSoundKind("HurtSound", isPlayer || isHazard);
        RequireSoundKind("KillSound", isPlayer || isHazard);
        RequireSoundKind("ExtraLifeSound", isPlayer);
        RequireSoundKind("PortalEnteredSound", isPlayer);
        RequireSoundKind("PortalArrivedSound", isPlayer);

        double? BeamAngle(string key)
        {
            var text = section.Text(key);
            if (text is null)
            {
                return null;
            }
            if (kind != "Gate")
            {
                throw section.Error($"is a {kind} and cannot use '{key}'; only a Gate can configure beam edge angles");
            }
            if (!IniValueParser.TryParseDouble(text, out var angle) || !double.IsFinite(angle) || angle <= -90 || angle >= 90)
            {
                throw section.Error($"requires '{key}' to be a finite number greater than -90 and less than 90 degrees");
            }
            return angle;
        }

        var lightAngleTop = BeamAngle("LightAngleTop");
        var lightAngleBottom = BeamAngle("LightAngleBottom");
        var lightAngleLeft = BeamAngle("LightAngleLeft");
        var lightAngleRight = BeamAngle("LightAngleRight");
        var hasLightAngles = lightAngleTop is not null || lightAngleBottom is not null || lightAngleLeft is not null || lightAngleRight is not null;

        var verticalSmoothing = false;
        if (section.Values.TryGetValue("VerticalSmoothing", out var smoothingText))
        {
            if (!bool.TryParse(smoothingText, out verticalSmoothing))
            {
                throw section.Error("requires 'VerticalSmoothing' to be true or false");
            }
            if (kind != "Gate")
            {
                throw section.Error("requires a Gate with 'LightDirection' to use 'VerticalSmoothing'");
            }
        }

        var dimLight = section.FiniteNonNegativeNumber("DimLight") ?? 0;
        if (dimLight > 100)
        {
            throw section.Error("requires 'DimLight' to be a percentage between 0 and 100");
        }
        LightColor? lightColor = null;
        if (section.Values.TryGetValue("LightColor", out var colorCode))
        {
            if (colorCode.Length != 1 || colorCode[0] is not (>= '0' and <= '9' or >= 'A' and <= 'Z') ||
                world.Palette.TryGetColor(colorCode[0]) is not { } color || !LightColor.TryParse(color, out var parsedColor))
            {
                throw section.Error("requires 'LightColor' to be a defined palette code (0-9 or A-Z) with a hex RGB color");
            }
            lightColor = parsedColor;
        }
        var span = section.PositiveInt("Span") ?? 0;
        var (sprite, clipName, frameIndex, effects) = ResolveSprite(world, section, spriteCache, syntheticSpriteCache, componentSpriteCache);
        ValidateSectionedClips(section, sprite, clipName, span);
        var collectableTypeText = section.Text("Type");
        RequireSoundKind("UseSound", kind == "ThrowableObject" ||
            (kind == "Collectable" && (sprite.Thrust is not null || sprite.Healing is not null || sprite.LightSource is not null
                || string.Equals(collectableTypeText, "Key", StringComparison.OrdinalIgnoreCase))));
        RequireSoundKind("DropSound", kind == "Collectable" &&
            string.Equals(collectableTypeText, "Container", StringComparison.OrdinalIgnoreCase));

        var placementFacing = Facing.Idle;
        if (section.Values.TryGetValue("Facing", out var facingText))
        {
            if (kind != "Collectable" || sprite.Equipment is null)
            {
                throw section.Error("requires equipment on a Collectable to use 'Facing'");
            }
            placementFacing = facingText.ToUpperInvariant() switch
            {
                "IDLE" => Facing.Idle,
                "LEFT" => Facing.Left,
                "RIGHT" => Facing.Right,
                _ => throw section.Error("requires 'Facing' to be Idle, Left or Right")
            };
        }
        if (kind == "Collectable" && section.Values.TryGetValue("InitialState", out var lightState))
        {
            if (sprite.LightSource is null)
            {
                throw section.Error("requires a light capability to use 'InitialState' on a Collectable");
            }
            if (!string.Equals(lightState, "On", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(lightState, "Off", StringComparison.OrdinalIgnoreCase))
            {
                throw section.Error("requires 'InitialState' to be On or Off");
            }
        }

        if (isDecoration)
        {
            if (section.Values.ContainsKey("LightPassable"))
            {
                throw section.Error($"is a {kind} and cannot have 'LightPassable'; decorations never block light");
            }
            Decoration2D decoration = kind == "BackgroundDecoration" ? new BackgroundDecoration2D() : new ForegroundDecoration2D();
            decoration.Spawn(sprite, clipName, frameIndex, position, span);
            ApplyAppearance(world, decoration, section, dimLight, lightColor);
            world.Decorations.Add(decoration);
            return;
        }

        if (kind == "Player")
        {
            // A named placement is only an arrival point for portals; the one unnamed placement is the player itself.
            if (section.Text("Entry") is { } entryName)
            {
                if (section.Text("DimLight") is not null || section.Values.ContainsKey("LightColor"))
                {
                    throw section.Error("has 'DimLight' or 'LightColor' on an arrival spot rather than a sprite placement");
                }
                if (!world._entries.TryAdd(entryName, position))
                {
                    throw section.Error($"names the player entry '{entryName}' a second time; entry names are unique");
                }

                return;
            }

            if (world.Player.Sprite is not null)
            {
                throw section.Error("places the player a second time; a world allows at most one unnamed player placement (any other needs an 'Entry' name)");
            }

            SpawnPlayer(world, section, sprite, position, effects);
            world.Player.DimLight = dimLight;
            world.Player.LightColor = lightColor;
            return;
        }

        if (section.Text("Entry") is not null)
        {
            throw section.Error($"is a {kind} and cannot have 'Entry'; only a Player placement can be named");
        }

        if (kind != "Portal" && (section.Text("TargetWorld") is not null || section.Text("TargetEntry") is not null))
        {
            throw section.Error($"is a {kind} and cannot have 'TargetWorld' or 'TargetEntry'; only a Portal leads to another world");
        }

        var linkName = section.Text("Link");
        var openDirection = section.Direction("OpenDirection");
        var lightDirection = section.Direction("LightDirection");
        var lightDepth = section.PositiveInt("LightDepth");
        var lightStrength = section.FiniteNonNegativeNumber("LightStrength");
        if (kind != "Gate" && (openDirection is not null || lightDirection is not null || lightDepth is not null || lightStrength is not null))
        {
            throw section.Error($"is a {kind} and cannot use gate direction or light options");
        }
        if (kind == "Gate")
        {
            if (lightDirection is null && (lightDepth is not null || lightStrength is not null || hasLightAngles ||
                section.Values.ContainsKey("VerticalSmoothing")))
            {
                throw section.Error("requires 'LightDirection' when depth, strength, edge angles or 'VerticalSmoothing' are set");
            }
            if (lightDirection is not null && lightDepth is null)
            {
                throw section.Error("requires a positive 'LightDepth' with 'LightDirection'");
            }
            if (lightDirection is not null && lightStrength is null)
            {
                throw section.Error("requires 'LightStrength' with 'LightDirection'");
            }
            if (lightStrength is > 100)
            {
                throw section.Error("requires 'LightStrength' to be between 0 and 100");
            }
            if (lightDirection is { } beamDirection)
            {
                var horizontal = beamDirection.X != 0;
                if (horizontal && (lightAngleLeft is not null || lightAngleRight is not null))
                {
                    throw section.Error("requires 'LightAngleTop'/'LightAngleBottom' for horizontal beams, not 'LightAngleLeft'/'LightAngleRight'");
                }
                if (!horizontal && (lightAngleTop is not null || lightAngleBottom is not null))
                {
                    throw section.Error("requires 'LightAngleLeft'/'LightAngleRight' for vertical beams, not 'LightAngleTop'/'LightAngleBottom'");
                }
            }
        }
        if (kind != "Collectable" && section.Text("Motion") is not null)
        {
            throw section.Error($"is a {kind} and cannot have 'Motion'; only a Collectable can choose its motion");
        }
        var lockName = section.Text("Lock");
        var onClipName = section.Text("ClipWhenOn");
        var initialOn = string.Equals(section.Text("InitialState"), "On", StringComparison.OrdinalIgnoreCase);
        var initialVelocity = new Vector2D(section.Number("InitialVelocityX") ?? 0.0, section.Number("InitialVelocityY") ?? 0.0);
        var gravityAffected = section.Flag("GravityAffected", fallback: true);
        var killable = section.Flag("Killable");
        var effectPersists = section.Flag("EffectPersists");
        var killSoundName = section.Text("KillSound");
        var killImpactSpeed = section.FiniteNonNegativeNumber("KillImpactSpeed") ?? GameDefaults.DefaultKillImpactSpeed;
        var damage = section.Number("Damage") is { } parsedDamage && parsedDamage >= 0 ? parsedDamage : GameDefaults.DefaultHazardDamage;
        var hazardHealth = section.FiniteNonNegativeNumber("Health") ?? GameDefaults.DefaultHazardHealth;
        if (hazardHealth <= 0)
        {
            throw section.Error("has 'Health = 0'; a hazard's health must be more than 0");
        }

        var hurtSoundName = section.Text("HurtSound");
        var hazardRecoverySeconds = section.FiniteNonNegativeNumber("RecoverySeconds") ?? GameDefaults.DefaultHazardRecoverySeconds;

        T SpawnTwoState<T>(T body) where T : TwoStateObject2D
        {
            body.OnSeconds = section.FiniteNonNegativeNumber("OnSeconds");
            body.OffSeconds = section.FiniteNonNegativeNumber("OffSeconds");
            body.SpawnTwoState(sprite, OffIsHidden(section) ? null : clipName, onClipName, initialOn, position, span);
            return body;
        }

        Body2D body;
        switch (kind)
        {
            case "StaticObject":
                var staticObject = new StaticObject2D();
                staticObject.Spawn(sprite, clipName, frameIndex, position, span);
                body = staticObject;
                break;

            case "Gate":
                if (lockName is not null && linkName is not null)
                {
                    throw section.Error("has both 'Lock' and 'Link'; a gate is opened by either a key or a switch, not both");
                }

                body = SpawnTwoState(new Gate2D
                {
                    LockName = lockName,
                    LinkName = linkName,
                    OpenDirection = openDirection,
                    LightDirection = lightDirection,
                    LightDepth = lightDepth ?? 0,
                    LightStrength = lightStrength ?? 0,
                    VerticalSmoothing = verticalSmoothing,
                    LightAngleTop = lightAngleTop ?? 0,
                    LightAngleBottom = lightAngleBottom ?? 0,
                    LightAngleLeft = lightAngleLeft ?? 0,
                    LightAngleRight = lightAngleRight ?? 0,
                });
                break;

            case "Switch":
                body = SpawnTwoState(new Switch2D { Latching = section.Flag("Latching"), LinkName = linkName });
                break;

            case "TimedHazard":
                body = SpawnTwoState(new TimedHazard2D { Damage = damage });
                break;

            case "Device":
                body = SpawnTwoState(new Device2D { LinkName = linkName });
                break;

            case "FlowZone":
                var flowDirection = section.Direction("FlowDirection")
                    ?? DirectionFromClipName(clipName)
                    ?? throw section.Error("needs a 'FlowDirection' of Left, Right, Up or Down (or a clip name ending in _left, _right, _up or _down)");
                var flowSpeed = section.NonNegativeNumber("FlowSpeed") ?? GameDefaults.DefaultFlowSpeed;
                body = SpawnTwoState(new FlowZone2D { LinkName = linkName, FlowDirection = flowDirection, FlowSpeed = flowSpeed });
                break;

            case "DynamicObject":
                var dynamicObject = new DynamicObject2D
                {
                    ImpactDamage = section.FiniteNonNegativeNumber("ImpactDamage"),
                    ImpactHitSpeed = section.FiniteNonNegativeNumber("ImpactHitSpeed") ?? GameDefaults.DefaultThrowableHitSpeed,
                    HitSoundName = section.Text("HitSound"),
                };
                dynamicObject.Spawn(sprite, clipName, frameIndex, position, initialVelocity, span);
                ConfigureDynamicPatrol(world, dynamicObject, section);
                body = dynamicObject;
                break;

            case "ThrowableObject":
                var throwable = new ThrowableObject2D
                {
                    GearName = section.Required("Gear"),
                    Damage = section.FiniteNonNegativeNumber("Damage") ?? GameDefaults.DefaultThrowableDamage,
                    HitSpeed = section.FiniteNonNegativeNumber("HitSpeed") ?? GameDefaults.DefaultThrowableHitSpeed,
                    Reusable = section.Flag("Reusable", fallback: true),
                    ThrowSpeed = section.FiniteNonNegativeNumber("ThrowSpeed") ?? GameDefaults.DefaultThrowSpeed,
                    ThrowAngleDegrees = section.Number("ThrowAngle") ?? GameDefaults.DefaultThrowAngleDegrees,
                    HitSoundName = section.Text("HitSound"),
                    UseSoundName = section.Text("UseSound"),
                    EffectClipName = effects.Effect,
                };
                throwable.Spawn(sprite, clipName, frameIndex, position, initialVelocity, span);
                body = throwable;
                break;

            case "DynamicHazard":
                var dynamicHazard = new DynamicHazard2D
                {
                    EffectClipName = effects.Effect,
                    IsKillable = killable,
                    EffectPersists = effectPersists,
                    KillSoundName = killSoundName,
                    KillImpactSpeed = killImpactSpeed,
                    Damage = damage,
                    Health = hazardHealth,
                    Recovery = { DurationSeconds = hazardRecoverySeconds },
                    HurtEffectClipName = effects.Hurt,
                    HurtSoundName = hurtSoundName,
                };
                dynamicHazard.Spawn(sprite, clipName, frameIndex, position, initialVelocity, span);
                ConfigureDynamicPatrol(world, dynamicHazard, section);
                var attackerText = section.Text("Attacker");
                if (attackerText is not null && !bool.TryParse(attackerText, out _))
                {
                    throw section.Error("requires 'Attacker' to be true or false");
                }
                dynamicHazard.Attacker = section.Flag("Attacker");
                dynamicHazard.AttackRange = section.FiniteNonNegativeNumber("AttackRange") ?? GameDefaults.DefaultAttackRange;
                dynamicHazard.RetreatRange = section.FiniteNonNegativeNumber("RetreatRange") ?? dynamicHazard.AttackRange * GameDefaults.DefaultRetreatRangeMultiplier;
                if (dynamicHazard.AttackRange <= 0 || !double.IsFinite(dynamicHazard.RetreatRange) || dynamicHazard.RetreatRange <= dynamicHazard.AttackRange)
                {
                    throw section.Error("requires a positive 'AttackRange' and a finite 'RetreatRange' greater than 'AttackRange'");
                }
                if (dynamicHazard.Attacker && !dynamicHazard.IsPatrolling)
                {
                    throw section.Error("requires a patrol when 'Attacker' is true");
                }
                body = dynamicHazard;
                break;

            case "KinematicObject":
                var kinematicObject = new KinematicObject2D { LinkName = linkName };
                kinematicObject.Spawn(sprite, clipName, frameIndex, position, initialVelocity, span);
                ConfigureKinematicPatrol(world, kinematicObject, section);
                body = kinematicObject;
                break;

            case "KinematicHazard":
                var kinematicHazard = new KinematicHazard2D
                {
                    EffectClipName = effects.Effect,
                    IsKillable = killable,
                    EffectPersists = effectPersists,
                    KillSoundName = killSoundName,
                    KillImpactSpeed = killImpactSpeed,
                    Damage = damage,
                    Health = hazardHealth,
                    Recovery = { DurationSeconds = hazardRecoverySeconds },
                    HurtEffectClipName = effects.Hurt,
                    HurtSoundName = hurtSoundName,
                };
                kinematicHazard.Spawn(sprite, clipName, frameIndex, position, initialVelocity, span);
                ConfigureKinematicPatrol(world, kinematicHazard, section);
                body = kinematicHazard;
                break;

            case "StaticHazard":
                var staticHazard = new StaticHazard2D
                {
                    EffectClipName = effects.Effect,
                    IsKillable = killable,
                    EffectPersists = effectPersists,
                    KillSoundName = killSoundName,
                    KillImpactSpeed = killImpactSpeed,
                    Damage = damage,
                    Health = hazardHealth,
                    Recovery = { DurationSeconds = hazardRecoverySeconds },
                    HurtEffectClipName = effects.Hurt,
                    HurtSoundName = hurtSoundName,
                };
                staticHazard.Spawn(sprite, clipName, frameIndex, position, span);
                body = staticHazard;
                break;

            case "Portal":
                var targetWorld = section.NonNegativeInt("TargetWorld") ?? throw section.Error("is missing required key 'TargetWorld'");
                var portal = new Portal2D();
                portal.Spawn(sprite, clipName, frameIndex, position, targetWorld, section.Text("TargetEntry"), span);
                body = portal;
                break;

            case "Collectable":
                // An absent or unrecognized Type leaves the collectable without an effect on
                // pickup rather than silently falling back to some default variant.
                CollectableType? collectableType = Enum.TryParse<CollectableType>(section.Text("Type"), ignoreCase: true, out var parsedType)
                    ? parsedType
                    : null;
                Collectable2D collectable = collectableType == CollectableType.Key
                    ? new Key2D { LockName = lockName }
                    : new Collectable2D();
                if (collectableType == CollectableType.Container && sprite.Resource?.EmptyClip is null)
                {
                    throw section.Error("requires [Resource] settings and EmptyClip on its sprite");
                }
                if (collectableType == CollectableType.Resource)
                {
                    collectable.SupplyType = section.Required("ResourceType");
                    collectable.SupplyAmount = section.FiniteNonNegativeNumber("Amount")
                        ?? throw section.Error("requires a positive 'Amount'");
                    if (collectable.SupplyAmount <= 0)
                    {
                        throw section.Error("requires a positive 'Amount'");
                    }
                }
                collectable.ContainerGearName = collectableType == CollectableType.Container
                    ? section.Required("Gear") : null;
                if (collectableType is CollectableType.Invincibility or CollectableType.SpeedBoost or CollectableType.HighJump)
                {
                    collectable.PowerUpDurationSeconds = section.FiniteNonNegativeNumber("DurationSeconds") ?? GameDefaults.PowerUpDurationSeconds;
                    if (collectable.PowerUpDurationSeconds <= 0)
                    {
                        throw section.Error("requires a positive 'DurationSeconds'");
                    }
                }
                collectable.Spawn(sprite, clipName, frameIndex, position, collectableType, span);
                if (sprite.Equipment is not null)
                {
                    collectable.ShowWorldClip(placementFacing);
                }
                if (sprite.LightSource is not null)
                {
                    collectable.SetLightOn(initialOn);
                }
                var motionText = section.Text("Motion");
                collectable.SetMotion(motionText is null
                    ? MotionMode.Static
                    : Enum.TryParse<MotionMode>(motionText, ignoreCase: true, out var parsedMotion) && Enum.IsDefined(parsedMotion) && parsedMotion != MotionMode.Attached
                        ? parsedMotion
                        : throw section.Error($"has unknown Motion '{motionText}' (expected Static, Kinematic or Dynamic)"));
                collectable.UseSoundName = section.Text("UseSound");
                collectable.DropSoundName = section.Text("DropSound");
                collectable.EffectClipName = effects.Effect;
                collectable.EffectPersists = effectPersists;
                body = collectable;
                break;

            default:
                throw section.Error($"has unknown Kind '{kind}'");
        }

        // A gate's passability follows its open/closed state instead.
        if (body is not Gate2D)
        {
            body.IsPassable = section.Flag("Passable", fallback: kind is "StaticHazard" or "KinematicHazard" or "TimedHazard" or "Collectable" or "Switch" or "FlowZone" or "Portal");
        }

        if (section.Values.TryGetValue("LightPassable", out var lightPassableText))
        {
            if (!bool.TryParse(lightPassableText, out var lightPassable))
            {
                throw section.Error("requires 'LightPassable' to be true or false");
            }
            body.LightPassable = lightPassable;
        }
        if (body is DynamicObject2D or Collectable2D)
        {
            body.GravityAffected = gravityAffected;
        }

        body.CollectSoundName = section.Text("CollectSound");
        body.OperateSoundName = section.Text("OperateSound");
        body.IsClimbable = section.Flag("Climbable");
        var climbStyleText = section.Text("ClimbStyle");
        if (climbStyleText is not null)
        {
            if (!body.IsClimbable)
            {
                throw section.Error("has 'ClimbStyle' but is not 'Climbable'");
            }

            if (!Enum.TryParse<ClimbStyle>(climbStyleText, ignoreCase: true, out var climbStyle) || !Enum.IsDefined(climbStyle))
            {
                throw section.Error($"has unknown ClimbStyle '{climbStyleText}' (expected Climb or Shimmy)");
            }

            body.ClimbStyle = climbStyle;
        }

        body.IsHangable = section.Flag("Hangable");
        body.IsMediumCandidate = section.Flag("Medium");
        // A moving surface belongs to an object that stays in place (or follows a fixed path); a
        // movable object's surface already moves with the object itself.
        if (body.IsDynamic && (section.Values.ContainsKey("ConveyorDirection") || section.Values.ContainsKey("ConveyorSpeed")))
        {
            throw section.Error($"is a {kind} and cannot have 'ConveyorDirection' or 'ConveyorSpeed'; only objects that stay in place or follow a fixed path can have a moving surface");
        }

        var conveyorVelocity = ReadConveyorVelocity(section, clipName);
        if (body is Device2D device)
        {
            // A linked device's surface only moves while it is on; an unlinked one always moves.
            device.RunningConveyorVelocity = conveyorVelocity;
            device.ConveyorVelocity = device.LinkName is null || device.IsOn ? conveyorVelocity : default;
        }
        else
        {
            body.ConveyorVelocity = conveyorVelocity;
        }

        ApplyAppearance(world, body, section, dimLight, lightColor);
        world.Objects.Add(body);

        if (body is IPhysicsBody physicsBody && section.Flag("CameraTarget"))
        {
            world.CameraTarget = physicsBody;
        }
    }

    /// <summary>
    /// Applies a placement's appearance settings shared by every sprite-based body, decorations
    /// included: light dimming and tint, color overrides and material.
    /// </summary>
    private static void ApplyAppearance(World2D world, Body2D body, ObjectSection section, double dimLight, LightColor? lightColor)
    {
        body.DimLight = dimLight;
        body.LightColor = lightColor;
        body.ForeColorOverride = IniValueParser.ParseColorCode(section.Values.TryGetValue("ForegroundColor", out var foreColorText) ? foreColorText : null);
        body.BackColorOverride = ReadBackColorOverride(world, section);
        ApplyMaterial(world, body, section);
    }

    /// <summary>
    /// Reads a placement's <c>BackgroundColor</c> override: a single-character color code, the word
    /// <c>None</c> (no fill, see <see cref="IniValueParser.NoFillColorCode"/>), or the
    /// word <c>WorldBackdrop</c>, which uses the world's own <c>WorldBackdrop</c> so the cell shows the
    /// world's backdrop. It is rejected when the world sets no <c>WorldBackdrop</c>.
    /// </summary>
    private static char? ReadBackColorOverride(World2D world, ObjectSection section)
    {
        section.Values.TryGetValue("BackgroundColor", out var text);
        if (!string.Equals(text?.Trim(), "WorldBackdrop", StringComparison.OrdinalIgnoreCase))
        {
            return IniValueParser.ParseBackColorCode(text);
        }

        return world.WorldBackdrop
            ?? throw section.Error("has 'BackgroundColor = WorldBackdrop' but the world sets no 'WorldBackdrop' in its [Colors] section");
    }

    /// <summary>
    /// Reads the game's gear slots from <c>Global/Settings.ini</c> <c>[Gear]</c>: one line per slot,
    /// <c>Name = Asset</c>, in the order listed; each asset supplies an <c>icon</c> clip.
    /// A slot that is not listed or commented out does not exist, so items for it cannot be picked up.
    /// </summary>
    internal static List<Gear2D> ParseGearSlots(IniDocument globalSettings)
    {
        var slots = new List<Gear2D>();
        foreach (var (name, value) in globalSettings.Section("Gear"))
        {
            var assetName = value.Trim();
            if (string.IsNullOrWhiteSpace(name) || assetName.Length == 0 || assetName.Contains(':'))
            {
                throw new FormatException($"Global settings [Gear] '{name}' needs a sprite asset name; its 'icon' clip is used automatically.");
            }

            slots.Add(new Gear2D(name.Trim(), assetName, "icon"));
        }

        return slots;
    }

    /// <summary>
    /// Configures <see cref="Player"/> from its placement: spawn position, effect clips, lives,
    /// health, material and the player-only movement overrides.
    /// </summary>
    private static void SpawnPlayer(World2D world, ObjectSection section, SpriteAsset sprite, Vector2D position, EffectClips effects)
    {
        var player = world.Player;
        player.Spawn(sprite);
        player.Position = position;
        world.PlayerSpawnPosition = position;
        world._defaultEntryPosition = position;
        player.HurtEffectClipName = effects.Hurt;
        player.HurtSoundName = section.Text("HurtSound");
        player.KillSoundName = section.Text("KillSound");
        player.CheckpointReachedEffectClipName = effects.CheckpointReached;
        player.WorldEndReachedEffectClipName = effects.WorldEndReached;
        player.DiedEffectClipName = effects.Died;
        player.HealedEffectClipName = effects.Healed;
        player.ExtraLifeEffectClipName = effects.ExtraLife;
        player.ExtraLifeSoundName = section.Text("ExtraLifeSound");
        player.PortalEnteredEffectClipName = effects.PortalEntered;
        player.PortalEnteredSoundName = section.Text("PortalEnteredSound");
        player.PortalArrivedEffectClipName = effects.PortalArrived;
        player.PortalArrivedSoundName = section.Text("PortalArrivedSound");
        player.Lives = world.StartingLives;
        player.Health = GameDefaults.PlayerFullHealth;
        player.Recovery.DurationSeconds = section.FiniteNonNegativeNumber("RecoverySeconds") ?? GameDefaults.DefaultPlayerRecoverySeconds;
        ApplyMaterial(world, player, section);
        player.MotorForceMultiplier = section.Number("MotorForceMultiplier") ?? player.MotorForceMultiplier;
        player.WalkSpeed = section.Number("WalkSpeed") ?? player.WalkSpeed;
        player.CrawlSpeed = section.Number("CrawlSpeed") ?? player.CrawlSpeed;
        if (section.Values.TryGetValue("AllowedMovement", out var movementText))
        {
            var movements = new HashSet<string>(movementText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.OrdinalIgnoreCase);
            if (movements.Count == 0 || movements.Any(movement => !Player2D.RequiredPoses.Contains(movement, StringComparer.OrdinalIgnoreCase)))
            {
                throw section.Error("requires 'AllowedMovement' to list known movement names");
            }
            player.AllowedMovement = movements;
        }
        player.FallDamage = section.FiniteNonNegativeNumber("FallDamage") ?? GameDefaults.DefaultFallDamage;
        player.FallDamageImpactSpeed = section.NonNegativeNumber("FallDamageImpactSpeed") ?? GameDefaults.DefaultFallDamageImpactSpeed;
        player.StompDamage = section.FiniteNonNegativeNumber("StompDamage") ?? GameDefaults.DefaultStompDamage;

        if (section.Flag("CameraTarget"))
        {
            world.CameraTarget = player;
        }
    }

    /// <summary>
    /// Resolves a body's physical properties from its material - the placement's <c>Material</c>
    /// if set, otherwise the initial clip's default or the sprite's default - with <c>Density</c>,
    /// <c>Friction</c>, <c>Restitution</c> and <c>Hardness</c> independently overridable by the placement.
    /// Mass (see <see cref="Body2D.Mass"/>) always follows from Density times footprint.
    /// </summary>
    private static void ApplyMaterial(World2D world, Body2D body, ObjectSection section)
    {
        var materialOverride = section.Text("Material");
        var materialName = materialOverride ?? body.MaterialName;
        if (materialName is not null && !world.Materials.Contains(materialName))
        {
            throw section.Error(materialOverride is not null
                ? $"uses Material '{materialName}', which is not defined in MaterialLibrary.ini"
                : $"uses an asset whose DefaultMaterial '{materialName}' is not defined in MaterialLibrary.ini");
        }

        var material = world.Materials.Get(materialName);
        if (body.Sprite.MaterialChar is not null && material.Character is null)
        {
            throw section.Error($"uses an asset drawn with MaterialChar, but its material '{materialName ?? "(none)"}' has no Character in MaterialLibrary.ini");
        }

        body.Density = section.Number("Density") ?? material.Density;
        body.Friction = section.Number("Friction") ?? material.Friction;
        body.Restitution = section.Number("Restitution") ?? material.Restitution;
        body.Hardness = section.Number("Hardness") is { } hardness && hardness > 0 ? hardness : material.Hardness;
        body.Viscosity = material.Viscosity;

        // Keeps the renderer's material colors in line with the overriding material.
        if (materialOverride is not null)
        {
            body.MaterialName = materialOverride;
        }
    }

    /// <summary>
    /// The surface velocity from <c>ConveyorDirection</c>/<c>ConveyorSpeed</c> (see
    /// <see cref="Body2D.ConveyorVelocity"/>), or zero for a placement with neither. A direction
    /// without a speed uses <see cref="GameDefaults.DefaultConveyorSpeed"/>; a speed without a
    /// direction takes the direction from the clip name's <c>_left</c>/<c>_right</c>/<c>_up</c>/<c>_down</c> suffix.
    /// </summary>
    private static Vector2D ReadConveyorVelocity(ObjectSection section, string clipName)
    {
        var speed = section.NonNegativeNumber("ConveyorSpeed");
        var direction = section.Direction("ConveyorDirection");
        if (direction is null && speed is not null)
        {
            direction = DirectionFromClipName(clipName)
                ?? throw section.Error("has 'ConveyorSpeed' but no 'ConveyorDirection', and its clip name does not end in _left, _right, _up or _down");
        }

        if (direction is not { } conveyorDirection)
        {
            return default;
        }

        var conveyorSpeed = speed ?? GameDefaults.DefaultConveyorSpeed;
        return new Vector2D(conveyorDirection.X * conveyorSpeed, conveyorDirection.Y * conveyorSpeed);
    }

    /// <summary>Configures a dynamic body's patrol from its placement, if it patrols (see <see cref="ReadPatrolRoute"/>).</summary>
    private static void ConfigureDynamicPatrol(World2D world, DynamicObject2D body, ObjectSection section)
    {
        if (ReadPatrolRoute(world, body, section) is not { } route)
        {
            return;
        }

        body.SetPatrol(
            patrolMinX: route.MinX,
            patrolMaxX: route.MaxX,
            cruiseSpeedX: section.FiniteNonNegativeNumber("PatrolCruiseSpeedX") ?? GameDefaults.PatrolCruiseSpeed,
            patrolMinY: route.MinY,
            patrolMaxY: route.MaxY,
            cruiseSpeedY: section.FiniteNonNegativeNumber("PatrolCruiseSpeedY") ?? GameDefaults.PatrolCruiseSpeed,
            forceMultiplierX: section.FiniteNonNegativeNumber("PatrolForceMultiplierX") ?? GameDefaults.PatrolForceMultiplier,
            forceMultiplierY: section.FiniteNonNegativeNumber("PatrolForceMultiplierY") ?? GameDefaults.PatrolForceMultiplier,
            initialDirectionRight: route.TowardMaxX,
            initialDirectionDown: route.TowardMaxY,
            maxForceX: section.NonNegativeNumber("PatrolMaxForceX") ?? GameDefaults.DefaultPatrolMaxForceX,
            maxForceY: section.NonNegativeNumber("PatrolMaxForceY") ?? GameDefaults.DefaultPatrolMaxForceY,
            stayOnPlatform: section.Flag("PatrolStayOnPlatform"),
            blockedTurnTime: section.NonNegativeNumber("PatrolBlockedTurnTime") ?? GameDefaults.DefaultPatrolBlockedTurnTime);
    }

    /// <summary>Configures a kinematic body's patrol from its placement, if it patrols (see <see cref="ReadPatrolRoute"/>).</summary>
    private static void ConfigureKinematicPatrol(World2D world, KinematicObject2D body, ObjectSection section)
    {
        if (ReadPatrolRoute(world, body, section) is not { } route)
        {
            return;
        }

        body.SetPatrol(
            patrolMinX: route.MinX,
            patrolMaxX: route.MaxX,
            patrolSpeedX: section.FiniteNonNegativeNumber("PatrolSpeedX") ?? GameDefaults.PatrolCruiseSpeed,
            patrolMinY: route.MinY,
            patrolMaxY: route.MaxY,
            patrolSpeedY: section.FiniteNonNegativeNumber("PatrolSpeedY") ?? GameDefaults.PatrolCruiseSpeed,
            initialDirectionTowardMaxX: route.TowardMaxX,
            initialDirectionTowardMaxY: route.TowardMaxY);
    }

    /// <summary>
    /// Reads a placement's patrol route, or null if it doesn't patrol. A placement patrols when
    /// <c>Patrol = true</c>, or when it sets any of <c>PatrolMinX</c>/<c>PatrolMaxX</c>/<c>PatrolMinY</c>/<c>PatrolMaxY</c>
    /// without <c>Patrol = false</c>. An axis with either bound set is patrolled, a missing bound
    /// defaulting to that world edge; with no bounds at all the body patrols the full world width.
    /// </summary>
    private static PatrolRoute? ReadPatrolRoute(World2D world, Body2D body, ObjectSection section)
    {
        var minX = section.FiniteNonNegativeNumber("PatrolMinX");
        var maxX = section.FiniteNonNegativeNumber("PatrolMaxX");
        var minY = section.FiniteNonNegativeNumber("PatrolMinY");
        var maxY = section.FiniteNonNegativeNumber("PatrolMaxY");
        var hasX = minX is not null || maxX is not null;
        var hasY = minY is not null || maxY is not null;

        if (!(section.OptionalFlag("Patrol") ?? (hasX || hasY)))
        {
            return null;
        }

        if (!hasX && !hasY)
        {
            hasX = true;
        }

        var route = new PatrolRoute(
            hasX ? minX ?? 0.0 : null,
            hasX ? maxX ?? world.WidthCells - body.Size.X : null,
            hasY ? minY ?? 0.0 : null,
            hasY ? maxY ?? world.HeightCells - body.Size.Y : null,
            section.TowardMax("PatrolInitialDirectionX", "Left", "Right"),
            section.TowardMax("PatrolInitialDirectionY", "Up", "Down"));

        if (route.MinX > route.MaxX)
        {
            throw section.Error($"has PatrolMinX {route.MinX} greater than PatrolMaxX {route.MaxX}");
        }

        if (route.MinY > route.MaxY)
        {
            throw section.Error($"has PatrolMinY {route.MinY} greater than PatrolMaxY {route.MaxY}");
        }

        return route;
    }

    /// <summary>
    /// The direction a <c>Left</c>/<c>Right</c>/<c>Up</c>/<c>Down</c> value names, as a unit vector.
    /// Y increases downward (see docs/Architecture.md's Coordinate System), so "Up" is -Y.
    /// </summary>
    private static Vector2D? ParseDirection(string text) => text.ToLowerInvariant() switch
    {
        "left" => new Vector2D(-1, 0),
        "right" => new Vector2D(1, 0),
        "up" => new Vector2D(0, -1),
        "down" => new Vector2D(0, 1),
        _ => null,
    };

    /// <summary>
    /// The direction a clip name's <c>_left</c>/<c>_right</c>/<c>_up</c>/<c>_down</c> suffix names,
    /// or null if it has none - the same suffixes sprite poses use for facing.
    /// </summary>
    private static Vector2D? DirectionFromClipName(string clipName)
    {
        var separator = clipName.LastIndexOf('_');
        return separator < 0 ? null : ParseDirection(clipName[(separator + 1)..]);
    }

    /// <summary>
    /// The parallax variants: the plain one, then the time-of-day ones in their daily order
    /// (<see cref="TimeOfDaySchedule.Periods"/>).
    /// </summary>
    private static readonly string[] ParallaxClips = ["Default", .. TimeOfDaySchedule.Periods];

    /// <summary>The time-of-day variant sets a world may have: just day and night, or all four.</summary>
    private static readonly string[] DayAndNightClips = ["Day", "Night"];

    /// <summary>Keys allowed in <c>[Parallax]</c> and, as per-variant overrides, in <c>[Parallax.{Variant}]</c>.</summary>
    private static readonly string[] ParallaxKeys = ["Speed", "Drift", "Backdrop", "FrameDurationSeconds", "Mode", "DefaultFrame", "Reverse"];

    /// <summary>One parallax variant's art files (null = missing), named after <see cref="FilePrefix"/>.</summary>
    private sealed record ParallaxFiles(string FilePrefix, string? Chars, string? Fore, string? Back);

    /// <summary>
    /// Builds the optional parallax layer from its art files and <c>[Parallax]</c> settings, or
    /// returns null when the world has no parallax files or settings. A world has either the plain
    /// variant (<c>_parallax_*</c>), or time-of-day variants (<c>_parallax_night_*</c> etc.) for
    /// exactly day and night or for all four periods, in which case a plain variant is ignored;
    /// any other set of time-of-day variants is an error. Every used variant is loaded, validated
    /// and retained for cycling. <c>[Parallax] Clip</c> selects the initial variant: <c>Auto</c>
    /// (the default) picks the plain variant, or else the variant for the local hour of
    /// <paramref name="clock"/> per <see cref="TimeOfDaySchedule"/>; naming a variant the world
    /// doesn't use is an error.
    /// </summary>
    private static ParallaxLayer? LoadParallaxLayer(
        World2D world, IniDocument settings, IniDocument globalSettings, IReadOnlyDictionary<string, ParallaxFiles> files, TimeProvider clock)
    {
        var worldName = world.WorldName;
        var variantSections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var sectionName in settings.SectionNames)
        {
            if (!sectionName.StartsWith("Parallax.", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var clip = TimeOfDaySchedule.Periods.FirstOrDefault(name => name.Equals(sectionName["Parallax.".Length..], StringComparison.OrdinalIgnoreCase))
                ?? throw new FormatException(
                    $"World '{worldName}' has unknown section [{sectionName}]; use {string.Join(", ", TimeOfDaySchedule.Periods.Select(period => $"[Parallax.{period}]"))}.");
            variantSections[clip] = sectionName;
        }

        foreach (var period in TimeOfDaySchedule.Periods)
        {
            var periodFiles = files[period];
            if (periodFiles.Chars is null && ((periodFiles.Fore ?? periodFiles.Back) is not null || variantSections.ContainsKey(period)))
            {
                throw new FormatException(
                    $"World '{worldName}' has {periodFiles.FilePrefix} colors or [Parallax.{period}] settings but no {periodFiles.FilePrefix}_characters.txt.");
            }
        }

        var timeOfDayClips = TimeOfDaySchedule.Periods.Where(period => files[period].Chars is not null).ToList();
        var isDayAndNight = timeOfDayClips.SequenceEqual(DayAndNightClips);
        if (timeOfDayClips.Count is not 0 && !isDayAndNight && timeOfDayClips.Count != TimeOfDaySchedule.Periods.Count)
        {
            throw new FormatException(
                $"World '{worldName}' has parallax versions for {string.Join(", ", timeOfDayClips)} only; "
                + $"give it versions for both Day and Night, or for all of {string.Join(", ", TimeOfDaySchedule.Periods)}.");
        }

        // Time-of-day variants take over from a plain one, which is then ignored.
        List<string> usedClips = timeOfDayClips.Count > 0 ? timeOfDayClips : files["Default"].Chars is not null ? ["Default"] : [];
        if (usedClips.Count == 0)
        {
            var hasSettings = settings.SectionNames.Contains("Parallax", StringComparer.OrdinalIgnoreCase);
            if (hasSettings || (files["Default"].Fore ?? files["Default"].Back) is not null)
            {
                throw new FormatException(
                    $"World '{worldName}' has parallax settings or color files but no parallax characters file: add {files["Default"].FilePrefix}_characters.txt, "
                    + $"or day and night versions such as {files["Night"].FilePrefix}_characters.txt.");
            }
            return null;
        }

        ValidateParallaxKeys(worldName, settings, "Parallax", allowClip: true);
        foreach (var sectionName in variantSections.Values)
        {
            ValidateParallaxKeys(worldName, settings, sectionName, allowClip: false);
        }

        var variants = usedClips.ToDictionary(
            clip => clip,
            clip => BuildParallaxVariant(world, settings, clip, files[clip], variantSections.GetValueOrDefault(clip)),
            StringComparer.OrdinalIgnoreCase);
        world.ParallaxVariants = [.. usedClips.Select(clip => variants[clip])];

        // Read even when the world has no time-of-day variant, so a broken schedule shows up in any parallax world.
        var schedule = TimeOfDaySchedule.Parse(globalSettings);
        var clipText = settings.TryGetValue("Parallax", "Clip")?.Trim();
        if (clipText is null || clipText.Equals("Auto", StringComparison.OrdinalIgnoreCase))
        {
            var hour = clock.GetLocalNow().Hour;
            return timeOfDayClips.Count == 0 ? variants["Default"]
                : isDayAndNight ? variants[schedule.DayOrNightForHour(hour)]
                : variants[schedule.PeriodForHour(hour)];
        }

        return variants.GetValueOrDefault(clipText)
            ?? throw new FormatException(
                $"World '{worldName}' [Parallax] Clip '{clipText}' must be Auto or one of the parallax versions this world has: {string.Join(", ", usedClips)}.");
    }

    private static void ValidateParallaxKeys(string worldName, IniDocument settings, string sectionName, bool allowClip)
    {
        foreach (var key in settings.Section(sectionName).Keys)
        {
            if (!ParallaxKeys.Contains(key, StringComparer.OrdinalIgnoreCase)
                && !(allowClip && (key.Equals("Clip", StringComparison.OrdinalIgnoreCase) || key.Equals("Source", StringComparison.OrdinalIgnoreCase))))
            {
                throw new FormatException(
                    $"World '{worldName}' [{sectionName}] has unknown key '{key}'; use {(allowClip ? "Source, Clip, " : string.Empty)}{string.Join(", ", ParallaxKeys)}.");
            }
        }
    }

    /// <summary>
    /// Builds one parallax variant. Its settings come from <paramref name="variantSection"/>
    /// (e.g. <c>[Parallax.Night]</c>), falling back key by key to <c>[Parallax]</c> and then the defaults.
    /// </summary>
    private static ParallaxLayer BuildParallaxVariant(World2D world, IniDocument settings, string clip, ParallaxFiles files, string? variantSection)
    {
        var worldName = world.WorldName;
        string? Value(string key) =>
            (variantSection is null ? null : settings.TryGetValue(variantSection, key)) ?? settings.TryGetValue("Parallax", key);
        FormatException Invalid(string key, string text, string requirement) =>
            new($"World '{worldName}' parallax {clip} {key} '{text}' {requirement}.");

        var charFrames = AssetTextReader.ParseCharsLayer(files.Chars!, world.EmptyChar);
        if (charFrames.Count == 0 || charFrames[0].Length == 0)
        {
            throw new FormatException($"World '{worldName}' {files.FilePrefix}_characters.txt is empty.");
        }
        var height = charFrames[0].GetLength(0);
        var width = charFrames[0].GetLength(1);
        if (charFrames.Any(frame => frame.GetLength(0) != height || frame.GetLength(1) != width))
        {
            throw new FormatException($"World '{worldName}' {files.FilePrefix}_characters.txt frames must all be the same size.");
        }
        if (height > world.HeightCells)
        {
            throw new FormatException($"World '{worldName}' {files.FilePrefix}_characters.txt is {height} rows high, taller than the world's {world.HeightCells} rows.");
        }

        var speed = GameDefaults.ParallaxSpeed;
        if (Value("Speed") is { } speedText
            && (!IniValueParser.TryParseDouble(speedText, out speed) || !double.IsFinite(speed) || speed < 0 || speed > 1))
        {
            throw Invalid("Speed", speedText, "must be a number from 0 to 1");
        }

        var drift = 0.0;
        if (Value("Drift") is { } driftText && (!IniValueParser.TryParseDouble(driftText, out drift) || !double.IsFinite(drift)))
        {
            throw Invalid("Drift", driftText, "must be a number of cells per second");
        }

        string? backdropColor = null;
        if (Value("Backdrop") is { } backdropText)
        {
            var code = backdropText.Trim();
            backdropColor = (code.Length == 1 ? world.Palette.TryGetColor(code[0]) : null)
                ?? throw Invalid("Backdrop", backdropText, "must be one color code from the color palette");
        }

        double? frameDurationSeconds = null;
        if (Value("FrameDurationSeconds") is { } durationText)
        {
            if (!IniValueParser.TryParseDouble(durationText, out var duration) || !double.IsFinite(duration) || duration <= 0)
            {
                throw Invalid("FrameDurationSeconds", durationText, "must be a number of seconds above 0");
            }
            frameDurationSeconds = duration;
        }

        var mode = AnimationMode.Loop;
        if (Value("Mode") is { } modeText
            && (!Enum.TryParse(modeText, ignoreCase: true, out mode) || !Enum.IsDefined(mode) || int.TryParse(modeText, out _)))
        {
            throw Invalid("Mode", modeText, $"must be {string.Join(", ", Enum.GetNames<AnimationMode>())}");
        }

        var defaultFrame = 0;
        if (Value("DefaultFrame") is { } defaultFrameText
            && (!IniValueParser.TryParseInt(defaultFrameText, out defaultFrame) || defaultFrame < 0 || defaultFrame >= charFrames.Count))
        {
            throw Invalid("DefaultFrame", defaultFrameText, $"must be a frame number from 0 to {charFrames.Count - 1}");
        }

        var reverse = false;
        if (Value("Reverse") is { } reverseText && !bool.TryParse(reverseText, out reverse))
        {
            throw Invalid("Reverse", reverseText, "must be true or false");
        }

        var foreFrames = AssetTextReader.ParseSecondaryLayer(files.Fore, charFrames, world.EmptyChar);
        var backFrames = AssetTextReader.ParseSecondaryLayer(files.Back, charFrames, world.EmptyChar);
        return new ParallaxLayer
        {
            Clip = clip,
            Frames = [.. charFrames.Select((chars, index) => new ParallaxFrame
            {
                Chars = chars,
                ForeColors = PrecomputeLayerColors(foreFrames[index], world.Palette, world.EmptyChar, GlyphBuilder.DefaultForeColor, world.DefaultForeColor),
                BackColors = PrecomputeLayerColors(backFrames[index], world.Palette, world.EmptyChar, hardcodedFallback: null, world.DefaultBackColor),
            })],
            BackdropColor = backdropColor,
            Speed = speed,
            Drift = drift,
            FrameDurationSeconds = frameDurationSeconds,
            AnimationMode = mode,
            DefaultFrame = defaultFrame,
            Reverse = reverse,
        };
    }

    /// <summary>
    /// Resolves every cell of a background/foreground color-code layer against <paramref name="palette"/>
    /// once at load time, producing the fully-resolved color grid consumed directly by
    /// <see cref="Rendering.WorldRenderer"/> - see <see cref="BackgroundForeColors"/>.
    /// </summary>
    private static string?[,] PrecomputeLayerColors(char[,] codes, ColorPalette palette, char emptyChar, string? hardcodedFallback, char? worldDefault)
    {
        var height = codes.GetLength(0);
        var width = codes.GetLength(1);
        var resolved = new string?[height, width];

        for (var row = 0; row < height; row++)
        {
            for (var col = 0; col < width; col++)
            {
                var code = GlyphBuilder.NullIfEmpty(codes[row, col], emptyChar);
                resolved[row, col] = GlyphBuilder.ResolveColor(palette, hardcodedFallback, code, worldDefault);
            }
        }

        return resolved;
    }

    /// <summary>A patrol route as passed to <c>SetPatrol</c>: per-axis bounds (null = not patrolled) and optional starting directions.</summary>
    private readonly record struct PatrolRoute(double? MinX, double? MaxX, double? MinY, double? MaxY, bool? TowardMaxX, bool? TowardMaxY);

    /// <summary>The effect clips a placement names; all null for a materials-only object.</summary>
    private sealed record EffectClips(string? Effect, string? Hurt, string? CheckpointReached, string? WorldEndReached, string? Died, string? Healed, string? ExtraLife, string? PortalEntered, string? PortalArrived)
    {
        public static readonly EffectClips None = new(null, null, null, null, null, null, null, null, null);

        public static EffectClips Read(ObjectSection section) => new(
            section.Text("EffectClip"),
            section.Text("HurtEffectClip"),
            section.Text("CheckpointReachedEffectClip"),
            section.Text("WorldEndReachedEffectClip"),
            section.Text("DiedEffectClip"),
            section.Text("HealedEffectClip"),
            section.Text("ExtraLifeEffectClip"),
            section.Text("PortalEnteredEffectClip"),
            section.Text("PortalArrivedEffectClip"));

        public IEnumerable<string> Names => new[] { Effect, Hurt, CheckpointReached, WorldEndReached, Died, Healed, ExtraLife, PortalEntered, PortalArrived }.OfType<string>();
    }

    /// <summary>
    /// One object section of a world's objects.ini with typed key readers. Optional flags and
    /// tuning numbers fall back to their default when absent or unreadable; keys whose value
    /// decides an object's shape, direction or patrol (Span, Width, Height, directions, conveyor and
    /// flow speeds, patrol bounds/speeds/forces) reject an unreadable value with an error naming the
    /// section and world.
    /// </summary>
    private readonly record struct ObjectSection(IReadOnlyDictionary<string, string> Values, string Name, string WorldName)
    {
        /// <summary>The trimmed value of <paramref name="key"/>, or null when absent or blank.</summary>
        public string? Text(string key) =>
            Values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

        public string Required(string key) => Text(key) ?? throw Error($"is missing required key '{key}'");

        public bool Flag(string key, bool fallback = false) => OptionalFlag(key) ?? fallback;

        public bool? OptionalFlag(string key) => bool.TryParse(Text(key), out var value) ? value : null;

        public double? Number(string key) => IniValueParser.TryParseDouble(Text(key), out var value) ? value : null;

        public double? NonNegativeNumber(string key)
        {
            var text = Text(key);
            if (text is null)
            {
                return null;
            }

            return IniValueParser.TryParseDouble(text, out var value) && value >= 0
                ? value
                : throw Error($"has invalid '{key}' value '{text}' (expected a number, 0 or more)");
        }

        /// <summary>Like <see cref="NonNegativeNumber"/> but also rejects Infinity - for values that must be an actual amount (patrol bounds, speeds, multipliers).</summary>
        public double? FiniteNonNegativeNumber(string key)
        {
            var text = Text(key);
            if (text is null)
            {
                return null;
            }

            return IniValueParser.TryParseDouble(text, out var value) && value >= 0 && double.IsFinite(value)
                ? value
                : throw Error($"has invalid '{key}' value '{text}' (expected a finite number, 0 or more)");
        }

        public int? PositiveInt(string key)
        {
            var text = Text(key);
            if (text is null)
            {
                return null;
            }

            return IniValueParser.TryParseInt(text, out var value) && value >= 1
                ? value
                : throw Error($"has invalid '{key}' value '{text}' (expected a whole number, 1 or more)");
        }

        public int? NonNegativeInt(string key)
        {
            var text = Text(key);
            if (text is null)
            {
                return null;
            }

            return IniValueParser.TryParseInt(text, out var value) && value >= 0
                ? value
                : throw Error($"has invalid '{key}' value '{text}' (expected a whole number, 0 or more)");
        }

        public Vector2D? Direction(string key)
        {
            var text = Text(key);
            if (text is null)
            {
                return null;
            }

            return ParseDirection(text) ?? throw Error($"has invalid '{key}' value '{text}' (expected Left, Right, Up or Down)");
        }

        /// <summary>
        /// Reads a starting-direction key: true for <paramref name="maxWord"/>, false for
        /// <paramref name="minWord"/>, null when absent.
        /// </summary>
        public bool? TowardMax(string key, string minWord, string maxWord)
        {
            var text = Text(key);
            if (text is null)
            {
                return null;
            }

            if (string.Equals(text, maxWord, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return string.Equals(text, minWord, StringComparison.OrdinalIgnoreCase)
                ? false
                : throw Error($"has invalid '{key}' value '{text}' (expected {minWord} or {maxWord})");
        }

        public FormatException Error(string problem) => new($"Section '{Name}' of world '{WorldName}' {problem}.");
    }
}
