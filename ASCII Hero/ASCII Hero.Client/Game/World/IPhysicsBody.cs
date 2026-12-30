namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// A body that participates in physics integration (position/velocity) and collision, as opposed
/// to static terrain. Lets movement-related systems (world bounds, platform collision, and
/// collision between moving bodies themselves) operate generically without caring which concrete
/// type they're given. Named for the capability (participates in physics), not for whether the
/// body is currently in motion - a body at rest still implements this.
/// </summary>
public interface IPhysicsBody
{
    Vector2D Position { get; set; }
    Vector2D Velocity { get; set; }
    Vector2D Size { get; }

    /// <summary>Bounds of the current collision shape in world coordinates.</summary>
    Physics.Rect PhysicalBounds { get; }

    /// <summary>
    /// Whether the body currently rests on something solid, be it a platform's top surface or the
    /// top of another moving body. The world's own edges record no contacts, so resting on the
    /// bottom edge of the world does not count. Derived, not stored: simply
    /// <c>HasContact(ContactType.SurfaceBottom)</c> for this frame, evaluated fresh every time
    /// it's read rather than a flag some earlier code set/reset - see docs/Decisions.md for why
    /// a mutable flag was replaced with a live query.
    /// </summary>
    bool IsGrounded { get; }

    /// <summary>See <see cref="Body2D.HasContact"/>.</summary>
    bool HasContact(Physics.ContactType type);

    /// <summary>See <see cref="Body2D.GetContactingBodies"/>.</summary>
    IReadOnlyList<Body2D> GetContactingBodies(Physics.ContactType type);

    /// <summary>See <see cref="Body2D.HasSurfaceContactWith"/>.</summary>
    bool HasSurfaceContactWith(Body2D other);

    /// <summary>See <see cref="Body2D.GetContactImpactSpeed"/>.</summary>
    double GetContactImpactSpeed(Physics.ContactType type, Body2D other);

    /// <summary>See <see cref="Body2D.AddContact"/>.</summary>
    void AddContact(Physics.ContactType type, Body2D other, double impactSpeed = 0.0);

    /// <summary>See <see cref="Body2D.RemoveContact"/>.</summary>
    void RemoveContact(Physics.ContactType type, Body2D? other = null);

    /// <summary>See <see cref="Body2D.ClearContactsForNewStep"/>.</summary>
    void ClearContactsForNewStep(double stepSeconds);

    /// <summary>The body's collision shape, as one or more rectangles in world space.</summary>
    IReadOnlyList<Physics.Rect> CollisionRects { get; }

    /// <summary>
    /// This body's mass (see <see cref="Body2D.Mass"/>), used by
    /// <see cref="Physics.CollisionSystem"/>'s mass-weighted impulse/position-correction math.
    /// Every concrete <see cref="IPhysicsBody"/> is a <see cref="Body2D"/>, so this simply
    /// exposes that computed property through the capability interface instead of requiring
    /// collision code to downcast.
    /// </summary>
    double Mass { get; }

    /// <summary>This body's material-derived friction (see <see cref="Body2D.Friction"/>).</summary>
    double Friction { get; }

    /// <summary>This body's material-derived (or ini-overridden) restitution (see <see cref="Body2D.Restitution"/>).</summary>
    double Restitution { get; }
}
