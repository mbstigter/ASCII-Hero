using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class WorldCompletionRatingTests
{
    private sealed class WorldSettingsProvider(string worldSettings) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public Task<string?> TryReadTextAsync(string relativePath) =>
            relativePath == "Assets/Worlds/Enemies/Enemies_settings.ini"
                ? Task.FromResult<string?>(worldSettings)
                : _disk.TryReadTextAsync(relativePath);
    }

    [TestMethod]
    public async Task Defaults_SetThresholdsAndAwardTheExpectedRating()
    {
        var world = await World2D.LoadAsync(new WorldSettingsProvider("[World]\n"), "Enemies");

        Assert.AreEqual(GameDefaults.DefaultBronzeScore, world.BronzeScoreThreshold);
        Assert.AreEqual(GameDefaults.DefaultSilverScore, world.SilverScoreThreshold);
        Assert.AreEqual(GameDefaults.DefaultGoldScore, world.GoldScoreThreshold);
        Assert.AreEqual(WorldCompletionRating.None, world.GetCompletionRating(9));
        Assert.AreEqual(WorldCompletionRating.Bronze, world.GetCompletionRating(10));
        Assert.AreEqual(WorldCompletionRating.Bronze, world.GetCompletionRating(49));
        Assert.AreEqual(WorldCompletionRating.Silver, world.GetCompletionRating(50));
        Assert.AreEqual(WorldCompletionRating.Silver, world.GetCompletionRating(99));
        Assert.AreEqual(WorldCompletionRating.Gold, world.GetCompletionRating(100));
    }

    [TestMethod]
    public async Task WorldSettings_OverrideThresholdsIndividually()
    {
        var world = await World2D.LoadAsync(
            new WorldSettingsProvider("[World]\nBronzeScore = 4\nGoldScore = 60\n"), "Enemies");

        Assert.AreEqual(4, world.BronzeScoreThreshold);
        Assert.AreEqual(GameDefaults.DefaultSilverScore, world.SilverScoreThreshold);
        Assert.AreEqual(60, world.GoldScoreThreshold);
        Assert.AreEqual(WorldCompletionRating.Bronze, world.GetCompletionRating(4));
        Assert.AreEqual(WorldCompletionRating.Silver, world.GetCompletionRating(50));
        Assert.AreEqual(WorldCompletionRating.Gold, world.GetCompletionRating(60));
    }

    [TestMethod]
    [DataRow("BronzeScore = -1")]
    [DataRow("SilverScore = invalid")]
    [DataRow("GoldScore = 1.5")]
    public async Task InvalidThreshold_IsRejected(string setting)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new WorldSettingsProvider($"[World]\n{setting}\n"), "Enemies"));

        Assert.Contains("[World]", error.Message);
        Assert.Contains(setting.Split('=')[0].Trim(), error.Message);
    }

    [TestMethod]
    [DataRow("BronzeScore = 51\nSilverScore = 50\nGoldScore = 100")]
    [DataRow("BronzeScore = 10\nSilverScore = 101\nGoldScore = 100")]
    public async Task ThresholdsOutOfOrder_AreRejected(string thresholds)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new WorldSettingsProvider($"[World]\n{thresholds}\n"), "Enemies"));

        Assert.Contains("BronzeScore <= SilverScore <= GoldScore", error.Message);
    }
}
