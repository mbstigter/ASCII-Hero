using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class WorldTimerTests
{
    private sealed class SettingsProvider(string settings) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public Task<string?> TryReadTextAsync(string relativePath) =>
            relativePath == "Assets/Worlds/Enemies/Enemies_settings.ini"
                ? Task.FromResult<string?>(settings)
                : _disk.TryReadTextAsync(relativePath);
    }

    private sealed class PlayerlessTimerProvider(bool removeCameraTarget = false) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var sourcePath = relativePath.Replace("Assets/Worlds/_EasterEggs/Amiga/1/Amiga_1_objects", "Assets/Worlds/_EasterEggs/Amiga/Amiga_objects", StringComparison.Ordinal);
            var content = await _disk.TryReadTextAsync(sourcePath);
            if (relativePath == "Assets/Worlds/_EasterEggs/Amiga/Amiga_settings.ini")
            {
                return content?.Replace("[World]", "[World]\nTimer = 01:05", StringComparison.Ordinal);
            }
            return removeCameraTarget && sourcePath.EndsWith("Amiga_objects.ini", StringComparison.Ordinal)
                ? content?.Replace("CameraTarget = true", "CameraTarget = false", StringComparison.Ordinal)
                : content;
        }
    }

    [TestMethod]
    public async Task MissingTimer_LeavesWorldUntimed()
    {
        var world = await World2D.LoadAsync(new SettingsProvider("[World]\n"), "Enemies");
        Assert.IsNull(world.Timer);
        Assert.IsTrue(world.ShowHud);
    }

    [TestMethod]
    [DataRow("true", true)]
    [DataRow("FALSE", false)]
    public async Task HudSetting_LoadsExplicitValue(string setting, bool expected)
    {
        var world = await World2D.LoadAsync(new SettingsProvider($"[World]\nHUD = {setting}\n"), "Enemies");
        Assert.AreEqual(expected, world.ShowHud);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("off")]
    public async Task InvalidHudSetting_IsRejected(string setting)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(new SettingsProvider($"[World]\nHUD = {setting}\n"), "Enemies"));
        Assert.Contains("[World] HUD", error.Message);
    }

    [TestMethod]
    [DataRow("_EasterEggs/Amiga")]
    [DataRow("_EasterEggs/Atari")]
    [DataRow("_EasterEggs/Breakout")]
    public async Task DemoWorld_HidesHud(string worldName)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), worldName);
        Assert.IsFalse(world.ShowHud);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task PlayerlessWorld_WithTimerIsRejected(bool removeCameraTarget)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(new PlayerlessTimerProvider(removeCameraTarget), "_EasterEggs/Amiga"));
        Assert.Contains("Amiga", error.Message);
        Assert.Contains("[World] Timer", error.Message);
        Assert.Contains("player placement", error.Message);
    }

    [TestMethod]
    public async Task PlayerlessSubWorld_WithInheritedTimerStillLoads()
    {
        var world = await World2D.LoadAsync(new PlayerlessTimerProvider(), "_EasterEggs/Amiga", subWorld: 1);
        Assert.IsNull(world.Player.Sprite);
        Assert.IsNotNull(world.Timer);
        Assert.AreEqual(65, world.Timer.DurationSeconds);
        Assert.IsFalse(world.ShowHud);
    }

    [TestMethod]
    [DataRow("00:01", 1)]
    [DataRow("01:05", 65)]
    [DataRow("99:59", 5999)]
    public async Task Timer_LoadsExactMinutesAndSeconds(string setting, int seconds)
    {
        var world = await World2D.LoadAsync(new SettingsProvider($"[World]\nTimer = {setting}\n"), "Enemies");
        var timer = world.Timer;
        Assert.IsNotNull(timer);
        Assert.AreEqual(seconds, timer.DurationSeconds);
        Assert.AreEqual((double)seconds, timer.RemainingSeconds);
        Assert.AreEqual(setting, timer.DisplayTime);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("00:00")]
    [DataRow("01:60")]
    [DataRow("1:05")]
    [DataRow("01:5")]
    [DataRow("100:00")]
    [DataRow("-1:05")]
    [DataRow("01.05")]
    [DataRow("abcde")]
    public async Task InvalidTimer_FailsWithWorldAndSettingContext(string setting)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new SettingsProvider($"[World]\nTimer = {setting}\n"), "Enemies"));
        Assert.Contains("Enemies", error.Message);
        Assert.Contains("[World] Timer", error.Message);
        Assert.Contains("00:01 to 99:59", error.Message);
    }

    [TestMethod]
    public void Countdown_RoundsDisplayUpAndStopsAtZero()
    {
        var timer = new WorldTimer(65);
        timer.Advance(0.25);
        Assert.AreEqual("01:05", timer.DisplayTime);
        timer.Advance(4.75);
        Assert.AreEqual("01:00", timer.DisplayTime);
        timer.Advance(59.75);
        Assert.AreEqual("00:01", timer.DisplayTime);
        Assert.IsFalse(timer.IsExpired);
        timer.Advance(0.25);
        Assert.IsTrue(timer.IsExpired);
        Assert.AreEqual("00:00", timer.DisplayTime);
        timer.Advance(10);
        Assert.AreEqual(0.0, timer.RemainingSeconds);
        Assert.AreEqual(65.0, timer.ElapsedSeconds);
    }

    [TestMethod]
    [DataRow(-1.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void InvalidElapsedTime_IsRejected(double deltaSeconds)
    {
        var timer = new WorldTimer(65);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => timer.Advance(deltaSeconds));
        Assert.AreEqual(65.0, timer.RemainingSeconds);
    }

    [TestMethod]
    public async Task Parallax_RespawnKeepsRemainingTimeAndFreshRunRestartsIt()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Parallax");
        var timer = world.Timer;
        Assert.IsNotNull(timer);
        Assert.AreEqual(60, timer.DurationSeconds);
        timer.Advance(10);
        world.Respawn();
        Assert.AreSame(timer, world.Timer);
        Assert.AreEqual(50.0, timer.RemainingSeconds);

        var freshWorld = await World2D.LoadAsync(new DiskAssetFileProvider(), "Parallax");
        Assert.IsNotNull(freshWorld.Timer);
        Assert.AreEqual(60.0, freshWorld.Timer.RemainingSeconds);
    }
}
