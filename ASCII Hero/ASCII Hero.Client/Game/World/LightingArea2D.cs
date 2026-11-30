using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Client.Game.World;

/// <summary>A purely visual, optionally linked rectangle contributing signed lighting while on.</summary>
public sealed class LightingArea2D : Body2D, ILinkTarget
{
    private static readonly SpriteAsset InvisibleSprite = new()
    {
        Name = "LightingArea",
        EmptyChar = ' ',
        Clips = new Dictionary<string, SpriteClip>
        {
            ["default"] = new()
            {
                Name = "default",
                Frames = [new SpriteFrame { Chars = new char[,] { { ' ' } }, Fore = new char[,] { { ' ' } }, Back = new char[,] { { ' ' } } }],
            },
        },
    };

    public string? LinkName { get; set; }
    public bool IsOn { get; private set; }

    /// <summary>Positive darkens toward black; negative brightens toward white, from -100 to 100.</summary>
    public double Lighting { get; private set; }

    public LightingArea2D(Vector2D position, int width, int height, double lighting, bool initialOn)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        if (!double.IsFinite(lighting) || lighting < -100 || lighting > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(lighting), "Lighting must be between -100 and 100.");
        }

        MotionMode = MotionMode.Static;
        IsPassable = true;
        SetFrame(InvisibleSprite, "default");
        Position = position;
        Size = new Vector2D(width, height);
        Lighting = lighting;
        IsOn = initialOn;
    }

    public void SetState(bool on) => IsOn = on;
}
