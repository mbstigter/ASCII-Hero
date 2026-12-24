using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class EffectInstance2DTests
{
    private const string Folder = "Assets/Global/Sprites/Thing";

    private sealed class MemoryAssetFileProvider(Dictionary<string, string> files) : IAssetFileProvider
    {
        public Task<string?> TryReadTextAsync(string relativePath) =>
            Task.FromResult(files.TryGetValue(relativePath, out var content) ? content : null);
    }

    private static Task<SpriteAsset> LoadAsync(string settings) =>
        new SpriteLoader(new MemoryAssetFileProvider(new Dictionary<string, string>
        {
            [$"{Folder}/Thing_settings.ini"] = settings,
            [$"{Folder}/Thing_idle_characters.txt"] = "#",
            [$"{Folder}/Thing_fx_characters.txt"] = "*",
        })).LoadAsync("Thing", ["idle", "fx"], worldName: null);

    [TestMethod]
    public async Task FollowingEffect_TracksTargetAtClipOffset()
    {
        var sprite = await LoadAsync("[Animation.fx]\nEffectDurationSeconds = 1.0\nOffsetX = 1\nOffsetY = -2");
        var target = new EffectInstance2D();
        target.Spawn(sprite, "idle", new Vector2D(5, 5));
        var effect = new EffectInstance2D();

        effect.Spawn(sprite, "fx", target.Position, followTarget: target);
        Assert.AreEqual(new Vector2D(6, 3), effect.Position);

        target.Position = new Vector2D(10, 8);
        effect.Follow();
        Assert.AreEqual(new Vector2D(11, 6), effect.Position);
    }

    [TestMethod]
    public async Task Tint_BlinksBetweenTintAndAlternateColor()
    {
        var sprite = await LoadAsync("[Animation.fx]\nEffectDurationSeconds = 1.0\nTintColor = E\nTintAlternateColor = 3\nTintBlinkSeconds = 0.1");
        var effect = new EffectInstance2D();
        effect.Spawn(sprite, "fx", new Vector2D(0, 0));

        Assert.AreEqual('E', effect.CurrentTintColor);
        effect.Tick(0.15);
        Assert.AreEqual('3', effect.CurrentTintColor);
        effect.Tick(0.1);
        Assert.AreEqual('E', effect.CurrentTintColor);
    }

    [TestMethod]
    public async Task Tint_CyclesThroughThreeColors()
    {
        var sprite = await LoadAsync("[Animation.fx]\nEffectDurationSeconds = 1.0\nTintColor = H\nTintAlternateColor = I\nTintThirdColor = J\nTintBlinkSeconds = 0.1");
        var effect = new EffectInstance2D();
        effect.Spawn(sprite, "fx", new Vector2D(0, 0));

        Assert.AreEqual('H', effect.CurrentTintColor);
        effect.Tick(0.15);
        Assert.AreEqual('I', effect.CurrentTintColor);
        effect.Tick(0.1);
        Assert.AreEqual('J', effect.CurrentTintColor);
        effect.Tick(0.1);
        Assert.AreEqual('H', effect.CurrentTintColor);
    }

    [TestMethod]
    [DataRow("Normal", "I", "J", null, 'I', 'J')]
    [DataRow("H", "normal", "J", 'H', null, 'J')]
    [DataRow("H", "I", "NORMAL", 'H', 'I', null)]
    public async Task Tint_NormalCanBeAnyPhase(string first, string second, string third, char? expectedFirst, char? expectedSecond, char? expectedThird)
    {
        var sprite = await LoadAsync($"[Animation.fx]\nTintColor = {first}\nTintAlternateColor = {second}\nTintThirdColor = {third}\nTintBlinkSeconds = 0.1");
        var effect = new EffectInstance2D();
        effect.Spawn(sprite, "fx", new Vector2D(0, 0));
        Assert.AreEqual(expectedFirst, effect.CurrentTintColor);
        effect.Tick(0.11);
        Assert.AreEqual(expectedSecond, effect.CurrentTintColor);
        effect.Tick(0.1);
        Assert.AreEqual(expectedThird, effect.CurrentTintColor);
        effect.Tick(0.1);
        Assert.AreEqual(expectedFirst, effect.CurrentTintColor);
    }

    [TestMethod]
    [DataRow("TintColor = H\nTintThirdColor = J\nTintBlinkSeconds = 0.1")]
    [DataRow("TintAlternateColor = I\nTintThirdColor = J\nTintBlinkSeconds = 0.1")]
    [DataRow("TintColor = H\nTintAlternateColor = I\nTintThirdColor = J")]
    [DataRow("TintColor = H\nTintAlternateColor = I\nTintThirdColor = J\nTintBlinkSeconds = 0")]
    [DataRow("TintColor = H\nTintAlternateColor = I\nTintThirdColor = J\nTintBlinkSeconds = NaN")]
    [DataRow("TintAlternateColor = Normal\nTintBlinkSeconds = 0.1")]
    [DataRow("TintColor = H\nTintAlternateColor = Normal")]
    [DataRow("TintColor = Nope")]
    [DataRow("TintColor = H\nTintAlternateColor = ")]
    [DataRow("TintColor = H\nTintAlternateColor = I\nTintThirdColor = Invalid\nTintBlinkSeconds = 0.1")]
    public async Task Tint_RejectsInvalidSettings(string settings)
    {
        await Assert.ThrowsExactlyAsync<FormatException>(() => LoadAsync("[Animation.fx]\n" + settings));
    }

    [TestMethod]
    public async Task NormalTint_LoadsGlowOnlyClipWithoutArtwork()
    {
        var sprite = await new SpriteLoader(new MemoryAssetFileProvider(new Dictionary<string, string>
        {
            [$"{Folder}/Thing_settings.ini"] = "[Animation.glow]\nTintColor = Normal\nTintAlternateColor = L\nTintBlinkSeconds = 0.1",
            [$"{Folder}/Thing_idle_characters.txt"] = "#",
        })).LoadAsync("Thing", ["idle", "glow"], worldName: null);
        var effect = new EffectInstance2D();
        effect.Spawn(sprite, "glow", new Vector2D(0, 0));
        Assert.IsNull(effect.CurrentTintColor);
        effect.Tick(0.11);
        Assert.AreEqual('L', effect.CurrentTintColor);
    }

    [TestMethod]
    public async Task NormalPhase_OverridesEarlierEffectTint()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheForest");
        var earlier = new EffectInstance2D();
        earlier.Spawn(world.Player.Sprite, "healed", world.Player.Position, followTarget: world.Player);
        world.Objects.Add(earlier);
        var sprite = await LoadAsync("[Animation.fx]\nTintColor = H\nTintAlternateColor = Normal\nTintBlinkSeconds = 0.1");
        var later = new EffectInstance2D();
        later.Spawn(sprite, "fx", world.Player.Position, followTarget: world.Player);
        world.Objects.Add(later);

        var animation = new AnimationSystem();
        animation.Update(world, 0);
        Assert.AreEqual('H', world.Player.TintColor);
        animation.Update(world, 0.11);
        Assert.IsNull(world.Player.TintColor);
    }

    [TestMethod]
    public async Task GlowOnlyClip_LoadsWithoutDrawingFiles()
    {
        var sprite = await new SpriteLoader(new MemoryAssetFileProvider(new Dictionary<string, string>
        {
            [$"{Folder}/Thing_settings.ini"] = "[Animation.glow]\nEffectDurationSeconds = 0.6\nTintColor = L\nTintAlternateColor = M\nTintBlinkSeconds = 0.1",
            [$"{Folder}/Thing_idle_characters.txt"] = "#",
        })).LoadAsync("Thing", ["idle", "glow"], worldName: null);
        var effect = new EffectInstance2D();
        effect.Spawn(sprite, "glow", new Vector2D(0, 0));

        Assert.AreEqual('L', effect.CurrentTintColor);
        Assert.HasCount(1, sprite.Clips["glow"].Frames);
    }

    [TestMethod]
    public async Task ClipWithoutDrawingFilesOrTint_FailsToLoad()
    {
        var loader = new SpriteLoader(new MemoryAssetFileProvider(new Dictionary<string, string>
        {
            [$"{Folder}/Thing_settings.ini"] = "[Animation.fx]\nEffectDurationSeconds = 0.6",
            [$"{Folder}/Thing_idle_characters.txt"] = "#",
        }));

        await Assert.ThrowsExactlyAsync<FileNotFoundException>(() => loader.LoadAsync("Thing", ["idle", "fx"], worldName: null));
    }

    [TestMethod]
    public async Task NoTint_IsNull()
    {
        var sprite = await LoadAsync("[Animation.fx]\nEffectDurationSeconds = 1.0");
        var effect = new EffectInstance2D();
        effect.Spawn(sprite, "fx", new Vector2D(0, 0));

        Assert.IsNull(effect.CurrentTintColor);
    }
}
