namespace ASCII_Hero.Client.Game.Assets;

/// <summary>
/// Whether a sprite clip repeats horizontally or vertically. Optional section lengths preserve
/// fixed ends; otherwise the whole frame repeats. A placement's <c>Span</c> sets its total length
/// in cells.
/// </summary>
public enum TileAxis
{
    None,
    Horizontal,
    Vertical,
}

/// <summary>Fixed artwork and optional light-mask end lengths along a clip's tile axis.</summary>
public sealed record SpriteSectionLayout(int StartLength, int EndLength, int? LightStartLength = null, int? LightEndLength = null);

/// <summary>
/// How multi-frame clips advance through their frames over time. <see cref="Loop"/> cycles
/// sequentially (0,1,2,0,1,2,...); <see cref="PingPong"/> bounces back and forth (0,1,2,1,0,1,...);
/// <see cref="Once"/> advances sequentially like <see cref="Loop"/> but stops and holds on the
/// last frame instead of wrapping back to the first (e.g. a killed hazard crumbling down to its
/// final remains); <see cref="Off"/> disables playback entirely, holding on
/// <see cref="SpriteAsset.DefaultFrame"/> forever even though the clip has multiple frames (e.g.
/// a dead/inanimate variant of an otherwise-animated asset).
/// </summary>
public enum AnimationMode
{
    Loop,
    PingPong,
    Off,
    Once,
}

/// <summary>One drawable/collidable frame of a sprite clip: char/fore/back grids.</summary>
public class SpriteFrame
{
    public required char[,] Chars { get; init; }
    public required char[,] Fore { get; init; }
    public required char[,] Back { get; init; }

    /// <summary>Optional independently sized light mask: 0 is no effect, 1-10 represent 10-100% light.</summary>
    public byte[,]? Light { get; init; }

    public int Width => Chars.GetLength(1);
    public int Height => Chars.GetLength(0);
}

/// <summary>One named clip (e.g. "walk_idle", "walk_left") of a sprite asset, made up of one or more frames.</summary>
public class SpriteClip
{
    public required string Name { get; init; }
    public required IReadOnlyList<SpriteFrame> Frames { get; init; }

    /// <summary>Whether this clip's facing opts into vertical light smoothing.</summary>
    public bool VerticalSmoothing { get; init; }

    /// <summary>Optional material default for objects spawned with this clip.</summary>
    public string? DefaultMaterial { get; init; }

    /// <summary>
    /// Duration each frame of this clip displays before advancing to the next, in seconds. Null
    /// means this clip does not animate (the frame set at spawn stays active forever). Only
    /// meaningful when the clip has more than one frame. Resolved per-clip from an optional
    /// <c>[Animation.{clipName}] </c> section, falling back to the asset-wide <c>[Animation]</c>
    /// section.
    /// </summary>
    public double? FrameDurationSeconds { get; init; }

    /// <summary>
    /// Distance, in cells, the body travels per frame step - makes this clip travel-driven
    /// instead of time-driven, so its frames keep pace with actual movement (legs with the
    /// ground, a rope's strand with the rope's own running speed). Travel is measured by
    /// <see cref="World.Body2D.AdvanceAnimation"/> along <see cref="Facing"/>'s axis, relative to
    /// whatever the body moves against. Wins over <see cref="FrameDurationSeconds"/>, which stays the
    /// fallback for a body that has no travel to measure (see
    /// <see cref="World.Body2D.GetAnimationTravelVelocity"/>). Null means time-driven. Resolved
    /// per-clip the same way as <see cref="FrameDurationSeconds"/>.
    /// </summary>
    public double? CellsPerFrame { get; init; }

    /// <summary>
    /// The direction this clip's name declares by its suffix (<c>_left</c>/<c>_right</c>/<c>_up</c>/
    /// <c>_down</c>), or <see cref="Assets.Facing.Idle"/> for any other name. Picks the axis a
    /// travel-driven clip (<see cref="CellsPerFrame"/>) measures travel along.
    /// </summary>
    public Facing Facing { get; init; }

    /// <summary>How this clip cycles through its frames. Defaults to Loop.</summary>
    public AnimationMode AnimationMode { get; init; } = AnimationMode.Loop;

