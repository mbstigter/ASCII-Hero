using System.Reflection;
using ASCII_Hero.Client.Game;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Audio;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Menu;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Browser;

[TestClass]
public sealed class EasterEggLaunchTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private sealed class SilentSound : ISoundPlayer
    {
        public Task InitializeAsync(double masterVolume) => Task.CompletedTask;
        public Task SetSoundsAsync(SoundLibrary sounds) => Task.CompletedTask;
        public void Play(string soundName) { }
    }

    [TestMethod]
    [DataRow("AMIGA", "_EasterEggs/Amiga", false)]
    [DataRow("ATARI", "_EasterEggs/Atari", false)]
    [DataRow("BREAKOUT", "_EasterEggs/Breakout", false)]
    [DataRow("BREAKOUT", "_EasterEggs/Breakout", true)]
    public async Task UppercaseCode_LaunchesHiddenWorldAndReturnsToSelection(string text, string worldName, bool confirmWithE)
    {
        var provider = new DiskAssetFileProvider();
        var summary = await WorldCatalog.LoadAsync(provider, "TheForest");
        var preset = confirmWithE ? KeyBindingsPreset.Modern with { Action1 = new KeyBinding("E", "KeyE") } : KeyBindingsPreset.Modern;
        var screen = new WorldSelectScreen([summary], 1, [preset]);
        screen.Update(new InputState(), WorldSelectScreen.IntroDurationSeconds);
        var loop = new GameLoop(new CanvasBridge(null!), provider, new SilentSound());
        typeof(GameLoop).GetMethod("ApplyCellMetrics", PrivateInstance)!.Invoke(loop, [new CellMetrics(16, 32), 80, 25]);
        typeof(GameLoop).GetMethod("ApplyInterfaceColors", PrivateInstance)!.Invoke(loop, [InterfaceColors.Fallback]);
        typeof(GameLoop).GetField("_worldSelect", PrivateInstance)!.SetValue(loop, screen);
        ((InputState)typeof(GameLoop).GetField("_input", PrivateInstance)!.GetValue(loop)!).Preset = preset;

        foreach (var character in text)
        {
            var code = "Key" + character;
            loop.OnKeyDown(code, character.ToString());
            await loop.OnFrame(0.016, 16);
            loop.OnKeyDown(code, character.ToString(), repeat: true);
            loop.OnKeyUp(code);
            await loop.OnFrame(0.016, 16);
        }
        var load = (Task?)typeof(GameLoop).GetField("_loadWorldTask", PrivateInstance)!.GetValue(loop);
        if (load is not null)
        {
            await load;
            await loop.OnFrame(0.016, 32);
        }
        var world = (World2D)typeof(GameLoop).GetField("_world", PrivateInstance)!.GetValue(loop)!;
        Assert.AreEqual(worldName, world.WorldName);
        Assert.AreEqual("Playing", typeof(GameLoop).GetField("_mode", PrivateInstance)!.GetValue(loop)!.ToString());
        Assert.AreEqual("TheForest", screen.SelectedWorld.WorldName);

        loop.OnKeyDown("Escape", "Escape");
        await loop.OnFrame(0.016, 48);
        loop.OnKeyUp("Escape");
        await loop.OnFrame(0.016, 64);
        loop.OnKeyDown("Enter", "Enter");
        await loop.OnFrame(0.016, 80);
        Assert.AreEqual("WorldSelecting", typeof(GameLoop).GetField("_mode", PrivateInstance)!.GetValue(loop)!.ToString());
    }

    [TestMethod]
    [DataRow("KeyA", "A")]
    [DataRow("KeyB", "B")]
    public async Task UppercaseCodePrefix_StillMovesSelectionForDefaultAndPresetDirections(string keyCode, string key)
    {
        var provider = new DiskAssetFileProvider();
        var worlds = new[] { await WorldCatalog.LoadAsync(provider, "TheForest"), await WorldCatalog.LoadAsync(provider, "Parallax") };
        var preset = KeyBindingsPreset.Modern with { MoveLeft = new KeyBinding(key, keyCode) };
        var screen = new WorldSelectScreen(worlds, 1, [preset]);
        screen.Update(new InputState(), WorldSelectScreen.IntroDurationSeconds);
        var loop = new GameLoop(new CanvasBridge(null!), provider, new SilentSound());
        typeof(GameLoop).GetMethod("ApplyCellMetrics", PrivateInstance)!.Invoke(loop, [new CellMetrics(16, 32), 80, 25]);
        typeof(GameLoop).GetMethod("ApplyInterfaceColors", PrivateInstance)!.Invoke(loop, [InterfaceColors.Fallback]);
        typeof(GameLoop).GetField("_worldSelect", PrivateInstance)!.SetValue(loop, screen);
        ((InputState)typeof(GameLoop).GetField("_input", PrivateInstance)!.GetValue(loop)!).Preset = preset;

        loop.OnKeyDown("ArrowRight", "ArrowRight");
        await loop.OnFrame(0.016, 16);
        loop.OnKeyUp("ArrowRight");
        Assert.AreEqual(1, screen.SelectedIndex);
        loop.OnKeyDown(keyCode, key);
        await loop.OnFrame(0.016, 32);
        Assert.AreEqual(0, screen.SelectedIndex);
        loop.OnKeyDown(keyCode, key, repeat: true);
        await loop.OnFrame(0.016, 48);
        Assert.AreEqual(0, screen.SelectedIndex);
        loop.OnKeyUp(keyCode);
    }

    [TestMethod]
    public async Task CursorKey_ResetsPartialCodeAndStillMovesSelection()
    {
        var provider = new DiskAssetFileProvider();
        var worlds = new[] { await WorldCatalog.LoadAsync(provider, "TheForest"), await WorldCatalog.LoadAsync(provider, "Parallax") };
        var screen = new WorldSelectScreen(worlds, 1);
        screen.Update(new InputState(), WorldSelectScreen.IntroDurationSeconds);
        var loop = new GameLoop(new CanvasBridge(null!), provider, new SilentSound());
        typeof(GameLoop).GetMethod("ApplyCellMetrics", PrivateInstance)!.Invoke(loop, [new CellMetrics(16, 32), 80, 25]);
        typeof(GameLoop).GetMethod("ApplyInterfaceColors", PrivateInstance)!.Invoke(loop, [InterfaceColors.Fallback]);
        typeof(GameLoop).GetField("_worldSelect", PrivateInstance)!.SetValue(loop, screen);

        loop.OnKeyDown("KeyA", "A");
        loop.OnKeyUp("KeyA");
        loop.OnKeyDown("ArrowRight", "ArrowRight");
        await loop.OnFrame(0.016, 16);
        loop.OnKeyUp("ArrowRight");
        Assert.AreEqual(1, screen.SelectedIndex);
        foreach (var character in "MIGA")
        {
            var code = "Key" + character;
            loop.OnKeyDown(code, character.ToString());
            loop.OnKeyUp(code);
        }
        await loop.OnFrame(0.016, 32);
        Assert.AreEqual("WorldSelecting", typeof(GameLoop).GetField("_mode", PrivateInstance)!.GetValue(loop)!.ToString());
        Assert.IsNull(typeof(GameLoop).GetField("_loadWorldTask", PrivateInstance)!.GetValue(loop));
    }
}
