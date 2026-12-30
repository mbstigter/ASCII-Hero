using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Rendering;

namespace ASCII_Hero.Client.Game.World;

/// <summary>Holds all entities that make up the current game state.</summary>
public partial class World2D
{
    public Player2D Player { get; } = new();

    /// <summary>
    /// The body the camera should follow. Defaults to <see cref="Player"/>, but a world can
    /// designate a different body instead (e.g. the bouncing ball in PhysicsTest1) by setting
    /// <c>CameraTarget = true</c> on that object's section in the world's objects.ini.
    /// </summary>
    public IPhysicsBody CameraTarget { get; set; } = null!;

    /// <summary>
    /// Every body in the world - static or moving, player or otherwise - as one generic
    /// collection. Systems (<see cref="Physics.PhysicsSystem"/>, <see cref="Physics.CollisionSystem"/>,
    /// <see cref="Rendering.WorldRenderer"/>) iterate this list and filter by capability
    /// interface (<see cref="IPhysicsBody"/>, <see cref="IHazardBody"/>, <see cref="ICollectableBody"/>)
    /// rather than by concrete type, so no system needs to know about every noun in the game.
    /// </summary>
    public List<Body2D> Objects { get; } = [];

    /// <summary>
    /// Purely visual placements (<see cref="BackgroundDecoration2D"/>, <see cref="ForegroundDecoration2D"/>),
    /// kept apart from <see cref="Objects"/> so physics and collision never iterate them. Only
    /// <see cref="Rendering.WorldRenderer"/>, <see cref="Rendering.AnimationSystem"/> and
    /// <see cref="Rendering.LightingRenderer"/> read this list; decorations are never removed.
    /// </summary>
    public List<Decoration2D> Decorations { get; } = [];

    private readonly List<Body2D> _pendingRemovals = [];

    /// <summary>
    /// Marks a body for removal from <see cref="Objects"/>, applied at the start of the next
    /// call to <see cref="ApplyPendingRemovals"/> rather than immediately, so callers iterating
    /// <see cref="Objects"/> (e.g. <see cref="Physics.CollisionSystem"/> resolving overlaps) never
    /// mutate the list they're enumerating. Safe to call more than once for the same body.
    /// </summary>
    public void QueueRemoval(Body2D body)
    {
        _pendingRemovals.Add(body);
    }

    /// <summary>Whether <paramref name="body"/> is queued via <see cref="QueueRemoval"/> and leaves the world at the next <see cref="ApplyPendingRemovals"/>.</summary>
    public bool IsQueuedForRemoval(Body2D body) => _pendingRemovals.Contains(body);

    /// <summary>
    /// Removes every body queued via <see cref="QueueRemoval"/> since the last call, e.g. a
    /// collectable picked up this frame. Called by the game loop after each physics substep
    /// (and after a player action that might queue a removal), once all systems that might
    /// queue a removal have run.
    /// </summary>
    public void ApplyPendingRemovals()
    {
        if (_pendingRemovals.Count == 0)
        {
            return;
        }

        foreach (var body in _pendingRemovals)
        {
            Objects.Remove(body);
        }

        // A sleeping body that touched a removed one may have lost its support (or a neighbour
        // holding it in place), so it is woken to fall/settle again - see Physics.SleepSystem.
        foreach (var body in Objects)
        {
            if (body.IsSleeping && _pendingRemovals.Exists(body.HasSurfaceContactWith))
            {
                body.Wake();
            }
        }

        _pendingRemovals.Clear();
    }

    /// <summary>
    /// Wakes every sleeping body. Called after a switch or gate changes state: that can open a
    /// gate under a resting body or start a flow around it, which a sleeping body would not notice
    /// by itself. State changes are rare, so waking everything is simpler than working out which
    /// bodies are affected - see Physics.SleepSystem.
    /// </summary>
    private void WakeAllSleepingBodies()
    {
        foreach (var body in Objects)
        {
            if (body.IsSleeping)
            {
                body.Wake();
            }
        }
    }

    /// <summary>
    /// Background layer of the world, purely visual - one glyph per world cell, sized to
    /// <see cref="WidthCells"/>/<see cref="HeightCells"/>. Optional: a world with no
    /// <c>{WorldName}_background_characters.txt</c> file gets an all-empty grid here (draws
    /// nothing).
    /// </summary>
    public char[,] BackgroundChars { get; private set; } = new char[0, 0];

    /// <summary>Foreground color code per background cell, same dimensions as <see cref="BackgroundChars"/>.</summary>
    public char[,] BackgroundFore { get; private set; } = new char[0, 0];

