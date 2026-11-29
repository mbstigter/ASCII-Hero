namespace ASCII_Hero.Client.Game.World;

/// <summary>How a <see cref="Body2D"/> moves. Independent of what the body is: the same object can change mode over its life.</summary>
public enum MotionMode
{
    /// <summary>Never moves: terrain, buildings, decoration.</summary>
    Static,

    /// <summary>Prescribed motion (a path or a conveyor): carries and pushes others, is never pushed itself.</summary>
    Kinematic,

    /// <summary>Moved by forces and collisions; a resting body falls asleep.</summary>
    Dynamic,

    /// <summary>
    /// Held by another body or a gear slot: it has no physics and no collisions of its own and is
    /// not part of the world's objects. Whoever holds it positions it (e.g. the player's carried equipment).
    /// </summary>
    Attached,
}
