using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// An item the player can gather, backed by a loaded sprite asset. It is <see cref="MotionMode.Static"/>
/// unless the placement says otherwise, and is not solid: it is excluded from platform-collision
/// blocking in <see cref="Physics.CollisionSystem"/> and instead only participates in the overlap pass
/// that picks it up. The same instance stays one object for its whole life: lying in the world (Static or
/// Dynamic), held in a gear slot, dropped again (see <see cref="Drop"/>) and finally spent (see
/// <see cref="Spend"/>). It implements the physics capabilities so it can be <see cref="MotionMode.Dynamic"/>;
/// while it is not, the physics systems skip it.
/// </summary>
public class Collectable2D : Body2D, ICollectableBody, IEffectTrigger, IPhysicsBody, IGravityAffected, IMediumAffected
{
    /// <summary>
    /// Optional clip name (on this instance's own <see cref="Body2D.Sprite"/>) to play as a
    /// cosmetic effect when this collectable is picked up. Null (the default) means no effect.
    /// </summary>
    public string? EffectClipName { get; set; }

    /// <summary>
    /// Whether this collectable's pickup effect (see <see cref="EffectClipName"/>) persists as a
    /// permanent decorative body once its clip finishes playing, instead of self-removing -
    /// mirrors <see cref="IKillableBody.EffectPersists"/> on hazards. Used by
    /// <see cref="CollectableType.Checkpoint"/> so its "reached" effect remains visible as a
    /// marker rather than fading away, unlike an ordinary pickup (e.g. a ring/diamond) whose effect
    /// is expected to vanish.
    /// </summary>
    public bool EffectPersists { get; set; }

    /// <summary>Optional sound played when using this collectable, from the placement's <c>UseSound</c> key.</summary>
    public string? UseSoundName { get; set; }

    /// <summary>Optional resource retained with this individual collected item.</summary>
    public ItemResource? Resource { get; private set; }

    public string? SupplyType { get; set; }
    public double SupplyAmount { get; set; }
    public string? ContainerGearName { get; set; }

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
        DrawLayer = DrawLayer.Behind;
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
    /// It stays collectable, also when its resource is empty (it then shows its empty clip), so it can be refilled.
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
    /// Switches back from whatever clip it showed while carried (worn, firing, empty) to the clip it has lying in the
    /// world - or its empty clip when its resource is empty. Call before measuring the item for a drop position.
    /// </summary>
    public void ShowWorldClip()
    {
        if (Resource is { Remaining: <= 0 } && Sprite.Resource?.EmptyClip is { } emptyClip)
        {
            SetClip(emptyClip);
        }
        else if (_worldClipName is not null)
        {
            SetClip(_worldClipName);
        }
    }

    private string? _worldClipName;

    /// <summary>
    /// The item is used up (an emptied container, a used health pack): it can no longer be collected, collectors
    /// and other movers pass through it, and it shows its empty clip.
    /// </summary>
    public void Spend()
    {
        var emptyClip = Sprite.Resource?.EmptyClip
            ?? throw new InvalidOperationException($"Item '{Sprite.Name}' has no empty clip.");
        IsCollectable = false;
        IsAwaitingSeparation = false;
        IsPassable = true;
        SetFrame(Sprite, emptyClip);
    }

    /// <summary>Assigns the loaded sprite asset/clip/frame, world position, and type for this instance.</summary>
    public void Spawn(SpriteAsset sprite, string clipName, int frameIndex, Vector2D position, CollectableType? type = null, int span = 0)
    {
        SetFrame(sprite, clipName, frameIndex, span);
        _worldClipName = clipName;
        Position = position;
        Type = type;
        Resource = sprite.Resource is { } resource ? new ItemResource(resource.Capacity) : null;
    }
}