    /// <summary>Background (fill) color code per background cell, same dimensions as <see cref="BackgroundChars"/>.</summary>
    public char[,] BackgroundBack { get; private set; } = new char[0, 0];

    /// <summary>
    /// Optional foreground layer of the world, purely visual - drawn last, on top of every game
    /// object including foreground decorations (see <see cref="Rendering.WorldRenderer"/>), same dimensions as
    /// <see cref="BackgroundChars"/>. A world with no <c>{WorldName}_foreground_characters.txt</c>
    /// file gets an all-empty grid here, which draws nothing - this layer is entirely optional
    /// (e.g. prison bars, foliage overhang, anything meant to always sit above the player and
    /// every other object).
    /// </summary>
    public char[,] ForegroundChars { get; private set; } = new char[0, 0];

    /// <summary>Foreground color code per foreground cell, same dimensions as <see cref="ForegroundChars"/>.</summary>
    public char[,] ForegroundFore { get; private set; } = new char[0, 0];

    /// <summary>Background (fill) color code per foreground cell, same dimensions as <see cref="ForegroundChars"/>.</summary>
    public char[,] ForegroundBack { get; private set; } = new char[0, 0];

    /// <summary>
    /// Precomputed (resolved once at load time, see <see cref="PrecomputeLayerColors"/>) CSS
    /// foreground color for each <see cref="BackgroundChars"/> cell, or null for that cell's
    /// resolved default (see <see cref="Rendering.GlyphBuilder.BuildGlyph"/>). Background/
    /// foreground layers are purely static world data - the palette, per-cell color codes, and
    /// this world's own default color codes are all already final by the time <see cref="LoadAsync"/>
    /// returns - so resolving each cell's actual color once here, rather than every frame in
    /// <see cref="Rendering.WorldRenderer"/>, removes a palette lookup per visible background/
    /// foreground cell every frame with no behavior change. Empty cells are left null, same as
    /// the underlying character grid.
    /// </summary>
    public string?[,] BackgroundForeColors { get; private set; } = new string?[0, 0];

    /// <summary>See <see cref="BackgroundForeColors"/> - the background layer's resolved fill color.</summary>
    public string?[,] BackgroundBackColors { get; private set; } = new string?[0, 0];

    /// <summary>See <see cref="BackgroundForeColors"/>, for <see cref="ForegroundChars"/> instead.</summary>
    public string?[,] ForegroundForeColors { get; private set; } = new string?[0, 0];

    /// <summary>See <see cref="BackgroundForeColors"/>, for <see cref="ForegroundChars"/> instead.</summary>
    public string?[,] ForegroundBackColors { get; private set; } = new string?[0, 0];

    /// <summary>The optional far-away scenery strip behind the background layer; null when the world has none.</summary>
    public ParallaxLayer? Parallax { get; private set; }

    /// <summary>
    /// Every parallax variant loaded for this world: just Default, or the time-of-day ones in Dawn, Day, Dusk, Night order;
    /// temporary, for the debug key that cycles through them (<see cref="CycleParallax"/>).
    /// </summary>
    public IReadOnlyList<ParallaxLayer> ParallaxVariants { get; private set; } = [];

    /// <summary>Temporary debug aid: shows the next of <see cref="ParallaxVariants"/>, wrapping around.</summary>
    public void CycleParallax()
    {
        if (Parallax is null || ParallaxVariants.Count < 2)
        {
            return;
        }

        var index = ParallaxVariants.TakeWhile(variant => variant != Parallax).Count();
        Parallax = ParallaxVariants[(index + 1) % ParallaxVariants.Count];
    }

    /// <summary>"No cell here" marker used by this world's background/object grids.</summary>
    public char EmptyChar { get; private set; } = ' ';

    /// <summary>The resolved Global+World color palette, used to render every fore/back color code.</summary>
    public ColorPalette Palette { get; private set; } = null!;

    /// <summary>
    /// Color code (see <c>Global/ColorPalette.ini</c>) this world's own <c>[Colors]
    /// DefaultForegroundColor</c> settings.ini key resolves to, used by <see cref="Rendering.WorldRenderer"/>
    /// as the fallback for any cell (background or object) whose own color code is absent/empty
    /// and whose sprite has no own default either. Null when not set, in which case the
    /// hardcoded renderer default applies. See docs/AssetFormat.md §3.
    /// </summary>
    public char? DefaultForeColor { get; private set; }

