namespace ASCII_Hero.Client.Game.Assets;

/// <summary>
/// Parses the raw text content of asset layer files
/// (_characters/_foregroundcolors/_backgroundcolors.txt) into per-frame char grids,
/// applying the padding and "//end" frame-splitting rules. Only handles grid parsing; folder
/// resolution and settings are handled by <see cref="AssetPathResolver"/> and
/// <see cref="SpriteLoader"/>.
/// </summary>
public static class AssetTextReader
{
    private const string FrameSeparator = "//end";

    /// <summary>
    /// Splits characters-layer content into frames and infers each frame's width/height from its own
    /// content (widest line, line count), padding shorter lines on the right with
    /// <paramref name="emptyChar"/>. This layer is authoritative for dimensions - other layers
    /// are padded to match via <see cref="ParseSecondaryLayer"/>.
    /// </summary>
    public static IReadOnlyList<char[,]> ParseCharsLayer(string content, char emptyChar)
    {
        var frames = new List<char[,]>();

        foreach (var block in SplitIntoFrameBlocks(content))
        {
            var height = block.Count;
            var width = 0;
            foreach (var line in block)
            {
                width = Math.Max(width, line.Length);
            }

            var grid = new char[height, width];
            for (var row = 0; row < height; row++)
            {
                var line = block[row];
                for (var col = 0; col < width; col++)
                {
                    grid[row, col] = col < line.Length ? line[col] : emptyChar;
                }
            }

            frames.Add(grid);
        }

        return frames;
    }

    /// <summary>
    /// Parses an optional secondary layer (foregroundcolors/backgroundcolors), padding
    /// it to match the
    /// dimensions of the corresponding characters-layer frames. Missing frames, missing rows, and
    /// missing/short lines are all padded with <paramref name="emptyChar"/>, and a wholly
    /// missing file (<paramref name="content"/> is null) yields all-empty grids matching the
    /// characters layer's shape.
    /// </summary>
    public static IReadOnlyList<char[,]> ParseSecondaryLayer(
        string? content, IReadOnlyList<char[,]> charsFrames, char emptyChar)
    {
        var blocks = content is null ? [] : SplitIntoFrameBlocks(content);
        var frames = new List<char[,]>(charsFrames.Count);

        for (var frameIndex = 0; frameIndex < charsFrames.Count; frameIndex++)
        {
            var charsFrame = charsFrames[frameIndex];
            var height = charsFrame.GetLength(0);
            var width = charsFrame.GetLength(1);
            var block = frameIndex < blocks.Count ? blocks[frameIndex] : [];

            var grid = new char[height, width];
            for (var row = 0; row < height; row++)
            {
                var line = row < block.Count ? block[row] : string.Empty;
                for (var col = 0; col < width; col++)
                {
                    grid[row, col] = col < line.Length ? line[col] : emptyChar;
                }
            }

            frames.Add(grid);
        }

        return frames;
    }

    /// <summary>
    /// Pads or truncates raw grid content (e.g. an object-placement grid) to the given fixed
    /// dimensions, which match the world background's dimensions rather than being inferred from
    /// the grid's own content. Missing rows/columns are padded with <paramref name="emptyChar"/>.
    /// </summary>
    public static char[,] ParseFixedSizeGrid(string content, int width, int height, char emptyChar)
    {
        var lines = content.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        var grid = new char[height, width];

        for (var row = 0; row < height; row++)
        {
            var line = row < lines.Length ? lines[row] : string.Empty;
            for (var col = 0; col < width; col++)
            {
                grid[row, col] = col < line.Length ? line[col] : emptyChar;
            }
        }

        return grid;
    }

    /// <summary>
    /// Pads/truncates every frame of a fixed-size, multi-frame layer file (e.g. a world's
    /// thumbnail characters layer) to exactly <paramref name="width"/> x <paramref name="height"/>,
    /// splitting on <c>//end</c> like <see cref="ParseCharsLayer"/>. Unlike that method, dimensions
    /// are fixed rather than inferred from content.
    /// </summary>
    public static IReadOnlyList<char[,]> ParseFixedSizeFrames(string content, int width, int height, char emptyChar)
    {
        var frames = new List<char[,]>();

        foreach (var block in SplitIntoFrameBlocks(content))
        {
            frames.Add(PadBlock(block, width, height, emptyChar));
        }

        return frames;
    }

    /// <summary>
    /// Fixed-size counterpart to <see cref="ParseSecondaryLayer"/>: pads/truncates an optional
    /// secondary layer's frames (e.g. a thumbnail's foregroundcolors) to
    /// <paramref name="width"/> x <paramref name="height"/>, so the result lines up 1:1 with
    /// <see cref="ParseFixedSizeFrames"/>'s result. A missing frame (or a null
    /// <paramref name="content"/>) is padded entirely with <paramref name="emptyChar"/>.
    /// </summary>
    public static IReadOnlyList<char[,]> ParseFixedSizeSecondaryFrames(
        string? content, int frameCount, int width, int height, char emptyChar)
    {
        var blocks = content is null ? [] : SplitIntoFrameBlocks(content);
        var frames = new List<char[,]>(frameCount);

        for (var frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            var block = frameIndex < blocks.Count ? blocks[frameIndex] : [];
            frames.Add(PadBlock(block, width, height, emptyChar));
        }

        return frames;
    }

    private static char[,] PadBlock(List<string> block, int width, int height, char emptyChar)
    {
        var grid = new char[height, width];
        for (var row = 0; row < height; row++)
        {
            var line = row < block.Count ? block[row] : string.Empty;
            for (var col = 0; col < width; col++)
            {
                grid[row, col] = col < line.Length ? line[col] : emptyChar;
            }
        }

        return grid;
    }

    /// <summary>Light masks have their own dimensions but match the artwork's frame count.</summary>
    public static IReadOnlyList<byte[,]> ParseLightLayer(string content, int frameCount, string assetClipName)
    {
        var grids = ParseCharsLayer(content, ' ');
        if (grids.Count != frameCount)
        {
            throw new FormatException($"Sprite '{assetClipName}' light layer has {grids.Count} frames; expected {frameCount} to match its characters layer.");
        }
        var frames = new List<byte[,]>(frameCount);
        foreach (var grid in grids)
        {
            var light = new byte[grid.GetLength(0), grid.GetLength(1)];
            for (var row = 0; row < grid.GetLength(0); row++)
            {
                for (var col = 0; col < grid.GetLength(1); col++)
                {
                    var code = grid[row, col];
                    light[row, col] = code switch
                    {
                        ' ' => 0,
                        '0' => 10,
                        >= '1' and <= '9' => (byte)(code - '0'),
                        _ => throw new FormatException($"Sprite '{assetClipName}' light layer has invalid character '{code}' at row {row + 1}, column {col + 1}; use spaces or digits 1-9 and 0."),
                    };
                }
            }
            frames.Add(light);
        }
        return frames;
    }

    private static List<List<string>> SplitIntoFrameBlocks(string content)
    {
        var blocks = new List<List<string>>();
        var current = new List<string>();

        foreach (var line in content.Replace("\r\n", "\n").TrimEnd('\n').Split('\n'))
        {
            if (line.Trim() == FrameSeparator)
            {
                blocks.Add(current);
                current = [];
                continue;
            }

            current.Add(line);
        }

        blocks.Add(current);
        return blocks;
    }
}
