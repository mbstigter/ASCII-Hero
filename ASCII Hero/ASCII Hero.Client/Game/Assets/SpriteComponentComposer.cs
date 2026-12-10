namespace ASCII_Hero.Client.Game.Assets;

/// <summary>Combines static sprite components into one tileable sprite.</summary>
public static class SpriteComponentComposer
{
    public static SpriteAsset Compose(
        SpriteAsset middle, string middleClipName,
        (SpriteAsset Asset, string ClipName)? start = null,
        (SpriteAsset Asset, string ClipName)? end = null)
    {
        var middlePart = Select(middle, middleClipName);
        var axis = middlePart.Clip.TileAxis;
        if (axis is not (TileAxis.Horizontal or TileAxis.Vertical))
        {
            throw new FormatException($"Sprite '{middle.Name}/{middleClipName}' must have a horizontal or vertical TileAxis to compose components.");
        }

        var startPart = start is { } s ? Select(s.Asset, s.ClipName) : null;
        var endPart = end is { } e ? Select(e.Asset, e.ClipName) : null;
        var parts = new[] { startPart, middlePart, endPart }.OfType<Part>().ToArray();
        var crossLength = CrossLength(middlePart.Frame, axis);
        if (parts.Any(part => CrossLength(part.Frame, axis) != crossLength))
        {
            throw new FormatException("Sprite components must have equal dimensions across their tile axis.");
        }

        // Neither the empty marker nor the material marker may hide a literal glyph or color code.
        var used = new HashSet<char>();
        var hasMaterial = false;
        foreach (var part in parts)
        {
            var asset = part.Asset;
            var frame = part.Frame;
            for (var row = 0; row < frame.Height; row++)
            {
                for (var col = 0; col < frame.Width; col++)
                {
                    var glyph = frame.Chars[row, col];
                    if (glyph != asset.EmptyChar)
                    {
                        if (glyph == asset.MaterialChar) hasMaterial = true;
                        else used.Add(glyph);
                    }
                    if (frame.Fore[row, col] != asset.EmptyChar) used.Add(frame.Fore[row, col]);
                    if (frame.Back[row, col] != asset.EmptyChar) used.Add(frame.Back[row, col]);
                }
            }
        }
        char TakeMarker()
        {
            for (var value = 0; value <= char.MaxValue; value++)
            {
                var candidate = (char)value;
                if (used.Add(candidate)) return candidate;
            }
            throw new FormatException("Sprite components contain too many distinct characters to choose safe markers.");
        }
        var empty = TakeMarker();
        char? material = hasMaterial ? TakeMarker() : null;
        var length = parts.Sum(part => Length(part.Frame, axis));
        var width = axis == TileAxis.Horizontal ? length : crossLength;
        var height = axis == TileAxis.Vertical ? length : crossLength;
        var chars = new char[height, width];
        var fore = new char[height, width];
        var back = new char[height, width];
        var offset = 0;
        foreach (var part in parts)
        {
            for (var row = 0; row < part.Frame.Height; row++)
            {
                for (var col = 0; col < part.Frame.Width; col++)
                {
                    var targetRow = row + (axis == TileAxis.Vertical ? offset : 0);
                    var targetCol = col + (axis == TileAxis.Horizontal ? offset : 0);
                    var glyph = part.Frame.Chars[row, col];
                    chars[targetRow, targetCol] = glyph == part.Asset.EmptyChar ? empty
                        : glyph == part.Asset.MaterialChar ? material!.Value : glyph;
                    var foreground = part.Frame.Fore[row, col];
                    var background = part.Frame.Back[row, col];
                    fore[targetRow, targetCol] = foreground == part.Asset.EmptyChar ? empty : foreground;
                    back[targetRow, targetCol] = background == part.Asset.EmptyChar ? empty : background;
                }
            }
            offset += Length(part.Frame, axis);
        }

        var clip = new SpriteClip
        {
            Name = middleClipName,
            Frames = [new SpriteFrame { Chars = chars, Fore = fore, Back = back }],
            TileAxis = axis,
            SectionLayout = new SpriteSectionLayout(
                startPart is null ? 0 : Length(startPart.Frame, axis),
                endPart is null ? 0 : Length(endPart.Frame, axis)),
            DefaultMaterial = middlePart.Clip.DefaultMaterial,
        };
        return new SpriteAsset
        {
            Name = middle.Name,
            EmptyChar = empty,
            MaterialChar = material,
            Clips = new Dictionary<string, SpriteClip>(StringComparer.OrdinalIgnoreCase) { [middleClipName] = clip },
            DefaultForeColor = middle.DefaultForeColor,
            DefaultBackColor = middle.DefaultBackColor,
            DefaultMaterial = middle.DefaultMaterial,
        };
    }

    private static Part Select(SpriteAsset asset, string clipName)
    {
        if (asset.Equipment is not null || asset.Resource is not null || asset.Healing is not null ||
            asset.Thrust is not null || asset.LightSource is not null || asset.Poses is not null ||
            asset.DefaultPose is not null || asset.PoseSounds.Count != 0)
        {
            throw new FormatException($"Sprite '{asset.Name}' cannot be a component because it has capabilities or poses.");
        }
        if (asset.MaterialChar == asset.EmptyChar)
        {
            throw new FormatException($"Sprite '{asset.Name}' uses the same empty and material character.");
        }
        if (!asset.Clips.TryGetValue(clipName, out var clip))
        {
            throw new FormatException($"Sprite '{asset.Name}' has no clip named '{clipName}'.");
        }
        if (clip.SectionLayout is not null)
        {
            throw new FormatException($"Sprite '{asset.Name}/{clipName}' cannot have a component or section layout.");
        }
        if (clip.DefaultFrame < 0 || clip.DefaultFrame >= clip.Frames.Count)
        {
            throw new FormatException($"Sprite '{asset.Name}/{clipName}' has an invalid default frame.");
        }
        if (clip.Frames.Count > 1 && clip.AnimationMode != AnimationMode.Off &&
            (clip.FrameDurationSeconds is > 0 || clip.CellsPerFrame is not null))
        {
            throw new FormatException($"Sprite '{asset.Name}/{clipName}' cannot animate as a component.");
        }
        if (clip.EffectDurationSeconds is not null || clip.EffectOffsetX != 0 || clip.EffectOffsetY != 0 ||
            clip.TintColor is not null || clip.TintAlternateColor is not null || clip.TintThirdColor is not null ||
            clip.TintBlinkSeconds is not null)
        {
            throw new FormatException($"Sprite '{asset.Name}/{clipName}' cannot use effect settings as a component.");
        }
        var frame = clip.Frames[clip.DefaultFrame];
        if (frame.Width == 0 || frame.Height == 0 || clip.Frames.Any(candidate => candidate.Light is not null) ||
            frame.Fore.GetLength(0) != frame.Height || frame.Fore.GetLength(1) != frame.Width ||
            frame.Back.GetLength(0) != frame.Height || frame.Back.GetLength(1) != frame.Width)
        {
            throw new FormatException($"Sprite '{asset.Name}/{clipName}' must have nonempty, matching artwork and color grids and no light mask.");
        }
        return new Part(asset, clip, frame);
    }

    private static int Length(SpriteFrame frame, TileAxis axis) => axis == TileAxis.Horizontal ? frame.Width : frame.Height;
    private static int CrossLength(SpriteFrame frame, TileAxis axis) => axis == TileAxis.Horizontal ? frame.Height : frame.Width;
    private sealed record Part(SpriteAsset Asset, SpriteClip Clip, SpriteFrame Frame);
}