    /// <summary>See <see cref="DefaultForeColor"/>. Only colors cells that draw a character; never empty cells (see <see cref="WorldBackdrop"/>).</summary>
    public char? DefaultBackColor { get; private set; }

    /// <summary>
    /// Color code from this world's <c>[Colors] WorldBackdrop</c> settings.ini key: the color the
    /// whole canvas is filled with before anything is drawn, so empty cells show it instead of
    /// black. It never colors drawn characters' cells.
    /// Null when not set (black). See docs/AssetFormat.md.
    /// </summary>
    public char? WorldBackdrop { get; private set; }

    /// <summary>
    /// Black backdrop opacity behind in-world interface items, as a percentage from the world's
    /// optional <c>[Colors] InterfaceBackdrop</c> setting. Defaults to 25; zero disables it.
    /// </summary>
    public double InterfaceBackdrop { get; private set; } = 25;

    /// <summary>
    /// The resolved Global+World material library. Each body resolves its
    /// <see cref="Body2D.Density"/>/<see cref="Body2D.Friction"/>/<see cref="Body2D.Restitution"/>
    /// from its sprite's <see cref="SpriteAsset.DefaultMaterial"/> or its placement's <c>Material</c>.
    /// </summary>
    public MaterialLibrary Materials { get; private set; } = null!;

    /// <summary>The resolved Global+World sound library; empty (silent) when no SoundLibrary.ini defines any sound.</summary>
    public SoundLibrary Sounds { get; private set; } = SoundLibrary.Empty;

    private readonly List<string> _pendingSounds = [];

    /// <summary>
    /// Queues a named sound (see <see cref="Sounds"/>) to be played by <see cref="GameLoop"/> at
    /// the end of the current frame. A null/empty name means "no sound configured" and is ignored,
    /// so callers can pass an object's optional sound name straight through. Game logic never
    /// touches audio output itself.
    /// </summary>
    public void PlaySound(string? soundName)
    {
        if (!string.IsNullOrEmpty(soundName))
        {
            _pendingSounds.Add(soundName);
        }
    }

    /// <summary>Returns and clears every sound queued via <see cref="PlaySound"/> since the last call.</summary>
    public IReadOnlyList<string> DrainPendingSounds()
    {
        if (_pendingSounds.Count == 0)
        {
            return [];
        }

        var drained = _pendingSounds.ToArray();
        _pendingSounds.Clear();
        return drained;
    }

    /// <summary>Gravity acceleration, in world cells per second squared.</summary>
    public double Gravity { get; private set; } = Constants.PhysicsConstants.DefaultGravity;

    /// <summary>
    /// The player's lives when this world is loaded - from this world's own <c>[World] Lives</c>
    /// settings.ini key, falling back to <see cref="GameDefaults.PlayerStartingLives"/>.
    /// </summary>
    public int StartingLives { get; private set; } = GameDefaults.PlayerStartingLives;

    /// <summary>Whether the world displays its player, gear and timer HUD boxes.</summary>
    public bool ShowHud { get; private set; } = true;

    /// <summary>Optional [World] Timer countdown; the game loop shares the main world's instance across portals.</summary>
    public WorldTimer? Timer { get; private set; }

    /// <summary>
    /// How many rings add one life - from <c>[World] RingsPerLife</c>, falling back to
    /// <see cref="GameDefaults.DefaultRingsPerLife"/>.
    /// </summary>
    public int RingsPerLife { get; private set; } = GameDefaults.DefaultRingsPerLife;

    /// <summary>Minimum score for a bronze completion medal, configurable in the world's [World] section.</summary>
    public int BronzeScoreThreshold { get; private set; } = GameDefaults.DefaultBronzeScore;

    /// <summary>Minimum score for a silver completion medal, configurable in the world's [World] section.</summary>
    public int SilverScoreThreshold { get; private set; } = GameDefaults.DefaultSilverScore;

    /// <summary>Minimum score for a gold completion medal, configurable in the world's [World] section.</summary>
    public int GoldScoreThreshold { get; private set; } = GameDefaults.DefaultGoldScore;

    /// <summary>Returns the medal earned by <paramref name="score"/> using this world's thresholds.</summary>
    public WorldCompletionRating GetCompletionRating(int score) =>
        score >= GoldScoreThreshold ? WorldCompletionRating.Gold
        : score >= SilverScoreThreshold ? WorldCompletionRating.Silver
        : score >= BronzeScoreThreshold ? WorldCompletionRating.Bronze
        : WorldCompletionRating.None;