    /// <summary>Whether playback initially advances toward lower frame indices.</summary>
    public bool Reverse { get; init; }

    /// <summary>
    /// Optional total playing time, in seconds, when this clip is spawned as an effect
    /// (<see cref="World.EffectInstance2D"/>) - replaces the default of frame count times
    /// <see cref="FrameDurationSeconds"/>, so e.g. a looping effect can run longer than one pass.
    /// Null means the default applies. Ignored for any clip not played as an effect.
    /// </summary>
    public double? EffectDurationSeconds { get; init; }

    /// <summary>
    /// Cell offset (from <c>[Animation.{clipName}] OffsetX</c>/<c>OffsetY</c>) of this clip's
    /// effect relative to the body it plays for, e.g. <c>OffsetY = -2</c> to show it above the
    /// player. Defaults to 0. Ignored for any clip not played as an effect.
    /// </summary>
    public int EffectOffsetX { get; init; }

    /// <inheritdoc cref="EffectOffsetX"/>
    public int EffectOffsetY { get; init; }

    /// <summary>Explicit normal-color phase, distinct from an absent tint setting.</summary>
    public const char NormalTintColor = '\0';

    /// <summary>
    /// Optional first tint phase from <c>[Animation.{clipName}] TintColor</c>. A phase is a palette
    /// code or <see cref="NormalTintColor"/>; null means that no tint is configured.
    /// </summary>
    public char? TintColor { get; init; }

    /// <summary>Optional second tint phase, from <c>TintAlternateColor</c>.</summary>
    public char? TintAlternateColor { get; init; }

    /// <summary>Optional third tint phase, from <c>TintThirdColor</c>.</summary>
    public char? TintThirdColor { get; init; }

    /// <summary>How long each tint phase lasts, in seconds, from <c>TintBlinkSeconds</c>.</summary>
    public double? TintBlinkSeconds { get; init; }

    /// <summary>Returns the tint at the given elapsed time, or null for normal colors.</summary>
    public char? TintAt(double elapsedSeconds)
    {
        var tint = TintColor;
        if (TintAlternateColor is not null && TintBlinkSeconds is { } blinkSeconds)
        {
            var phase = (int)(elapsedSeconds / blinkSeconds) % (TintThirdColor is null ? 2 : 3);
            tint = phase switch
            {
                1 => TintAlternateColor,
                2 => TintThirdColor,
                _ => TintColor,
            };
        }
        return tint == NormalTintColor ? null : tint;
    }

    /// <summary>
    /// The frame index this clip starts at when spawned, e.g. a "Center" frame in a
    /// Left/Center/Right clip so PingPong mode bounces symmetrically (Center, Right, Center,
    /// Left, ...). When unspecified, the loader uses the last frame for reversed clips and 0 otherwise.
    /// </summary>
    public int DefaultFrame { get; init; }

    /// <summary>
    /// Whether (and how) this clip's frames can be repeated to build a longer platform/wall/beam.
    /// Resolved per-clip from an optional <c>[Layout.{clipName}]</c> section, falling back to the
    /// asset-wide <c>[Layout]</c> section, so one asset can hold e.g. a horizontal and a vertical
    /// variant that tile along different axes.
    /// </summary>
    public TileAxis TileAxis { get; init; } = TileAxis.None;

    /// <summary>Optional fixed ends surrounding the repeatable part of this clip.</summary>
    public SpriteSectionLayout? SectionLayout { get; init; }

    /// <summary>
    /// This clip's own light mask offset from <c>[Light.{clipName}] OffsetX</c>/<c>OffsetY</c>; null
    /// follows the asset-wide <see cref="SpriteAsset.LightOffsetX"/>/<see cref="SpriteAsset.LightOffsetY"/>.
    /// </summary>
    public int? LightOffsetX { get; init; }
    public int? LightOffsetY { get; init; }

    /// <summary>
    /// This clip's own light origin from <c>[Light.{clipName}] OriginX</c>/<c>OriginY</c>; null follows
    /// the asset-wide <see cref="SpriteAsset.LightOriginX"/>/<see cref="SpriteAsset.LightOriginY"/>.
    /// </summary>
    public double? LightOriginX { get; init; }
    public double? LightOriginY { get; init; }
}

