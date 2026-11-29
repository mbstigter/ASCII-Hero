namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// Which of the two draw passes a <see cref="Body2D"/> belongs to. Within a layer bodies are drawn in
/// world list order; there is deliberately no general z-order.
/// </summary>
public enum DrawLayer
{
    /// <summary>Drawn first: terrain, decoration, collectables, spent items.</summary>
    Behind,

    /// <summary>Drawn after every <see cref="Behind"/> body: movers and the player.</summary>
    Normal,
}