    /// <summary>
    /// Width of the world, in cells - always derived from <c>_objects.txt</c>'s own content (the
    /// world's sole authoritative layout definition, along with <c>_objects.ini</c>), never from
    /// the purely-visual/optional background or foreground art layers.
    /// </summary>
    public int WidthCells { get; private set; }

    /// <summary>Height of the world, in cells - see <see cref="WidthCells"/> for how it's derived.</summary>
    public int HeightCells { get; private set; }

    /// <summary>
    /// The last <see cref="CollectableType.Checkpoint"/> collectable's position the player
    /// triggered, set by <see cref="Physics.CollisionSystem.ResolveHazardsAndCollectables"/>. Null
    /// until the first checkpoint is triggered. At respawn its X coordinate aligns with the
    /// player's occupied left edge; when null, <see cref="PlayerSpawnPosition"/> is used instead.
    /// </summary>
    public Vector2D? RespawnPoint { get; set; }

    /// <summary>
    /// The player's spawn position: recorded from its unnamed <c>Player</c> placement in
    /// <c>{World}_objects.ini</c> during <see cref="LoadAsync"/>, and replaced by the arrival point
    /// each time <see cref="EnterAt"/> is called. Used by <see cref="Respawn"/> as
    /// the fallback respawn position when <see cref="RespawnPoint"/> hasn't been set yet (no
    /// checkpoint reached).
    /// </summary>
    public Vector2D PlayerSpawnPosition { get; private set; }

    /// <summary>
    /// Set by <see cref="Physics.CollisionSystem.ResolveHazardsAndCollectables"/> when the player
    /// reaches a <see cref="CollectableType.WorldEnd"/> or loses their last health. While not
    /// <see cref="World.PendingTransition.None"/>, <see cref="GameLoop"/> freezes physics so the
    /// triggering effect and sound can play, then carries out the transition and resets this.
    /// </summary>
    public PendingTransition PendingTransition { get; set; }

    /// <summary>The world's folder name under <c>Assets/Worlds</c>, shared by its main world and sub-worlds.</summary>
    public string WorldName { get; private set; } = string.Empty;

    /// <summary>Which part of the world folder this is: 0 for the main world, 1 and up for its sub-worlds.</summary>
    public int SubWorld { get; private set; }

    private readonly Dictionary<string, Vector2D> _entries = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Where the unnamed <c>Player</c> placement is; <see cref="PlayerSpawnPosition"/> starts here but follows the last arrival point.</summary>
    private Vector2D _defaultEntryPosition;

    /// <summary>The named arrival points - the <c>Player</c> placements with an <c>Entry</c> key - by name. The unnamed placement is <see cref="PlayerSpawnPosition"/>.</summary>
    public IReadOnlyDictionary<string, Vector2D> Entries => _entries;

    /// <summary>
    /// The portal the player has just entered, set together with <see cref="World.PendingTransition.EnterWorld"/>
    /// by <see cref="Physics.InteractionHandler.OnPortalEntered"/> for <see cref="GameLoop"/> to carry out.
    /// </summary>
    public Portal2D? PendingPortal { get; set; }

    /// <summary>
    /// Puts the player at an arrival point: the named <paramref name="entry"/>, or the unnamed
    /// <c>Player</c> placement when it is null. The point also becomes the fallback respawn position
    /// (until a checkpoint is reached), so a player who dies right after arriving comes back where
    /// they arrived. Throws when the world has no such entry.
    /// </summary>
    public void EnterAt(string? entry)
    {
        if (Player.Sprite is null)
        {
            throw new FormatException($"World '{WorldName}' (sub-world {SubWorld}) has no player placement and cannot receive a player through a portal.");
        }

        var position = _defaultEntryPosition;
        if (entry is not null && !_entries.TryGetValue(entry, out position))
        {
            var available = _entries.Count == 0 ? "none" : string.Join(", ", _entries.Keys);
            throw new FormatException($"World '{WorldName}' (sub-world {SubWorld}) has no player entry '{entry}' (available: {available}).");
        }

        PlayerSpawnPosition = position;
        Player.Position = position;
        Player.Velocity = Vector2D.Zero;
        Player.Recovery.Clear();
        PendingTransition = World.PendingTransition.None;
        PendingPortal = null;
    }

    /// <summary>The player's collision rectangles grown by one cell on every side - "next to" for action key interactions.</summary>
    private List<Physics.Rect> PlayerReach() => [.. Player.CollisionRects
        .Select(rect => new Physics.Rect(rect.X - 1, rect.Y - 1, rect.Width + 2, rect.Height + 2))];

