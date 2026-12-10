using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

/// <summary>The world's [Colors] WorldBackdrop / InterfaceBackdrop keys.</summary>
[TestClass]
public sealed class BackdropSettingsTests
{
    /// <summary>Serves the shipped Enemies world, with its settings file replaced by a given [Colors] section.</summary>
    private sealed class ColorsOverrideProvider(string colors) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public Task<string?> TryReadTextAsync(string relativePath) =>
            relativePath.EndsWith("Enemies_settings.ini", StringComparison.Ordinal)
                ? Task.FromResult<string?>($"[Colors]\n{colors}\n")
                : _disk.TryReadTextAsync(relativePath);
    }

    [TestMethod]
    [DataRow('S')]
    [DataRow('C')]
    public async Task WorldBackdrop_ConfiguredValue_IsReadByWorldAndCatalog(char color)
    {
        var provider = new ColorsOverrideProvider($"WorldBackdrop = {color}");
        var world = await World2D.LoadAsync(provider, "Enemies");
        var summary = await WorldCatalog.LoadAsync(provider, "Enemies");

        Assert.AreEqual(color, world.WorldBackdrop);
        Assert.AreEqual(color, summary.WorldBackdrop);
    }

    [TestMethod]
    public async Task InterfaceBackdrop_Unset_UsesDefault()
    {
        var world = await World2D.LoadAsync(new ColorsOverrideProvider("WorldBackdrop = S"), "Enemies");

        Assert.AreEqual('S', world.WorldBackdrop);
        Assert.AreEqual(25, world.InterfaceBackdrop);
    }

    [TestMethod]
    [DataRow("0", 0.0)]
    [DataRow("20.5", 20.5)]
    [DataRow("60", 60.0)]
    [DataRow("100", 100.0)]
    public async Task InterfaceBackdrop_ValidPercentage_IsRead(string value, double expected)
    {
        var world = await World2D.LoadAsync(new ColorsOverrideProvider($"InterfaceBackdrop = {value}"), "Enemies");
        Assert.AreEqual(expected, world.InterfaceBackdrop);
    }

    [TestMethod]
    [DataRow("-1")]
    [DataRow("101")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    [DataRow("WorldBackdrop")]
    [DataRow("invalid")]
    [DataRow("")]
    public async Task InterfaceBackdrop_InvalidPercentage_IsRejected(string value)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new ColorsOverrideProvider($"InterfaceBackdrop = {value}"), "Enemies"));
        Assert.Contains("InterfaceBackdrop", error.Message);
    }
}
