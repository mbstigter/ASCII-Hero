namespace ASCII_Hero.Client.Game.World;

/// <summary>Mutable resource belonging to one carried item, independently of other items.</summary>
public sealed class ItemResource
{
    public ItemResource(double capacity)
    {
        if (!double.IsFinite(capacity) || capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }
        Capacity = capacity;
        Remaining = capacity;
    }

    public double Capacity { get; }
    public double Remaining { get; private set; }

    /// <summary>Adds up to the available capacity and returns the amount added.</summary>
    public double Replenish(double amount)
    {
        if (!double.IsFinite(amount) || amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount));
        }
        var added = Math.Min(Capacity - Remaining, amount);
        Remaining = Math.Min(Capacity, Remaining + added);
        return added;
    }

    /// <summary>Consumes up to the requested amount and returns the amount actually used.</summary>
    public double Consume(double amount)
    {
        if (!double.IsFinite(amount) || amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount));
        }
        var used = Math.Min(Remaining, amount);
        Remaining = Math.Max(0, Remaining - used);
        return used;
    }
}