    /// <summary>
    /// Opens or closes one key-operated gate next to the player, if the player's
    /// <see cref="Player2D.SelectedGear"/> holds a <see cref="Key2D"/> with the gate's
    /// <see cref="Gate2D.LockName"/>: a closed gate opens, an open one closes, and the key's <c>UseSound</c>
    /// and the gate's <c>OperateSound</c> play together. A gate that
    /// would close on top of a solid moving body (the player included) stays open instead.
    /// "Next to" means within one cell of the player's collision shape.
    /// Returns whether a gate changed state. Called by <see cref="GameLoop"/> on an action key press.
    /// </summary>
    public bool TryOperateGate()
    {
        if (Player.SelectedGear is not { Count: > 0 } gear)
        {
            return false;
        }

        var reach = PlayerReach();

        foreach (var gate in Objects.OfType<Gate2D>())
        {
            if (gate.LockName is not { } lockName
                || !gate.CollisionRects.Any(gateRect => reach.Any(gateRect.Overlaps))
                || !gear.TryFind(item => item is Key2D key && string.Equals(key.LockName, lockName, StringComparison.OrdinalIgnoreCase), out var keyItem))
            {
                continue;
            }

            if (gate.IsOn && IsBlockedByMovingSolid(gate))
            {
                continue;
            }

            gate.Toggle();
            WakeAllSleepingBodies();
            PlaySound(((Key2D)keyItem).UseSoundName);
            PlaySound(gate.OperateSoundName);
            return true;
        }

        return false;
    }

    /// <summary>Whether a solid moving body overlaps the gate's closed shape.</summary>
    internal bool IsBlockedByMovingSolid(Gate2D gate)
    {
        var closedRects = gate.ClosedCollisionRects;
        return Objects.Any(body =>
            body.IsDynamic
            && !body.IsPassable
            && body.CollisionRects.Any(rect => closedRects.Any(rect.Overlaps)));
    }

    /// <summary>Toggles the selected portable light on a fresh Action1 press.</summary>
    public bool TryToggleLight()
    {
        if (Player.EquippedItem is not Collectable2D { Sprite.LightSource: not null } light
            || light.Resource is not { Remaining: > 0 })
        {
            return false;
        }
        light.SetLightOn(!light.IsLightOn);
        Player.UpdateAttachedEquipment();
        PlaySound(light.UseSoundName);
        return true;
    }

    /// <summary>Ticks loose and equipped lights in the active world, including offscreen drops but not hidden inventory.</summary>
    public void TickLights(double deltaSeconds)
    {
        if (PendingTransition != PendingTransition.None)
        {
            return;
        }
        foreach (var light in Objects.OfType<Collectable2D>())
        {
            if (!IsQueuedForRemoval(light))
            {
                light.TickLight(deltaSeconds);
            }
        }
        if (Player.EquippedItem is Collectable2D { IsLightOn: true } equipped)
        {
            equipped.TickLight(deltaSeconds);
            if (Player.SelectedGear is { } gear)
            {
                DiscardDepletedResource(gear, equipped);
            }
        }
    }

    /// <summary>Drops a non-refillable item when its resource has been depleted by use.</summary>
    public void DiscardDepletedResource(Gear2D gear, Collectable2D item)
    {
        if (item.Resource is not { Remaining: <= 0 } || item.Sprite.Resource?.ResourceType is not null)
        {
            return;
        }
        if (!gear.TryTake(candidate => ReferenceEquals(candidate, item), out _))
        {
            throw new InvalidOperationException("Depleted item is not in its gear slot.");
        }
        item.ShowWorldClip(Player.ResolvedFacing);
        var position = DropPosition(item);
        item.Drop(position, Player.Velocity);
        Objects.Add(item);
        Player.IsEquipmentActive = false;
        Player.UpdatePose();
    }

    // A resting player can overlap its support by the solver's contact slop.
    private Vector2D DropPosition(Collectable2D item) => new(
        Math.Clamp(Player.Position.X + (Player.Size.X - item.Size.X) / 2, 0, Math.Max(0, WidthCells - item.Size.X)),
        Math.Clamp(Player.Bottom - item.Size.Y - PhysicsConstants.ContactSlopCells, 0, Math.Max(0, HeightCells - item.Size.Y)));

