using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class PhysicalBoundsTests
{
    private static SpriteFrame Frame(string text)
    {
        var chars = AssetTextReader.ParseCharsLayer(text, ' ')[0];
        return new SpriteFrame { Chars = chars, Fore = new char[chars.GetLength(0), chars.GetLength(1)], Back = new char[chars.GetLength(0), chars.GetLength(1)] };
    }

    private static SpriteAsset Sprite(string text, string? next = null, string initial = "initial")
    {
        var clips = new Dictionary<string, SpriteClip>
        {
            [initial] = new SpriteClip { Name = initial, Frames = [Frame(text)] },
        };
        if (next is not null)
        {
            clips["next"] = new SpriteClip { Name = "next", Frames = [Frame(next)] };
        }
        return new SpriteAsset { Name = "Fixture", EmptyChar = ' ', Clips = clips };
    }

    private static DynamicObject2D Body(string text, Vector2D position, string? next = null)
    {
        var body = new DynamicObject2D();
        body.Spawn(Sprite(text, next), "initial", 0, position, Vector2D.Zero);
        body.Density = 2;
        return body;
    }

    [TestMethod]
    public void Padding_DoesNotChangeMassCollisionOrTipping()
    {
        var plain = Body("XXX\nXXX", new Vector2D(10, 10));
        var padded = Body(" XXX \n XXX ", new Vector2D(9, 10));
        Assert.AreEqual(12, plain.Mass);
        Assert.AreEqual(plain.Mass, padded.Mass);
        Assert.AreEqual(plain.PhysicalBounds, padded.PhysicalBounds);
        CollectionAssert.AreEqual(plain.CollisionRects.ToArray(), padded.CollisionRects.ToArray());

        var support = new StaticObject2D();
        support.Spawn(Sprite("X"), "initial", 0, new Vector2D(10, 12));
        plain.AddContact(ContactType.SurfaceBottom, support);
        padded.AddContact(ContactType.SurfaceBottom, support);
        TipSystem.Update([plain, padded], 10);
        Assert.IsGreaterThan(0, plain.TipAccelerationX);
        Assert.AreEqual(plain.TipAccelerationX, padded.TipAccelerationX, 1e-9);
    }

    [TestMethod]
    public void NewOuterCellsExpandCollisionBoundsWithoutChangingMass()
    {
        var body = Body(" XXX \n XXX ", new Vector2D(9, 10), "XXXXX\n XXX ");
        var mass = body.Mass;
        body.SetClip("next");
        Assert.AreEqual(mass, body.Mass);
        Assert.AreEqual(5, body.LocalPhysicalBounds.Width);
        Assert.AreEqual(9, body.PhysicalBounds.Left);
        Assert.IsTrue(body.CollisionRects.Any(rect => rect.Overlaps(new Rect(9, 10, 1, 1))));
        Assert.IsTrue(body.CollisionRects.Any(rect => rect.Overlaps(new Rect(13, 10, 1, 1))));
    }

    [TestMethod]
    public void CameraTracking_PaddedAndUnpaddedBodiesFollowIdenticallyAcrossPoses()
    {
        var plain = Body("XXX\nXXX", new Vector2D(66, 10), "XXXXX\n XXX ");
        var padded = Body(" XXX \n XXX ", new Vector2D(65, 10), " XXXXX \n  XXX  ");
        var plainCamera = new Camera { HorizontalEdgeMarginCells = 12, VerticalEdgeMarginCells = 6 };
        var paddedCamera = new Camera { HorizontalEdgeMarginCells = 12, VerticalEdgeMarginCells = 6 };

        static void Follow(Camera camera, Body2D body)
        {
            var bounds = body.PhysicalBounds;
            camera.Follow(new Vector2D(bounds.X, bounds.Y), new Vector2D(bounds.Width, bounds.Height),
                worldWidthCells: 200, worldHeightCells: 100, viewportWidthCells: 80, viewportHeightCells: 25, deltaSeconds: 1);
        }

        Follow(plainCamera, plain);
        Follow(paddedCamera, padded);
        Assert.AreEqual(plainCamera.Position, paddedCamera.Position);
        Assert.AreEqual(new Vector2D(1, 0), plainCamera.Position);

        plain.SetClip("next");
        padded.SetClip("next");
        Follow(plainCamera, plain);
        Follow(paddedCamera, padded);
        Assert.AreEqual(plainCamera.Position, paddedCamera.Position);
        Assert.AreEqual(new Vector2D(3, 0), plainCamera.Position);
    }

    [TestMethod]
    public async Task CheckpointRespawn_UsesTheCurrentPoseRatherThanTheCollectionPose()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Crates");
        var sprite = Sprite("  X  ", "XXXXX", initial: "walk_idle");
        world.Player.Spawn(sprite);
        world.Player.CheckpointReachedEffectClipName = null;
        var checkpoint = new Collectable2D();
        checkpoint.Spawn(Sprite("X"), "initial", 0, new Vector2D(20, 7), CollectableType.Checkpoint);

        InteractionHandler.OnCollected(world, world.Player, checkpoint);
        Assert.AreEqual(new Vector2D(20, 7), world.RespawnPoint);
        world.Player.SetClip("next");
        world.Respawn();

        Assert.AreEqual(20, world.Player.PhysicalBounds.Left);
        Assert.AreEqual(7, world.Player.Position.Y);
    }

    [TestMethod]
    public async Task PaddedBody_UsesSameWorldEdgeAsUnpaddedBody()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Crates");
        world.Objects.Clear();
        var plain = Body("XXX\nXXX", new Vector2D(-1, 5));
        var padded = Body(" XXX \n XXX ", new Vector2D(-2, 10));
        world.Objects.Add(plain);
        world.Objects.Add(padded);
        new CollisionSystem().Resolve(world, 0);
        Assert.AreEqual(0, plain.PhysicalBounds.Left);
        Assert.AreEqual(0, padded.PhysicalBounds.Left);
        Assert.AreEqual(-1, padded.Position.X);
    }

    [TestMethod]
    public async Task Padding_DoesNotChangeBuoyancyOrDrag()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Water");
        var water = world.Objects.Single(body => body.IsMediumCandidate && body.Size.Y == 15);
        world.Objects.RemoveAll(body => body != water);
        var plain = Body("XXX\nXXX", new Vector2D(45, 11));
        var padded = Body(" XXX \n XXX ", new Vector2D(44, 11));
        plain.Velocity = new Vector2D(2, 3);
        padded.Velocity = plain.Velocity;
        world.Objects.Add(plain);
        world.Objects.Add(padded);
        new PhysicsSystem().Step(world, new InputState(), 0.01);
        Assert.AreEqual(world.Materials.Get("Water"), plain.CurrentMedium);
        Assert.AreEqual(plain.Velocity.X, padded.Velocity.X, 1e-9);
        Assert.AreEqual(plain.Velocity.Y, padded.Velocity.Y, 1e-9);
    }
}