/// <summary>
/// Which way a pose's clip should face: <see cref="Idle"/> is a pose's neutral orientation (facing
/// the viewer for a pose that moves horizontally, or whatever a pose's own neutral direction
/// is otherwise, e.g. facing the climbable while climbing); <see cref="Left"/>/<see cref="Right"/>/
/// <see cref="Up"/>/<see cref="Down"/> are directional variants. A pose can freely declare any
/// subset of these five - not just one axis - which is what a four-directional pose (e.g.
/// swimming) needs. See <see cref="PoseDefinition"/>.
/// </summary>
public enum Facing
{
    Idle,
    Left,
    Right,
    Up,
    Down,
}

/// <summary>
/// One named pose (e.g. "Walk", "Crawl", "Climb", "Swim") of a sprite asset, mapping each
/// <see cref="Facing"/> to the clip name that should be shown. Built from clip names' own
/// suffixes (<c>_idle</c>/<c>_left</c>/<c>_right</c>/<c>_up</c>/<c>_down</c>) rather than a fixed
/// position/count, so a pose can declare any subset of the five facings it actually needs - one
/// axis (e.g. `Left`/`Right` for walking), the other (e.g. `Up`/`Down` for climbing), or all four
/// at once (e.g. swimming). Any facing not declared by this pose falls back to
/// <see cref="IdleClip"/>.
/// </summary>
public class PoseDefinition
{
    public required string IdleClip { get; init; }

    /// <summary>
    /// Clips for non-idle facings this pose actually declared, keyed by <see cref="Facing"/>
    /// (never contains <see cref="Facing.Idle"/> - that's always <see cref="IdleClip"/>).
    /// </summary>
    public IReadOnlyDictionary<Facing, string> DirectionalClips { get; init; } = new Dictionary<Facing, string>();

    public string GetClipName(Facing facing) =>
        facing != Facing.Idle && DirectionalClips.TryGetValue(facing, out var clip) ? clip : IdleClip;
}

/// <summary>
/// A fully loaded sprite asset: every clip defined by its files, plus the resolved empty-char
/// used to interpret its grids. Produced by <see cref="SpriteLoader"/> from the on-disk asset
/// files.
/// </summary>
public class SpriteAsset
{
    public required string Name { get; init; }
    public required char EmptyChar { get; init; }

    /// <summary>
    /// Optional placeholder from this asset's <c>[Layout] MaterialChar</c> settings.ini key: any
    /// cell drawn with it is rendered with the body's material's own <c>Character</c> (so one
    /// drawing serves wooden, steel, stone... variants). Null when not set. Like any non-empty
    /// cell, a placeholder cell is solid.
    /// </summary>
    public char? MaterialChar { get; init; }

    public required IReadOnlyDictionary<string, SpriteClip> Clips { get; init; }

    /// <summary>Optional rules for this asset when carried as equipment.</summary>
    public EquipmentDefinition? Equipment { get; init; }

    /// <summary>Optional per-item resource and use capabilities.</summary>
    public ResourceDefinition? Resource { get; init; }
    public HealingDefinition? Healing { get; init; }
    public ThrustDefinition? Thrust { get; init; }
    public LightSourceDefinition? LightSource { get; init; }

    /// <summary>Top-left offset of every clip's light mask relative to its artwork, in world cells, unless a clip overrides it.</summary>
    public int LightOffsetX { get; init; }
    public int LightOffsetY { get; init; }

    /// <summary>The light mask offset that applies to <paramref name="clip"/>.</summary>
    public int LightOffsetXFor(SpriteClip clip) => clip.LightOffsetX ?? LightOffsetX;
    public int LightOffsetYFor(SpriteClip clip) => clip.LightOffsetY ?? LightOffsetY;

    /// <summary>
    /// Where the light shines from, in cells from the sprite's top-left (<c>[Light] OriginX</c>/<c>OriginY</c>),
    /// unless a clip overrides it; the opaque objects between it and a lit cell cast shadows. Null means the
    /// centre of the light mask on that axis.
    /// </summary>
    public double? LightOriginX { get; init; }
    public double? LightOriginY { get; init; }

    /// <summary>The light origin that applies to <paramref name="clip"/>; null means the centre of its mask.</summary>
    public double? LightOriginXFor(SpriteClip clip) => clip.LightOriginX ?? LightOriginX;
    public double? LightOriginYFor(SpriteClip clip) => clip.LightOriginY ?? LightOriginY;