    /// <summary>Drops the selected resource container, preserving its contents.</summary>
    public bool TryDropContainer()
    {
        if (Player.SelectedGear is not { } gear || !gear.TryPeek(out var body)
            || body is not Collectable2D { Resource: not null, ContainerGearName: not null } item)
        {
            return false;
        }

        item.ShowWorldClip(Player.ResolvedFacing);
        var position = DropPosition(item);
        var spawnRects = item.LocalCollisionRects.Select(rect => rect.Translate(position)).ToList();
        if (Objects.Any(other => !ReferenceEquals(other, Player)
            && !other.IsPassable
            && other.CollisionRects.Any(rect => spawnRects.Any(rect.Overlaps))))
        {
            return false;
        }

        gear.TryTake(out _);
        item.Drop(position, Player.Velocity);
        Objects.Add(item);
        Player.IsEquipmentActive = false;
        Player.UpdatePose();
        PlaySound(item.DropSoundName);
        return true;
    }

    /// <summary>
    /// Throws one object from the player's <see cref="Player2D.SelectedGear"/>: it reappears just in
    /// front of the player (on the side it last faced, at head height) and flies off at its
    /// <see cref="ThrowableObject2D.ThrowSpeed"/> and <see cref="ThrowableObject2D.ThrowAngleDegrees"/>,
    /// plus the player's own velocity. Nothing is thrown (and nothing is used) when there is no room
    /// for it there, or when the selected gear holds something that can't be thrown, such as a key
    /// or container. Returns whether something was thrown. Called by <see cref="GameLoop"/> on an action key
    /// press that neither operated a switch or gate nor used a healing item.
    /// </summary>
    public bool TryThrow()
    {
        if (Player.SelectedGear is not { } gear || !gear.TryPeek(out var top) || top is not ThrowableObject2D item)
        {
            return false;
        }

        var direction = Player.LastFacingX;
        var bounds = Player.PhysicalBounds;
        var position = new Vector2D(
            direction > 0 ? bounds.Right : bounds.Left - item.Size.X,
            bounds.Top);
        var spawnRects = item.LocalCollisionRects.Select(rect => rect.Translate(position)).ToList();
        var blocked = Objects.Any(body =>
            !ReferenceEquals(body, Player)
            && !body.IsPassable
            && body.CollisionRects.Any(rect => spawnRects.Any(rect.Overlaps)));
        if (blocked)
        {
            return false;
        }

        gear.TryTake(out _);
        var angle = item.ThrowAngleDegrees * Math.PI / 180.0;
        item.Launch(
            position,
            new Vector2D(
                (direction * Math.Cos(angle) * item.ThrowSpeed) + Player.Velocity.X,
                (-Math.Sin(angle) * item.ThrowSpeed) + Player.Velocity.Y));
        Objects.Add(item);
        PlaySound(item.UseSoundName);
        return true;
    }

    /// <summary>
    /// Operates one switch next to the player (see <see cref="Switch2D.Operate"/>) and plays its
    /// <c>OperateSound</c> together with that of each object it drives.
    /// Returns whether a switch was operated.
    /// </summary>
    public bool TryOperateSwitch()
    {
        var reach = PlayerReach();

        foreach (var switchObject in Objects.OfType<Switch2D>())
        {
            if (!switchObject.CollisionRects.Any(switchRect => reach.Any(switchRect.Overlaps)))
            {
                continue;
            }

            if (switchObject.Operate(this))
            {
                WakeAllSleepingBodies();
                PlaySound(switchObject.OperateSoundName);
                foreach (var target in switchObject.Targets.OfType<Body2D>())
                {
                    PlaySound(target.OperateSoundName);
                }
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Resets the player back to a respawn state - aligns the occupied left edge with
    /// <see cref="RespawnPoint"/> if set, otherwise uses <see cref="PlayerSpawnPosition"/>;
    /// velocity is set to <see cref="Vector2D.Zero"/> so it doesn't retain pre-death momentum,
    /// and health is restored to a full bar. Called by
    /// <see cref="GameLoop"/> once the <see cref="World.PendingTransition.Death"/> delay has passed
    /// and the player still has lives left. Held keys and rings are kept; any post-hurt safe
    /// window is cleared.
    /// </summary>
    public void Respawn()
    {
        Player.Position = RespawnPoint is { } checkpoint
            ? new Vector2D(checkpoint.X - Player.LocalPhysicalBounds.X, checkpoint.Y)
            : PlayerSpawnPosition;
        Player.Velocity = Vector2D.Zero;
        Player.Health = GameDefaults.PlayerFullHealth;
        Player.Recovery.Clear();
        Player.ClearPowerUps();
    }

}
