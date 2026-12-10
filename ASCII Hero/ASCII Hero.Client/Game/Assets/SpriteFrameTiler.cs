namespace ASCII_Hero.Client.Game.Assets;

/// <summary>Repeats a frame along its tile axis, optionally preserving fixed ends.</summary>
public static class SpriteFrameTiler
{
    /// <summary>Builds a frame of the requested total span; zero leaves its authored length.</summary>
    public static SpriteFrame Tile(SpriteFrame frame, TileAxis axis, int span,
        SpriteSectionLayout? sections = null, int lightOffsetX = 0, int lightOffsetY = 0)
    {
        if (axis is not (TileAxis.Horizontal or TileAxis.Vertical))
        {
            if (sections is not null)
            {
                throw new FormatException("Section lengths require a horizontal or vertical tile axis.");
            }
            return frame;
        }

        var horizontal = axis == TileAxis.Horizontal;
        var sourceLength = horizontal ? frame.Width : frame.Height;
        var targetLength = span > 0 ? span : sourceLength;
        var start = sections?.StartLength ?? 0;
        var end = sections?.EndLength ?? 0;
        if (sections is not null || span > 0)
        {
            ValidateLengths(sourceLength, targetLength, start, end, "Artwork");
        }

        byte[,]? light = frame.Light;
        if (sections is not null && light is not null && light.Length > 0)
        {
            var maskLength = light.GetLength(horizontal ? 1 : 0);
            var offset = horizontal ? lightOffsetX : lightOffsetY;
            var maskStart = (long?)sections.LightStartLength ?? (long)start - offset;
            var maskEnd = (long?)sections.LightEndLength ?? (long)maskLength - (sourceLength - (long)end - offset);
            var maskTarget = (long)maskLength + targetLength - sourceLength;
            if (maskStart < 0 || maskEnd < 0 || maskStart > int.MaxValue || maskEnd > int.MaxValue ||
                maskTarget < 0 || maskTarget > int.MaxValue)
            {
                throw new FormatException("Light section boundaries are outside the mask; specify valid [Light] StartLength and EndLength.");
            }
            ValidateLengths(maskLength, (int)maskTarget, (int)maskStart, (int)maskEnd, "Light mask");
            if (targetLength != sourceLength)
            {
                light = Repeat(light, horizontal, (int)maskTarget, (int)maskStart, (int)maskEnd);
            }
        }

        if (span <= 0)
        {
            return frame;
        }

        return new SpriteFrame
        {
            Chars = Repeat(frame.Chars, horizontal, targetLength, start, end),
            Fore = Repeat(frame.Fore, horizontal, targetLength, start, end),
            Back = Repeat(frame.Back, horizontal, targetLength, start, end),
            Light = light,
        };
    }

    private static void ValidateLengths(int sourceLength, int targetLength, int start, int end, string layer)
    {
        if (start < 0 || end < 0 || (long)start + end >= sourceLength)
        {
            throw new FormatException($"{layer} section lengths must leave at least one source middle cell.");
        }
        if ((long)start + end >= targetLength)
        {
            throw new FormatException($"{layer} span must leave at least one middle cell after its fixed ends.");
        }
    }

    private static T[,] Repeat<T>(T[,] source, bool horizontal, int targetLength, int start, int end)
    {
        var sourceLength = source.GetLength(horizontal ? 1 : 0);
        var crossLength = source.GetLength(horizontal ? 0 : 1);
        var result = horizontal ? new T[crossLength, targetLength] : new T[targetLength, crossLength];
        var middleLength = sourceLength - start - end;
        for (var position = 0; position < targetLength; position++)
        {
            var sourcePosition = position < start ? position
                : position >= targetLength - end ? sourceLength - (targetLength - position)
                : start + (position - start) % middleLength;
            for (var cross = 0; cross < crossLength; cross++)
            {
                if (horizontal)
                {
                    result[cross, position] = source[cross, sourcePosition];
                }
                else
                {
                    result[position, cross] = source[sourcePosition, cross];
                }
            }
        }
        return result;
    }
}