    /// <summary>
    /// Color code (see <c>Global/ColorPalette.ini</c>) used for a cell whose own <c>_foregroundcolors.txt</c>
    /// (or <c>_backgroundcolors.txt</c>) is absent/empty at that position, from this asset's own
    /// <c>[Colors] DefaultForegroundColor</c>/<c>DefaultBackgroundColor</c> settings.ini keys. Null
    /// when not set, in which case rendering falls back further to the world's own default (see
    /// <see cref="World.World2D.DefaultForeColor"/>/<see cref="World.World2D.DefaultBackColor"/>) and
    /// finally to the hardcoded renderer default.
    /// </summary>
    public char? DefaultForeColor { get; init; }

    /// <summary>
    /// See <see cref="DefaultForeColor"/>. May be <see cref="IniValueParser.NoFillColorCode"/>
    /// (<c>DefaultBackgroundColor = None</c>): no fill, overriding the material and world defaults.
    /// </summary>
    public char? DefaultBackColor { get; init; }

    /// <summary>
    /// Material name from this asset's <c>[Physics] DefaultMaterial</c> settings.ini key (or the
    /// material a materials-only placement is built from), used for every body spawned from this
    /// asset unless its placement names its own <c>Material</c>. Null when not set.
    /// </summary>
    public string? DefaultMaterial { get; init; }

    /// <summary>
    /// Optional pose/facing metadata mapping each pose name (e.g. "Walk", "Crawl") to the clips
    /// shown for its facings. Supplied by explicit <c>[Poses]</c> or player loading conventions;
    /// null for other assets without pose metadata, which show the explicitly requested clip.
    /// </summary>
    public IReadOnlyDictionary<string, PoseDefinition>? Poses { get; init; }

    /// <summary>The pose active at spawn: explicit <c>[Poses] Default</c> or convention Walk. Null when <see cref="Poses"/> is null.</summary>
    public string? DefaultPose { get; init; }

    /// <summary>
    /// Optional sound (a <c>SoundLibrary.ini</c> name) played each time a moving clip of a pose
    /// advances to its next frame, keyed by pose name, from the asset's <c>[Sounds]</c> section.
    /// A pose without an entry is silent.
    /// </summary>
    public IReadOnlyDictionary<string, string> PoseSounds { get; init; } = new Dictionary<string, string>();

    public SpriteClip GetClip(string clipName) =>
        Clips.TryGetValue(clipName, out var clip)
            ? clip
            : throw new KeyNotFoundException($"Sprite '{Name}' has no clip named '{clipName}'.");

    internal static string PlayerArtworkClipName(string family, string pose, Facing facing) =>
        $"{family}_{(pose.Equals("Shimmy", StringComparison.OrdinalIgnoreCase) ? "climb_shimmy" : pose.ToLowerInvariant())}_{facing.ToString().ToLowerInvariant()}";

    private static readonly Facing[] ArtworkFacings = [Facing.Idle, Facing.Left, Facing.Right, Facing.Up, Facing.Down];

    public bool HasPlayerArtwork(string family, string pose)
    {
        foreach (var facing in ArtworkFacings)
        {
            if (Clips.ContainsKey(PlayerArtworkClipName(family, pose, facing)))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Missing equipment artwork falls back to the normal pose at the same facing, not the equipment's idle art.</summary>
    public string GetPlayerClipName(string pose, Facing facing, string? family)
    {
        var normalClip = GetClipName(pose, facing);
        var candidate = family is null ? null : PlayerArtworkClipName(family, pose, facing);
        return candidate is not null && Clips.ContainsKey(candidate) ? candidate : normalClip;
    }

    /// <summary>Resolves the clip name to show for a given pose/facing.</summary>
    public string GetClipName(string pose, Facing facing)
    {
        if (Poses is null)
        {
            throw new KeyNotFoundException($"Sprite '{Name}' has no [Poses] section defined.");
        }

        if (!Poses.TryGetValue(pose, out var poseDef))
        {
            throw new KeyNotFoundException($"Sprite '{Name}' has no pose named '{pose}'.");
        }

        return poseDef.GetClipName(facing);
    }
}

