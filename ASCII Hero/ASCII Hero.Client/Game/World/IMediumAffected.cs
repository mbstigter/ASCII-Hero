namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// A physics body that can optionally opt out of ambient-medium buoyancy/drag via
/// <see cref="MediumAffected"/>. <see cref="Physics.PhysicsSystem"/> applies these forces through
/// the capability instead of special-casing concrete body types. <see cref="Body2D.CurrentMedium"/>
/// itself is resolved for every force-integrated body; this only decides whether the medium
/// pushes on it. Kinematic bodies deliberately implement neither this nor
/// <see cref="IGravityAffected"/> because their prescribed path is not force-integrated.
/// </summary>
public interface IMediumAffected : IPhysicsBody
{
    /// <summary>Whether buoyancy and drag from the surrounding medium act on this body.</summary>
    bool MediumAffected { get; }
}
