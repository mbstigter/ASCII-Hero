using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Constants;

namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// An item the player can gather, backed by a loaded sprite asset. It defaults to
/// <see cref="MotionMode.Static"/> and passable at placement. A dynamic collectable falls and
/// collides with terrain and other movers, while a collector can overlap it to pick it up.
/// The same instance can be in the world, held in a gear slot, and dropped again (see <see cref="Drop"/>).
/// </summary>
public class Collectable2D : Body2D, ICollectableBody, IEffectTrigger, IPhysicsBody, IGravityAffected, IMediumAffected
{
    /// <summary>
    /// Optional clip name (on this instance's own <see cref="Body2D.Sprite"/>) to play as a
    /// cosmetic effect when this collectable is picked up. Null (the default) means no effect.
    /// </summary>
    public string? EffectClipName { get; set; }

    /// <summary>
    /// Whether this collectable's pickup effect (see <see cref="EffectClipName"/>) stays behind as a
    /// permanent passable marker (a <see cref="StaticObject2D"/> playing the clip) instead of a
    /// self-removing effect - mirrors <see cref="IKillableBody.EffectPersists"/> on hazards. Used by
    /// <see cref="CollectableType.Checkpoint"/> so its "reached" effect remains visible as a
    /// marker rather than fading away, unlike an ordinary pickup (e.g. a ring/diamond) whose effect
    /// is expected to vanish.
    /// </summary>
    public bool EffectPersists { get; set; }

    /// <summary>Optional sound played when using this collectable, from the placement's <c>UseSound</c> key.</summary>
    public string? UseSoundName { get; set; }

    /// <summary>Optional sound played when the player drops this container, from the placement's <c>DropSound</c> key.</summary>
    public string? DropSoundName { get; set; }

    /// <summary>Optional resource retained with this individual collected item.</summary>
    public ItemResource? Resource { get; private set; }

    public string? SupplyType { get; set; }
    public double SupplyAmount { get; set; }
    public string? ContainerGearName { get; set; }

    /// <summary>Duration granted by a timed power-up pickup, in seconds.</summary>
    public double PowerUpDurationSeconds { get; set; } = GameDefaults.PowerUpDurationSeconds;

    public bool IsLightOn { get; private set; }

    public void SetLightOn(bool on)
    {
        if (Sprite.LightSource is null)
        {
            throw new InvalidOperationException("This item has no light capability.");
        }
        IsLightOn = on && Resource is { Remaining: > 0 };
        if (MotionMode != MotionMode.Attached)
        {
            ShowWorldClip();
        }
    }

    /// <summary>Consumes this item's resource only while lit, whether equipped or loose.</summary>
    public void TickLight(double deltaSeconds)
    {
        if (!IsLightOn || Sprite.LightSource is not { } light)
        {
            return;
        }
        var resource = Resource ?? throw new InvalidOperationException("Light item has no resource.");
        resource.Consume(light.ConsumptionPerSecond * deltaSeconds);
        if (resource.Remaining <= 0)
        {
            SetLightOn(false);
        }
    }

    /// <summary>
    /// What picking this up actually does - see <see cref="CollectableType"/> and the branching in
    /// <see cref="Physics.CollisionSystem.ResolveHazardsAndCollectables"/>. Null means this
    /// placement's <c>Type</c> key was omitted or unrecognized in <c>{World}_objects.ini</c> -
    /// picking it up then does nothing (see <see cref="Physics.CollisionSystem"/>), rather than
    /// silently falling back to some default variant.
    /// </summary>
    public CollectableType? Type { get; set; }

    /// <inheritdoc/>
    public bool IsCollectable { get; private set; } = true;

    /// <summary>
    /// True from the moment the item is dropped until the collector that dropped it has stopped
    /// overlapping it, so it is not picked straight back up. Cleared by <see cref="Physics.CollisionSystem"/>.
    /// </summary>
    public bool IsAwaitingSeparation { get; set; }

    /// <summary>A resting dynamic item sleeps; a static one never moves.</summary>
    public override bool CanSleep => IsDynamic;

    public Collectable2D()
    {
        MotionMode = MotionMode.Static;
    }

    /// <summary>Chooses how the item moves while lying in the world (see <see cref="MotionMode"/>).</summary>
    public void SetMotion(MotionMode mode) => MotionMode = mode;

    /// <summary>The item is taken into a gear slot: it is no longer a body in the world, only carried (see <see cref="MotionMode.Attached"/>).</summary>
    public void Attach()
    {
        MotionMode = MotionMode.Attached;
        Velocity = default;
        IsAwaitingSeparation = false;
    }

    /// <summary>
    /// Puts this item back into the world as a dynamic body at <paramref name="position"/>, to fall and settle.
    /// It stays collectable, also when its resource is empty (it then shows its empty clip).
    /// </summary>
    public void Drop(Vector2D position, Vector2D velocity)
    {
        ShowWorldClip();
        MotionMode = MotionMode.Dynamic;
        Position = position;
        Velocity = velocity;
        IsAwaitingSeparation = true;
        Wake();
    }

    /// <summary>
    /// Switches back from whichever facing-specific clip it showed while carried (normal, active, empty)
    /// to its world or empty clip, preferring an optional facing variant for equipment.
    /// A supplied facing is retained across loose state changes; omission keeps it (initially idle).
    /// Call before measuring the item for a drop position.
    /// </summary>
    public void ShowWorldClip(Facing? facing = null)
    {
        if (facing is { } direction)
        {
            _worldFacing = direction;
        }
        var clipName = Resource is { Remaining: <= 0 } && Sprite.Resource?.EmptyClip is { } emptyClip
            ? emptyClip
            : IsLightOn && Sprite.LightSource is { } light ? light.WorldOnClip : _worldClipName;
        if (clipName is not null)
        {
            var variant = $"{clipName}_{EquipmentDefinition.GetFacingName(_worldFacing)}";
            SetClip(Sprite.Equipment is not null && Sprite.Clips.ContainsKey(variant) ? variant : clipName);
        }
    }

    private string? _worldClipName;
    private Facing _worldFacing = Facing.Idle;

    /// <summary>Assigns the loaded sprite asset/clip/frame, world position, and type for this instance.</summary>
    public void Spawn(SpriteAsset sprite, string clipName, int frameIndex, Vector2D position, CollectableType? type = null, int span = 0)
    {
        SetFrame(sprite, clipName, frameIndex, span);
        _worldClipName = clipName;
        _worldFacing = Facing.Idle;
        IsLightOn = false;
        Position = position;
        Type = type;
        Resource = sprite.Resource is { } resource ? new ItemResource(resource.Capacity) : null;
    }
}
