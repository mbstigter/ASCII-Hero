using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class LightBarTests
{
    private static async Task<(World2D World, Body2D Bar)> LoadBarAsync(string clip)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "LightBars");
        var bar = world.Objects.Single(body => body.Sprite.Name == "Light/LightBar" && body.Clip.Name == clip);
        return (world, bar);
    }

    // Lights only this bar, so the glow is not mixed with the other bars or the room's darkness. The bars smooth
    // vertically, so each cell is lit in an upper and a lower half; this reports the average of the two.
    private static Dictionary<(int X, int Y), (double Lighting, LightColor? Color)> GlowOf(World2D world, Body2D bar)
    {
        world.Objects.Clear();
        world.Objects.Add(bar);
        return LightingRenderer.BuildFrame(world, new Camera(), 40, 20, 16, 32).Lights
            .GroupBy(rect => ((int)(rect.X / 16), (int)(rect.Y / 32)))
            .ToDictionary(group => group.Key, group => (group.Sum(rect => rect.Lighting * rect.Height / 32), group.First().Color));
    }

    // The average lighting of a cell of the given strength between neighbours above and below (strengths as 0-100).
    private static double Smoothed(double above, double cell, double below) => -(0.75 * cell + 0.125 * (above + below));

    private static void AssertGlow(double expected, double actual) => Assert.AreEqual(expected, actual, 1e-9);

    [TestMethod]
    public async Task LightBarsWorld_HasOneBarOnEachSide()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "LightBars");
        var bars = world.Objects.Where(body => body.Sprite.Name == "Light/LightBar").ToArray();
        CollectionAssert.AreEquivalent(new[] { "on_down", "on_up", "on_left", "on_right" }, bars.Select(body => body.Clip.Name).ToArray());
        Assert.IsTrue(bars.All(body => body.IsPassable));
    }

    [TestMethod]
    public async Task DownBar_RepeatsBarAndEmitsAcrossBothEnds()
    {
        var (world, light) = await LoadBarAsync("on_down");
        Assert.AreEqual(new Vector2D(10, 1), light.Position);
        Assert.AreEqual(20, light.Frame.Width);
        Assert.AreEqual(1, light.Frame.Height);
        Assert.AreEqual('▐', light.Frame.Chars[0, 0]);
        Assert.AreEqual('▌', light.Frame.Chars[0, 19]);
        Assert.AreEqual('2', light.Frame.Fore[0, 0]);
        for (var x = 1; x < 19; x++)
        {
            Assert.AreEqual('▄', light.Frame.Chars[0, x]);
            // The bar has no color of its own, so it takes the placement's ForegroundColor, else the sprite's white.
            Assert.AreEqual(' ', light.Frame.Fore[0, x]);
        }
        Assert.AreEqual('3', light.Sprite.DefaultForeColor);
        Assert.AreEqual('V', light.ForeColorOverride);
        Assert.AreEqual(new LightColor(176, 194, 222), light.LightColor);
        Assert.IsNotNull(light.Frame.Light);
        Assert.AreEqual(30, light.Frame.Light.GetLength(1));
        Assert.AreEqual(7, light.Frame.Light.GetLength(0));
        var cells = GlowOf(world, light);
        AssertGlow(Smoothed(0, 10, 10), cells[(5, 2)].Lighting);
        AssertGlow(Smoothed(0, 100, 70), cells[(15, 2)].Lighting);
        AssertGlow(Smoothed(0, 10, 10), cells[(34, 2)].Lighting);
        AssertGlow(Smoothed(100, 70, 50), cells[(15, 3)].Lighting);
        AssertGlow(Smoothed(20, 10, 0), cells[(15, 8)].Lighting);
        Assert.AreEqual(light.LightColor, cells[(5, 2)].Color);
    }

    [TestMethod]
    public async Task UpBar_IsTheMirrorOfTheDownBar()
    {
        var (world, light) = await LoadBarAsync("on_up");
        Assert.AreEqual(new Vector2D(10, 18), light.Position);
        Assert.AreEqual('▀', light.Frame.Chars[0, 5]);
        var cells = GlowOf(world, light);
        AssertGlow(Smoothed(70, 100, 0), cells[(15, 17)].Lighting);
        AssertGlow(Smoothed(50, 70, 100), cells[(15, 16)].Lighting);
        AssertGlow(Smoothed(0, 10, 20), cells[(15, 11)].Lighting);
        AssertGlow(Smoothed(10, 10, 0), cells[(5, 17)].Lighting);
    }

    [TestMethod]
    public async Task RightBar_IsTwoCellsWideAndEmitsBesideItself()
    {
        var (world, light) = await LoadBarAsync("on_right");
        Assert.AreEqual(new Vector2D(2, 6), light.Position);
        Assert.AreEqual(2, light.Frame.Width);
        Assert.AreEqual(8, light.Frame.Height);
        Assert.AreEqual("▄▄", $"{light.Frame.Chars[0, 0]}{light.Frame.Chars[0, 1]}");
        Assert.AreEqual("▀▀", $"{light.Frame.Chars[7, 0]}{light.Frame.Chars[7, 1]}");
        for (var y = 1; y < 7; y++)
        {
            Assert.AreEqual(" █", $"{light.Frame.Chars[y, 0]}{light.Frame.Chars[y, 1]}");
        }
        Assert.IsNotNull(light.Frame.Light);
        Assert.AreEqual(14, light.Frame.Light.GetLength(0));
        Assert.AreEqual(12, light.Frame.Light.GetLength(1));
        var cells = GlowOf(world, light);
        AssertGlow(Smoothed(80, 100, 100), cells[(4, 7)].Lighting);
        AssertGlow(Smoothed(50, 70, 70), cells[(5, 7)].Lighting);
        AssertGlow(Smoothed(10, 10, 10), cells[(15, 9)].Lighting);
        AssertGlow(Smoothed(0, 20, 40), cells[(4, 3)].Lighting);
        AssertGlow(Smoothed(40, 20, 0), cells[(4, 16)].Lighting);
        // Nothing on the wall side of the bar.
        Assert.IsFalse(cells.ContainsKey((3, 9)));
    }

    [TestMethod]
    public async Task LeftBar_IsTheMirrorOfTheRightBar()
    {
        var (world, light) = await LoadBarAsync("on_left");
        Assert.AreEqual(new Vector2D(36, 6), light.Position);
        Assert.AreEqual("▄▄", $"{light.Frame.Chars[0, 0]}{light.Frame.Chars[0, 1]}");
        Assert.AreEqual("█ ", $"{light.Frame.Chars[3, 0]}{light.Frame.Chars[3, 1]}");
        var cells = GlowOf(world, light);
        AssertGlow(Smoothed(80, 100, 100), cells[(35, 7)].Lighting);
        AssertGlow(Smoothed(50, 70, 70), cells[(34, 7)].Lighting);
        AssertGlow(Smoothed(10, 10, 10), cells[(24, 9)].Lighting);
        AssertGlow(Smoothed(0, 20, 40), cells[(35, 3)].Lighting);
        Assert.IsFalse(cells.ContainsKey((36, 9)));
    }

    [TestMethod]
    [DataRow("down")]
    [DataRow("up")]
    [DataRow("left")]
    [DataRow("right")]
    public async Task OffClip_HasTheSameArtAsTheOnClipButNoLightAndADarkBar(string facing)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Light/LightBar", [$"on_{facing}", $"off_{facing}"], null);
        var on = sprite.Clips[$"on_{facing}"];
        var off = sprite.Clips[$"off_{facing}"];
        Assert.AreEqual(on.TileAxis, off.TileAxis);
        Assert.IsNotNull(on.Frames[0].Light);
        Assert.IsNull(off.Frames[0].Light);
        CollectionAssert.AreEqual(on.Frames[0].Chars, off.Frames[0].Chars);
        // The unlit bar is charcoal wherever the lit bar takes the placement's color.
        var barCells = Enumerable.Range(0, on.Frames[0].Chars.GetLength(0)).SelectMany(y => Enumerable.Range(0, on.Frames[0].Chars.GetLength(1)).Select(x => (y, x)))
            .Where(cell => on.Frames[0].Fore[cell.y, cell.x] == ' ' && on.Frames[0].Chars[cell.y, cell.x] != ' ').ToArray();
        Assert.IsNotEmpty(barCells);
        Assert.IsTrue(barCells.All(cell => off.Frames[0].Fore[cell.y, cell.x] == '1'));
    }

    [TestMethod]
    [DataRow("down")]
    [DataRow("up")]
    [DataRow("left")]
    [DataRow("right")]
    public async Task EveryFacing_SmoothsItsGlowVertically(string facing)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Light/LightBar", [$"on_{facing}", $"off_{facing}"], null);
        Assert.IsTrue(sprite.Clips[$"on_{facing}"].VerticalSmoothing);
        Assert.IsTrue(sprite.Clips[$"off_{facing}"].VerticalSmoothing);
    }

    [TestMethod]
    public async Task Thumbnail_BlinksTheLeftBarInStepWithTheWorld()
    {
        var summary = await WorldCatalog.LoadAsync(new DiskAssetFileProvider(), "LightBars");
        Assert.HasCount(2, summary.ThumbnailFrames);
        var (world, bar) = await LoadBarAsync("on_right");
        var blinker = (TwoStateObject2D)bar;
        Assert.AreEqual(1.0, blinker.OnSeconds);
        Assert.AreEqual(1.0, blinker.OffSeconds);
        foreach (var frame in summary.ThumbnailFrames)
        {
            Assert.AreEqual(8, frame.Chars.GetLength(0));
            Assert.AreEqual(16, frame.Chars.GetLength(1));
        }
        // The pale blue bar on the left wall is lit in the first frame and charcoal in the second.
        Assert.AreEqual('J', summary.ThumbnailFrames[0].Fore[3, 1]);
        Assert.AreEqual('1', summary.ThumbnailFrames[1].Fore[3, 1]);
        Assert.IsNotNull(world);
    }

    [TestMethod]
    public async Task PatrollingSlabsAndPillars_RunAClockwisePinwheelWithoutCrossingEachOther()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "LightBars");
        var movers = world.Objects.OfType<KinematicObject2D>().ToArray();
        Assert.HasCount(4, movers);
        var slabs = movers.Where(mover => mover.Size.X > mover.Size.Y).OrderBy(mover => mover.Position.Y).ToArray();
        var pillars = movers.Where(mover => mover.Size.X < mover.Size.Y).OrderByDescending(mover => mover.Position.X).ToArray();
        Assert.HasCount(2, slabs);
        Assert.HasCount(2, pillars);
        // Clockwise from the top left: high slab, right pillar, low slab, left pillar.
        var clockwise = new[] { slabs[0], pillars[0], slabs[1], pillars[1] };
        var start = clockwise.Select(mover => mover.Position).ToArray();

        Assert.IsTrue(world.Objects.OfType<Switch2D>().Single().Operate(world));
        var swept = clockwise.Select(mover => (Left: mover.Position.X, Top: mover.Position.Y,
            Right: mover.Position.X + mover.Size.X, Bottom: mover.Position.Y + mover.Size.Y)).ToArray();
        for (var step = 0; step < 60 * 120; step++)
        {
            for (var index = 0; index < clockwise.Length; index++)
            {
                clockwise[index].Move(1.0 / 60);
                var (left, top, right, bottom) = swept[index];
                swept[index] = (Math.Min(left, clockwise[index].Position.X), Math.Min(top, clockwise[index].Position.Y),
                    Math.Max(right, clockwise[index].Position.X + clockwise[index].Size.X),
                    Math.Max(bottom, clockwise[index].Position.Y + clockwise[index].Size.Y));
            }
            if (step == 0)
            {
                Assert.IsGreaterThan(start[0].X, clockwise[0].Position.X);
                Assert.IsGreaterThan(start[1].Y, clockwise[1].Position.Y);
                Assert.IsLessThan(start[2].X, clockwise[2].Position.X);
                Assert.IsLessThan(start[3].Y, clockwise[3].Position.Y);
            }
        }

        // Each piece touches a wall (or the ceiling or floor) at one end of its route and stops where the
        // next piece's route begins. A patrol turns slightly before its bound, so the extents allow some slack.
        Assert.AreEqual(2, swept[0].Left, 0.25);
        Assert.AreEqual(32, swept[0].Right, 0.25);
        Assert.AreEqual(1, swept[1].Top, 0.25);
        Assert.AreEqual(15, swept[1].Bottom, 0.25);
        Assert.AreEqual(8, swept[2].Left, 0.25);
        Assert.AreEqual(38, swept[2].Right, 0.25);
        Assert.AreEqual(5, swept[3].Top, 0.25);
        Assert.AreEqual(19, swept[3].Bottom, 0.25);
        for (var first = 0; first < swept.Length; first++)
        {
            for (var second = first + 1; second < swept.Length; second++)
            {
                var overlapX = Math.Min(swept[first].Right, swept[second].Right) - Math.Max(swept[first].Left, swept[second].Left);
                var overlapY = Math.Min(swept[first].Bottom, swept[second].Bottom) - Math.Max(swept[first].Top, swept[second].Top);
                Assert.IsFalse(overlapX > 0.05 && overlapY > 0.05, $"Paths of movers {first} and {second} cross.");
            }
        }
    }

    [TestMethod]
    public async Task PatrolButton_SitsInTheMiddleOfTheWalkwayAndStartsAndStopsAllFourMovers()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "LightBars");
        var button = world.Objects.OfType<Switch2D>().Single();
        var walkway = world.Objects.Single(body => body is StaticObject2D && body.Position.Y == 12 && body.Size.X == 24);
        Assert.AreEqual(walkway.Position.Y - 2, button.Position.Y);
        Assert.AreEqual(walkway.Position.X + walkway.Size.X / 2.0, button.Position.X + button.Size.X / 2.0, 1);
        var movers = world.Objects.OfType<KinematicObject2D>().ToArray();
        Assert.HasCount(4, movers);
        CollectionAssert.AreEquivalent(movers, button.Targets.ToArray());

        var start = movers.Select(mover => mover.Position).ToArray();
        foreach (var mover in movers)
        {
            mover.Move(1);
        }
        CollectionAssert.AreEqual(start, movers.Select(mover => mover.Position).ToArray());

        Assert.IsTrue(button.Operate(world));
        foreach (var mover in movers)
        {
            mover.Move(0.5);
        }
        Assert.IsTrue(movers.Select((mover, index) => !mover.Position.Equals(start[index])).All(moved => moved));

        Assert.IsTrue(button.Operate(world));
        Assert.IsTrue(movers.All(mover => !mover.IsRunning));
    }

    [TestMethod]
    public async Task PlacementsSharingAsset_ValidateOnlyTheirOwnClipSpans()
    {
        var world = await World2D.LoadAsync(new WideBarProvider(), "LightBars");
        var lights = world.Objects.Where(body => body.Sprite.Name == "Light/LightBar" && body.Clip.TileAxis == TileAxis.Horizontal).ToArray();
        Assert.HasCount(3, lights);
        Assert.AreEqual(20, lights.Single(body => body.Clip.Name == "on_down").Frame.Width);
        Assert.AreEqual(25, lights.Single(body => body.Clip.Name == "wide").Frame.Width);
    }

    // Adds a longer horizontal clip to the light bar asset and places one of it in the world.
    private sealed class WideBarProvider : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            if (relativePath.EndsWith("LightBar_wide_characters.txt", StringComparison.Ordinal))
                return new string('x', 22);
            var text = await _disk.TryReadTextAsync(relativePath);
            if (text is null) return null;
            if (relativePath.EndsWith("LightBar_settings.ini", StringComparison.Ordinal))
                return text + "\n[Layout.wide]\nTileAxis = Horizontal\nStartLength = 20\n";
            if (relativePath.EndsWith("LightBars_objects.ini", StringComparison.Ordinal))
                return text.Replace("D = LightBarDown", "D = LightBarDown\nZ = WideLightBar", StringComparison.Ordinal)
                    + "\n[WideLightBar]\nAsset = Light/LightBar\nClip = wide\nKind = StaticObject\nSpan = 25\n";
            if (relativePath.EndsWith("LightBars_objects.txt", StringComparison.Ordinal))
            {
                var lines = text.Split('\n');
                lines[3] = "Z" + lines[3][1..];
                return string.Join('\n', lines);
            }
            return text;
        }
    }
}
