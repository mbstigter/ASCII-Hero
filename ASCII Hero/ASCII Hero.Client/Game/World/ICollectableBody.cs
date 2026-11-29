namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// Marker for a body that can be picked up by an <see cref="ICollectorBody"/> (the player)
/// overlapping it, e.g. a diamond or ring. Detection is generic in
/// <see cref="Physics.CollisionSystem"/>; <see cref="Physics.InteractionHandler.OnCollected"/>
/// decides whether the pickup takes effect and is removed from the world. Items without a usable
/// type, slot, or matching resource target can remain in place.
/// </summary>
public interface ICollectableBody
{
    /// <summary>Whether a collector can currently pick this up.</summary>
    bool IsCollectable { get; }
}
