namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// A force-integrated physics body that can optionally opt out of gravity via
/// <see cref="GravityAffected"/>. Kinematic bodies deliberately do not implement this because
/// their prescribed path, rather than force integration, controls their motion.
/// </summary>
public interface IGravityAffected : IPhysicsBody
{
    /// <summary>Whether the world's gravity acts on this body.</summary>
    bool GravityAffected { get; }
}
