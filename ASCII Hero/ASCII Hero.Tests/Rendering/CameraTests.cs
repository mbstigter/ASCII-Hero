using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Rendering;

/// <summary>
/// The camera's dead zone: separate horizontal and vertical edge margins, read from
/// <c>Global/Settings.ini</c> <c>[Camera]</c>.
/// </summary>
[TestClass]
public sealed class CameraTests
{
    private static Camera CameraWith(string cameraSection)
    {
        var camera = new Camera();
        camera.ApplySettings(IniDocument.Parse($"[Camera]\n{cameraSection}\n"), viewportColumns: 80, viewportRows: 25);
        return camera;
    }

    [TestMethod]
    public void ApplySettings_ReadsBothMargins()
    {
        var camera = CameraWith("HorizontalEdgeMargin = 10\nVerticalEdgeMargin = 4.5");

        Assert.AreEqual(10, camera.HorizontalEdgeMarginCells);
        Assert.AreEqual(4.5, camera.VerticalEdgeMarginCells);
    }

    [TestMethod]
    public void ApplySettings_WithoutCameraSection_UsesDefaults()
    {
        var camera = new Camera { HorizontalEdgeMarginCells = 1, VerticalEdgeMarginCells = 1 };

        camera.ApplySettings(IniDocument.Parse(string.Empty), viewportColumns: 80, viewportRows: 25);

        Assert.AreEqual(GameDefaults.CameraHorizontalEdgeMarginCells, camera.HorizontalEdgeMarginCells);
        Assert.AreEqual(GameDefaults.CameraVerticalEdgeMarginCells, camera.VerticalEdgeMarginCells);
    }

    [TestMethod]
    public async Task ShippedSettings_FitTheShippedViewport()
    {
        var settings = IniDocument.Parse(await new DiskAssetFileProvider().TryReadTextAsync("Assets/Global/Settings.ini") ?? string.Empty);
        Assert.IsTrue(IniValueParser.TryParseInt(settings.TryGetValue("Render", "ViewportColumns"), out var columns));
        Assert.IsTrue(IniValueParser.TryParseInt(settings.TryGetValue("Render", "ViewportRows"), out var rows));

        new Camera().ApplySettings(settings, columns, rows);
    }

    [TestMethod]
    [DataRow("HorizontalEdgeMargin = -1", "HorizontalEdgeMargin")]
    [DataRow("HorizontalEdgeMargin = wide", "HorizontalEdgeMargin")]
    [DataRow("HorizontalEdgeMargin = 40", "HorizontalEdgeMargin")]
    [DataRow("VerticalEdgeMargin = 12.5", "VerticalEdgeMargin")]
    public void ApplySettings_InvalidMargin_Throws(string cameraSection, string expectedKey)
    {
        var error = Assert.ThrowsExactly<InvalidOperationException>(() => CameraWith(cameraSection));

        Assert.Contains(expectedKey, error.Message);
    }

    [TestMethod]
    public void Follow_UsesTheHorizontalMarginSidewaysAndTheVerticalMarginUpAndDown()
    {
        var camera = new Camera { HorizontalEdgeMarginCells = 12, VerticalEdgeMarginCells = 6 };
        var size = new Vector2D(1, 3);

        camera.Follow(new Vector2D(66, 10), size, worldWidthCells: 200, worldHeightCells: 100, viewportWidthCells: 80, viewportHeightCells: 25, deltaSeconds: 1);
        Assert.AreEqual(Vector2D.Zero, camera.Position);

        // Right edge 1 cell past 80 - 12, bottom edge 1 cell past 25 - 6: both scroll by exactly 1.
        camera.Follow(new Vector2D(68, 17), size, worldWidthCells: 200, worldHeightCells: 100, viewportWidthCells: 80, viewportHeightCells: 25, deltaSeconds: 1);
        Assert.AreEqual(new Vector2D(1, 1), camera.Position);
    }
}
