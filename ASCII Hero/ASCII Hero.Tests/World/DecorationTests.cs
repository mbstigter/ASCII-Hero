using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

/// <summary>
/// Draw order follows each object's type in one pass, and decoration placements are drawn,
/// animated and lit without ever joining physics.
/// </summary>
[TestClass]
public sealed class DecorationTests
{
    private const string DecoFolder = "Assets/Global/Sprites/Deco";

    private static readonly Dictionary<string, string> DecoFiles = new()
    {
        [$"{DecoFolder}/Deco_settings.ini"] = "[Animation]\nFrameDurationSeconds = 0.1\n",
        [$"{DecoFolder}/Deco_back_characters.txt"] = "B",
        [$"{DecoFolder}/Deco_front_characters.txt"] = "F",
        [$"{DecoFolder}/Deco_blink_characters.txt"] = "1\n//end\n2",
        [$"{DecoFolder}/Deco_glow_characters.txt"] = "G",
        [$"{DecoFolder}/Deco_glow_light.txt"] = "0",
    };

    /// <summary>Adds sections <c>M</c> (placed at 52,12) and <c>N</c> (placed at 54,12) to the Throwables world.</summary>
    private sealed class OverlayProvider(string first, string second) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            if (DecoFiles.TryGetValue(relativePath, out var file))
            {
                return file;
            }
            var content = await _disk.TryReadTextAsync(relativePath);
            if (relativePath == "Assets/Worlds/Throwables/Throwables_objects.ini")
            {
                return content!.Replace("V = BlinkingLight", "V = BlinkingLight\nM = First\nN = Second", StringComparison.Ordinal)
                    + "\n[First]\n" + first + "\n[Second]\n" + second;
            }
            if (relativePath == "Assets/Worlds/Throwables/Throwables_objects.txt")
            {
                var rows = content!.Split('\n');
                rows[12] = rows[12].Remove(52, 1).Insert(52, "M").Remove(54, 1).Insert(54, "N");
                return string.Join('\n', rows);
            }
            return content;
        }
    }

    private static Task<World2D> LoadAsync(string first, string second) =>
        World2D.LoadAsync(new OverlayProvider(first, second), "Throwables");

    [TestMethod]
    public void DrawRank_FollowsObjectTypeNotMotion()
    {
        var droppedItem = new Collectable2D();
        droppedItem.SetMotion(MotionMode.Dynamic);
        (Body2D Body, int Rank)[] expected =
        [
            (new BackgroundDecoration2D(), 0),
            (new StaticObject2D(), 1),
            (new Gate2D(), 1),
            (new StaticHazard2D(), 1),
            (new Collectable2D(), 1),
            (droppedItem, 1),
            (new Portal2D(), 1),
            (new KinematicObject2D(), 2),
            (new KinematicHazard2D(), 2),
            (new DynamicObject2D(), 3),
            (new DynamicHazard2D(), 3),
            (new ThrowableObject2D(), 4),
            (new Player2D(), 5),
            (new EffectInstance2D(), 6),
            (new ForegroundDecoration2D(), 7),
        ];

        foreach (var (body, rank) in expected)
        {
            Assert.AreEqual(rank, WorldRenderer.DrawRank(body), body.GetType().Name);
        }
    }

    [TestMethod]
    public void DrawRank_CoversEveryConcreteBodyType()
    {
        var bodyTypes = typeof(Body2D).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(Body2D)) && !type.IsAbstract);

        foreach (var type in bodyTypes)
        {
            // DrawRank only looks at the type, so no constructor needs to run.
            var body = (Body2D)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
            var rank = WorldRenderer.DrawRank(body);
            Assert.IsTrue(rank is >= 0 and <= 7, type.Name);
        }
    }

    [TestMethod]
    public async Task Decorations_ApplyColorOverridesAndMaterial()
    {
        var world = await LoadAsync("Asset = Deco\nClip = back\nKind = BackgroundDecoration\nForegroundColor = 3\nBackgroundColor = 8\nMaterial = Wood\nDimLight = 50\n",
            "Asset = Deco\nClip = front\nKind = ForegroundDecoration\n");

        var back = world.Decorations.OfType<BackgroundDecoration2D>().Single();
        Assert.AreEqual('3', back.ForeColorOverride);
        Assert.AreEqual('8', back.BackColorOverride);
        Assert.AreEqual("Wood", back.MaterialName);
        Assert.AreEqual(50, back.DimLight, 1e-9);
        var front = world.Decorations.OfType<ForegroundDecoration2D>().Single();
        Assert.IsNull(front.ForeColorOverride);
        Assert.IsNull(front.BackColorOverride);
    }

    [TestMethod]
    public async Task Decorations_RejectLightPassable()
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            LoadAsync("Asset = Deco\nClip = back\nKind = BackgroundDecoration\nLightPassable = true\n",
                "Asset = Deco\nClip = front\nKind = ForegroundDecoration\n"));
        Assert.Contains("LightPassable", error.Message);
    }

    [TestMethod]
    public async Task Decorations_LoadOutsideObjectsAndDrawBehindAndInFrontOfThePlayer()
    {
        var world = await LoadAsync("Asset = Deco\nClip = back\nKind = BackgroundDecoration\n",
            "Asset = Deco\nClip = front\nKind = ForegroundDecoration\n");

        Assert.HasCount(2, world.Decorations);
        var back = Assert.ContainsSingle(world.Decorations.OfType<BackgroundDecoration2D>());
        var front = Assert.ContainsSingle(world.Decorations.OfType<ForegroundDecoration2D>());
        Assert.AreEqual(new Vector2D(52, 12), back.Position);
        Assert.AreEqual(new Vector2D(54, 12), front.Position);
        Assert.IsFalse(world.Objects.Any(body => body is Decoration2D));

        var player = world.Player;
        var (row, col) = Enumerable.Range(0, player.Frame.Height)
            .SelectMany(y => Enumerable.Range(0, player.Frame.Width).Select(x => (y, x)))
            .First(cell => player.Frame.Chars[cell.y, cell.x] != player.Sprite.EmptyChar);
        var cell = new Vector2D(player.Position.X + col, player.Position.Y + row);
        back.Position = cell;
        front.Position = cell;
        world.Objects.RemoveAll(body => body != player);

        var renderer = new WorldRenderer();
        var drawn = renderer.BuildFrame(world, new Camera(), 100, 25)
            .Where(glyph => glyph.PixelX == cell.X * renderer.CellWidthPixels && glyph.PixelY == cell.Y * renderer.CellHeightPixels)
            .Select(glyph => glyph.Character)
            .ToArray();

        CollectionAssert.AreEqual(new[] { 'B', player.Frame.Chars[row, col], 'F' }, drawn[^3..]);
    }

    [TestMethod]
    public async Task Decorations_AnimateAndGiveOffLight()
    {
        var world = await LoadAsync("Asset = Deco\nClip = blink\nKind = BackgroundDecoration\n",
            "Asset = Deco\nClip = glow\nKind = ForegroundDecoration\n");
        var blink = world.Decorations.Single(decoration => decoration.Clip.Name == "blink");
        var glow = world.Decorations.Single(decoration => decoration.Clip.Name == "glow");

        Assert.AreEqual('1', blink.Frame.Chars[0, 0]);
        new AnimationSystem().Update(world, 0.15);
        Assert.AreEqual('2', blink.Frame.Chars[0, 0]);

        world.Objects.Clear();
        var lights = LightingRenderer.BuildFrame(world, new Camera(), 100, 25, 16, 32).Lights;
        var light = lights.Single(rect => rect.X == glow.Position.X * 16 && rect.Y == glow.Position.Y * 32);
        Assert.AreEqual(-100, light.Lighting);
    }

    [TestMethod]
    public async Task Decorations_AcceptSpriteComponents()
    {
        var world = await LoadAsync(
            "Asset = Column\nClip = industrial\nStartAsset = ColumnCapital\nStartClip = industrial\nEndAsset = ColumnBase\nEndClip = industrial\nSpan = 12\nKind = BackgroundDecoration\n",
            "Asset = Deco\nClip = front\nKind = ForegroundDecoration\n");

        var column = world.Decorations.OfType<BackgroundDecoration2D>().Single();
        Assert.AreEqual("Column", column.Sprite.Name);
        Assert.AreEqual(new Vector2D(3, 12), column.Size);
    }

    [TestMethod]
    [DataRow("Passable = true")]
    [DataRow("Climbable = true")]
    [DataRow("Link = Lamp")]
    [DataRow("EffectClip = back")]
    [DataRow("Damage = 1")]
    [DataRow("CameraTarget = true")]
    public async Task Decorations_RejectNonVisualKeys(string key)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            LoadAsync($"Asset = Deco\nClip = back\nKind = BackgroundDecoration\n{key}\n", "Asset = Deco\nClip = front\nKind = ForegroundDecoration\n"));

        Assert.Contains("First", error.Message);
        Assert.Contains(key.Split(' ')[0], error.Message);
    }

    [TestMethod]
    public async Task PersistentPickupEffect_StaysAsPassableStaticMarker()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        var worldEnd = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.WorldEnd);

        InteractionHandler.OnCollected(world, world.Player, worldEnd);
        world.ApplyPendingRemovals();

        Assert.DoesNotContain(worldEnd, world.Objects);
        Assert.IsFalse(world.Objects.OfType<EffectInstance2D>().Any(effect => effect.Clip.Name == "reached"));
        var marker = world.Objects.OfType<StaticObject2D>().Single(body => body.Clip.Name == "reached");
        Assert.IsTrue(marker.IsPassable);
        Assert.AreEqual(worldEnd.Position, marker.Position);
        Assert.AreEqual(1, WorldRenderer.DrawRank(marker));
    }
}
